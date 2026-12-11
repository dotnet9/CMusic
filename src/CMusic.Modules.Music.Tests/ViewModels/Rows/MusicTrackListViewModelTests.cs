using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Rows;

/// <summary>一页的曲目行:装行编号、整列起播(发总线)、行内收藏(经收藏口)、当前行高亮(订换歌事件)。</summary>
public sealed class MusicTrackListViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly MusicTrackListViewModel _list;
    private readonly List<MusicPlayRequestedEvent> _plays = [];

    public MusicTrackListViewModelTests()
    {
        _lib.SeedThreeTracks();
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(Capture);
        _list = new MusicTrackListViewModel(new MusicLibraryRoot(_lib.Root), _lib.Bus, _lib.Service<IMusicFavorites>());
        _list.Fill(_lib.Service<ITrackLibrary>().All());
    }

    public void Dispose()
    {
        _lib.Bus.Unsubscribe<MusicPlayRequestedEvent>(Capture);
        _list.Dispose();
        _lib.Dispose();
    }

    private void Capture(MusicPlayRequestedEvent e) => _plays.Add(e);

    [Fact]
    public void Fill_NumbersRows_AndTracksEmptiness()
    {
        Assert.Equal(3, _list.Rows.Count);
        Assert.Equal(["01", "02", "03"], _list.Rows.Select(r => r.Number).ToList());
        Assert.False(_list.IsEmpty);

        _list.Fill([]);

        Assert.True(_list.IsEmpty);
        Assert.Empty(_list.Rows);
    }

    [Fact]
    public void PlayFrom_PublishesWholeListStartingAtClickedRow()
    {
        var second = _list.Rows[1];

        second.PlayCommand.Execute(null);

        var request = Assert.Single(_plays);
        Assert.Equal(3, request.Items.Count);
        Assert.Equal(1, request.StartIndex);
        Assert.Equal("b.mp3", request.BumpPath);
        Assert.Equal(Path.Combine(_lib.Root, "b.mp3"), request.Items[1].PlayTarget);
    }

    [Fact]
    public void PlayAll_PublishesFromTheTop()
    {
        _list.PlayAllCommand.Execute(null);

        var request = Assert.Single(_plays);
        Assert.Equal(0, request.StartIndex);
        Assert.Equal("a.mp3", request.BumpPath);
    }

    [Fact]
    public void PlayAll_OnEmptyList_PublishesNothing()
    {
        _list.Fill([]);

        _list.PlayAllCommand.Execute(null);

        Assert.Empty(_plays);
    }

    [Fact]
    public void RowFavoriteToggle_WritesThroughFavoritesPort_AndRaisesDomainEvent()
    {
        var events = new List<TrackFavoriteChangedEvent>();
        void CaptureFavorite(TrackFavoriteChangedEvent e) => events.Add(e);
        _lib.Bus.Subscribe((Action<TrackFavoriteChangedEvent>)CaptureFavorite);
        var row = _list.Rows[0];

        row.ToggleFavoriteCommand.Execute(null);

        _lib.Bus.Unsubscribe((Action<TrackFavoriteChangedEvent>)CaptureFavorite);
        Assert.True(row.IsFavorite);
        Assert.Equal("♥", row.FavoriteGlyph);
        Assert.True(_lib.Database.FindTrack("a.mp3")!.Favorite);
        var changed = Assert.Single(events);
        Assert.Equal(("a.mp3", true), (changed.FilePath, changed.Favorite));

        row.ToggleFavoriteCommand.Execute(null);
        Assert.False(row.IsFavorite);
        Assert.Equal("♡", row.FavoriteGlyph);
    }

    [Fact]
    public void Highlight_MarksRowMatchingCurrentLocalItem()
    {
        var root = new MusicLibraryRoot(_lib.Root);

        _lib.Bus.Publish(new NowPlayingChangedEvent("歌B", "歌手一", NowPlayingKinds.Local, MusicQueueItems.FromTrack(root, _list.Rows[1].Track)));

        Assert.True(_list.Rows[1].IsCurrent);
        Assert.Equal(1, _list.Rows.Count(r => r.IsCurrent));

        _lib.Bus.Publish(new NowPlayingChangedEvent("电台", string.Empty, NowPlayingKinds.Station,
            new NowPlayingItem("电台", Kind: NowPlayingKinds.Station, PlayTarget: "http://radio.example/live")));
        Assert.DoesNotContain(_list.Rows, r => r.IsCurrent); // 非本地条目不点亮任何行
    }

    [Fact]
    public void Dispose_ReleasesNowPlayingSubscription()
    {
        _list.Dispose();
        var root = new MusicLibraryRoot(_lib.Root);

        _lib.Bus.Publish(new NowPlayingChangedEvent("歌A", string.Empty, NowPlayingKinds.Local, MusicQueueItems.FromTrack(root, _list.Rows[0].Track)));

        Assert.False(_list.Rows[0].IsCurrent);
    }
}
