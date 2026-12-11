using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>专辑/歌手/歌单详情:头图卡、来路返回、整张收藏、「查看专辑/歌手」的总线直达。</summary>
public sealed class MusicDetailViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicDetailViewModelTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void OpenAlbum_FillsHeaderAndTracks_AndBackReturnsToWall()
    {
        _lib.Page.Category = MusicPageState.Albums;
        var album = _lib.Library.Albums[0];

        _lib.Library.Cards.OpenAlbumCommand.Execute(album);

        Assert.Equal(MusicPageState.AlbumDetail, _lib.Page.Category);
        Assert.True(_lib.Page.ShowAlbumDetail);
        Assert.True(_lib.Page.ShowDetailFavorite);
        Assert.Equal(album, _lib.Detail.Album); // 目标卡按归并键反查重建(值相等)
        Assert.Equal("专辑一", _lib.Detail.ContextTitle);
        Assert.Equal("Localization.CMusic_Music.Category.Album", _lib.Detail.ContextKind);
        Assert.Equal(2, _lib.Detail.Tracks.Rows.Count);
        Assert.StartsWith("Localization.CMusic_Music.Summary.AlbumTracksMinutes", _lib.Detail.ContextSubtitle);
        Assert.StartsWith("Localization.CMusic_Music.Status.AlbumOpenFormat", _lib.Module.StatusLine);

        _lib.Detail.DetailBackCommand.Execute(null);

        Assert.Equal(MusicPageState.Albums, _lib.Page.Category);
    }

    [Fact]
    public void EnteringADetail_AnnouncesWhichActionsApply_SoTheActionRowFollowsTheKind()
    {
        var raised = new List<string?>();
        _lib.Detail.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        _lib.Page.Category = MusicPageState.Albums;

        _lib.Library.Cards.OpenAlbumCommand.Execute(_lib.Library.Albums[0]);

        Assert.True(_lib.Detail.ShowFavorite);
        Assert.Contains(nameof(_lib.Detail.ShowFavorite), raised); // 键面可见性是算出来的:换详情类型必须通知
        Assert.Contains(nameof(_lib.Detail.IsPlaylist), raised);
    }

    [Fact]
    public void OpenArtist_FillsTracksByArtist_WithoutFavoriteAction()
    {
        _lib.Page.Category = MusicPageState.Artists;
        var artist = _lib.Library.Artists.Single(a => a.Name == "歌手一");

        _lib.Library.Cards.OpenArtistCommand.Execute(artist);

        Assert.Equal(MusicPageState.ArtistDetail, _lib.Page.Category);
        Assert.Equal(artist, _lib.Detail.Artist);
        Assert.Null(_lib.Detail.Album);
        Assert.False(_lib.Page.ShowDetailFavorite);
        Assert.Equal("Localization.CMusic_Music.Category.Artist", _lib.Detail.ContextKind);
        Assert.Equal(2, _lib.Detail.Tracks.Rows.Count);
    }

    [Fact]
    public async Task OpenPlaylist_FillsHeaderFromPlaylist()
    {
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("夜跑");
        await _lib.Playlists.AddTrackAsync(id, "c.mp3");
        _lib.Page.Category = MusicPageState.Playlists;

        _lib.Playlists.Cards.OpenPlaylistCommand.Execute(_lib.Playlists.PlaylistCards[0]);

        Assert.Equal($"{MusicPageState.PlaylistDetailPrefix}{id}", _lib.Page.Category);
        Assert.True(_lib.Detail.IsPlaylist);
        Assert.Equal("夜跑", _lib.Detail.PlaylistName);
        Assert.Equal("Localization.CMusic_Music.Category.Playlist", _lib.Detail.ContextKind);
        Assert.Equal("c.mp3", Assert.Single(_lib.Detail.Tracks.Rows).Track.FilePath);
    }

    [Fact]
    public async Task OpenPlaylist_ThatWasDeleted_FallsBackToWall()
    {
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("待删");
        await _lib.Playlists.DeleteAsync(id);

        _lib.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{id}";

        Assert.Equal(MusicPageState.Playlists, _lib.Page.Category);
    }

    [Fact]
    public void ToggleFavorite_OnAlbum_FlipsWholeAlbum()
    {
        _lib.Page.Category = MusicPageState.Albums;
        _lib.Library.Cards.OpenAlbumCommand.Execute(_lib.Library.Albums[0]);

        _lib.Detail.ToggleFavoriteCommand.Execute(null);
        Assert.All(_lib.Detail.Tracks.Rows, row => Assert.True(row.IsFavorite));
        Assert.Equal(2, _lib.Service<ITrackLibrary>().Favorites().Count);

        _lib.Detail.ToggleFavoriteCommand.Execute(null);
        Assert.All(_lib.Detail.Tracks.Rows, row => Assert.False(row.IsFavorite));
        Assert.Empty(_lib.Service<ITrackLibrary>().Favorites());
    }

    [Fact]
    public void OpenAlbumRequestedEvent_OpensDetailForKnownAlbumKey()
    {
        var albumKey = _lib.Database.FindTrack("c.mp3")!.AlbumKey;

        _lib.Bus.Publish(new MusicOpenAlbumRequestedEvent(albumKey));

        Assert.Equal(MusicPageState.AlbumDetail, _lib.Page.Category);
        Assert.Equal("专辑二", _lib.Detail.ContextTitle);
    }

    [Fact]
    public void OpenAlbumRequestedEvent_ForUnknownKey_Ignores()
    {
        _lib.Bus.Publish(new MusicOpenAlbumRequestedEvent("missing-key"));

        Assert.Equal(MusicPageState.Home, _lib.Page.Category);
    }

    [Fact]
    public void OpenArtistRequestedEvent_OpensDetailForKnownArtist()
    {
        _lib.Bus.Publish(new MusicOpenArtistRequestedEvent("歌手二"));

        Assert.Equal(MusicPageState.ArtistDetail, _lib.Page.Category);
        Assert.Equal("歌手二", _lib.Detail.ContextTitle);
    }
}
