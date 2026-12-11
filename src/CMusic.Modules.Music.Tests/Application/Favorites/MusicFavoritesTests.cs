using CodeWF.Toolkit.EventBus;
using CMusic.Modules.Music.Application.Favorites;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Application.Favorites;

/// <summary>收藏用例:唯一的收藏写入口——落库 + 广播领域事件;完整路径按库根归一。</summary>
public sealed class MusicFavoritesTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly List<TrackFavoriteChangedEvent> _events = [];
    private readonly Action<TrackFavoriteChangedEvent> _capture;

    public MusicFavoritesTests()
    {
        _capture = e => _events.Add(e);
        _lib.Bus.Subscribe(_capture);
        _lib.SeedThreeTracks();
    }

    public void Dispose()
    {
        _lib.Bus.Unsubscribe(_capture);
        _lib.Dispose();
    }

    [Fact]
    public void Set_WritesLibraryAndPublishesOneEventPerPath()
    {
        var favorites = _lib.Service<IMusicFavorites>();

        favorites.SetAll(["a.mp3", "c.mp3"], true);

        Assert.Equal(["a.mp3", "c.mp3"], _lib.Service<ITrackLibrary>().Favorites().Select(t => t.FilePath).ToList());
        Assert.Equal([("a.mp3", true), ("c.mp3", true)], _events.Select(e => (e.FilePath, e.Favorite)).ToList());
    }

    [Fact]
    public void SetAtFullPath_NormalizesUnderLibraryRoot()
    {
        var favorites = _lib.Service<IMusicFavorites>();
        var fullPath = Path.Combine(_lib.Root, "b.mp3");

        favorites.SetAtFullPath(fullPath, true);

        Assert.True(favorites.IsFavorite(fullPath));
        Assert.True(_lib.Database.FindTrack("b.mp3")!.Favorite);
        Assert.Single(_lib.Service<ITrackLibrary>().Favorites());
    }

    [Fact]
    public void IsFavorite_FalseForUnknownPath()
    {
        Assert.False(_lib.Service<IMusicFavorites>().IsFavorite(Path.Combine(_lib.Root, "missing.mp3")));
        Assert.Empty(_events);
    }
}
