using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>我的收藏页:收藏行与计数;在本页取消收藏即时出列(领域事件驱动)。</summary>
public sealed class MusicFavoritesViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicFavoritesViewModelTests()
    {
        _lib.SeedThreeTracks();
        var favorites = _lib.Service<IMusicFavorites>();
        favorites.Set("a.mp3", true);
        favorites.Set("c.mp3", true);
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void Load_ListsFavoritesWithCount()
    {
        _lib.Page.Category = MusicPageState.Favorites;

        Assert.True(_lib.Page.ShowFavorites);
        Assert.False(_lib.Favorites.IsEmpty);
        Assert.Equal(2, _lib.Favorites.Count);
        Assert.StartsWith("Localization.CMusic_Music.Favorites.CountFormat", _lib.Favorites.CountText);
        Assert.Equal(["a.mp3", "c.mp3"], _lib.Favorites.Tracks.Rows.Select(r => r.Track.FilePath).ToList());
        Assert.StartsWith("Localization.CMusic_Music.Status.ListFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public void Unfavorite_OnFavoritesPage_DropsRowImmediately()
    {
        _lib.Page.Category = MusicPageState.Favorites;

        _lib.Favorites.Tracks.Rows[0].ToggleFavoriteCommand.Execute(null);

        Assert.Equal(1, _lib.Favorites.Count);
        Assert.Equal("c.mp3", Assert.Single(_lib.Favorites.Tracks.Rows).Track.FilePath);
        Assert.False(_lib.Database.FindTrack("a.mp3")!.Favorite);
    }

    [Fact]
    public void Unfavorite_Elsewhere_TakesEffectOnNextVisit()
    {
        _lib.Page.Category = MusicPageState.Favorites;
        _lib.Page.Category = MusicPageState.Library;

        _lib.Library.Tracks.Rows[0].ToggleFavoriteCommand.Execute(null);

        Assert.Equal(2, _lib.Favorites.Count); // 不在收藏页:本页行不动
        _lib.Page.Category = MusicPageState.Favorites;
        Assert.Equal(1, _lib.Favorites.Count);
    }

    [Fact]
    public async Task PlayAll_EnqueuesFavorites()
    {
        _lib.Page.Category = MusicPageState.Favorites;

        _lib.Favorites.PlayAllCommand.Execute(null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Equal(2, _lib.NowPlaying.Queue.Count);
        Assert.Equal("歌A", _lib.NowPlaying.CurrentItem?.Title);
    }

    [Fact]
    public void GoLibrary_NavigatesToLibrary()
    {
        _lib.Page.Category = MusicPageState.Favorites;

        _lib.Favorites.GoLibraryCommand.Execute(null);

        Assert.Equal(MusicPageState.Library, _lib.Page.Category);
    }
}
