using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>本地曲库页:四个 Tab 各装各的数据,卡片/行起播发总线事件,重扫后请门面重载。</summary>
public sealed class MusicLibraryViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly List<MusicPlayRequestedEvent> _plays = [];
    private readonly List<MusicReloadRequestedEvent> _reloads = [];

    public MusicLibraryViewModelTests()
    {
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(Capture);
        _lib.Bus.Subscribe<MusicReloadRequestedEvent>(CaptureReload);
        _lib.SeedThreeTracks();
    }

    public void Dispose()
    {
        _lib.Bus.Unsubscribe<MusicPlayRequestedEvent>(Capture);
        _lib.Bus.Unsubscribe<MusicReloadRequestedEvent>(CaptureReload);
        _lib.Dispose();
    }

    private void Capture(MusicPlayRequestedEvent e) => _plays.Add(e);

    private void CaptureReload(MusicReloadRequestedEvent e) => _reloads.Add(e);

    [Fact]
    public void SongsTab_ListsAllTracksNumbered()
    {
        _lib.Page.Category = MusicPageState.Library;

        Assert.True(_lib.Page.ShowLibrarySongs);
        Assert.False(_lib.Library.IsEmpty);
        Assert.Equal(["01", "02", "03"], _lib.Library.Tracks.Rows.Select(r => r.Number).ToList());
        Assert.Equal([0, 1, 2], _lib.Library.Tracks.Rows.Select(r => r.Index).ToList());
        Assert.Equal(3, _lib.Library.Stats.Tracks);
    }

    [Fact]
    public void AlbumsTab_FillsAlbumWall()
    {
        _lib.Page.Category = MusicPageState.Albums;

        Assert.True(_lib.Page.ShowAlbums);
        Assert.Equal("专辑一", _lib.Library.Albums[0].Album);
        Assert.Equal(2, _lib.Library.Albums[0].Tracks);
        Assert.Empty(_lib.Library.Artists);
    }

    [Fact]
    public void ArtistsTab_FillsArtistWall()
    {
        _lib.Page.Category = MusicPageState.Artists;

        Assert.Equal(2, _lib.Library.Artists.Count);
        Assert.Equal("歌手一", _lib.Library.Artists[0].Name);
        Assert.Equal((2, 1), (_lib.Library.Artists[0].Tracks, _lib.Library.Artists[0].Albums));
    }

    [Fact]
    public void MostPlayedTab_ListsByPlayCount_ThenTheLatestPlayAmongEquals()
    {
        _lib.Page.Category = MusicPageState.MostPlayed;

        Assert.True(_lib.Page.ShowMostPlayed);
        // 夹具先播 a 再播 c、各一次:同次数按最近播放定先后(由播放明细定,不受同一秒的影响),所以 c 在前
        Assert.Equal(["c.mp3", "a.mp3"], _lib.Library.Tracks.Rows.Select(r => r.Track.FilePath).ToList());
    }

    [Fact]
    public async Task RowPlay_EnqueuesWholeListFromClickedRow()
    {
        _lib.Page.Category = MusicPageState.Library;

        _lib.Library.Tracks.Rows[2].PlayCommand.Execute(null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        var request = Assert.Single(_plays);
        Assert.Equal(2, request.StartIndex);
        Assert.Equal("c.mp3", request.BumpPath);
        Assert.Equal(3, _lib.NowPlaying.Queue.Count);
        Assert.Equal("歌C", _lib.NowPlaying.CurrentItem?.Title);
    }

    [Fact]
    public void PlayAlbum_AndPlayArtist_EnqueueTheirTracks()
    {
        _lib.Page.Category = MusicPageState.Albums;
        _lib.Library.PlayAlbumCommand.Execute(_lib.Library.Albums[1]);
        _lib.Page.Category = MusicPageState.Artists; // 歌手墙在歌手 Tab 才装
        _lib.Library.PlayArtistCommand.Execute(_lib.Library.Artists.Single(a => a.Name == "歌手二"));

        Assert.Equal(2, _plays.Count);
        Assert.Equal(["c.mp3"], _plays[0].Items.Select(i => System.IO.Path.GetFileName(i.PlayTarget)).ToList());
        Assert.Equal("c.mp3", _plays[1].BumpPath);
    }

    [Fact]
    public void PlayArtist_StatusTextNamesTheArtistInWords()
    {
        _lib.Page.Category = MusicPageState.Artists;

        _lib.Library.PlayArtistCommand.Execute(_lib.Library.Artists[0]);

        // 回归:说明行曾把资源键当参数传进文案。
        var status = Assert.Single(_plays).StatusText;
        Assert.StartsWith("Localization.CMusic_Music.Status.PlayingFormat", status);
        Assert.DoesNotContain("Category.Artists", status);
    }

    [Fact]
    public async Task RescanAsync_OnFolderWithoutAudio_ReportsAndRequestsReload()
    {
        await _lib.Library.RescanAsync();

        Assert.False(_lib.Library.IsBusy);
        Assert.Single(_reloads);
        Assert.StartsWith("Localization.CMusic_Music.Status.ScanDoneFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task RescanAsync_WhenRootMissing_ReportsAndSkipsReload()
    {
        using var missing = new MusicTestLibrary(Path.Combine(Path.GetTempPath(), "cmusic-music-missing-" + Guid.NewGuid().ToString("N")));

        await missing.Library.RescanAsync();

        Assert.StartsWith("Localization.CMusic_Music.Status.RootMissing", missing.Module.StatusLine);
        Assert.False(missing.Library.IsBusy);
    }
}
