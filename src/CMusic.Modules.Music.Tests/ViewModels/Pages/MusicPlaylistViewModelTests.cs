using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>歌单:墙上的卡片、详情装载与建/改名/删/收歌/移歌/排序/M3U 导入。</summary>
public sealed class MusicPlaylistViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicPlaylistViewModelTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task EmptyWall_ShowsEmptyState_WithCreateTile()
    {
        _lib.Page.Category = MusicPageState.Playlists;

        Assert.True(_lib.Page.ShowPlaylists);
        Assert.True(_lib.Playlists.IsEmpty);
        Assert.Equal(0, _lib.Playlists.CardCount);
        // 新建卡恒在场(原型 renderPlaylists 末格恒挂),空态提示与它同场
        Assert.Single(_lib.Playlists.Wall);
        Assert.IsType<PlaylistWallItem.Create>(_lib.Playlists.Wall[0]);
        Assert.StartsWith("Localization.CMusic_Music.Status.PlaylistsFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task CreatePlaylist_AddsCardAndTrailingCreateTile()
    {
        _lib.Page.Category = MusicPageState.Playlists;
        _lib.Playlists.NewPlaylistName = "  夜跑  ";

        await _lib.Playlists.CreatePlaylistAsync();

        Assert.False(_lib.Playlists.IsEmpty);
        Assert.Equal(1, _lib.Playlists.CardCount);
        Assert.Equal("夜跑", Assert.Single(_lib.Playlists.PlaylistCards).Name);
        Assert.Equal([typeof(PlaylistWallItem.Existing), typeof(PlaylistWallItem.Create)],
            _lib.Playlists.Wall.Select(w => w.GetType()).ToList());
        Assert.Equal(string.Empty, _lib.Playlists.NewPlaylistName);
        Assert.StartsWith("Localization.CMusic_Music.Status.PlaylistCreatedFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task CreatePlaylist_WithoutName_ReportsAndCreatesNothing()
    {
        _lib.Page.Category = MusicPageState.Playlists;

        await _lib.Playlists.CreatePlaylistAsync();

        Assert.Empty(_lib.Database.GetPlaylists());
        Assert.StartsWith("Localization.CMusic_Music.Status.PlaylistNameRequired", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task PlaylistDetail_OpenAddRemoveMoveRenameDelete()
    {
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("夜跑");

        // 进详情:新单为空
        _lib.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{id}";
        Assert.True(_lib.Detail.IsPlaylist);
        Assert.Equal("夜跑", _lib.Detail.ContextTitle);
        Assert.Empty(_lib.Detail.Tracks.Rows);

        // 收两首:详情页内加入,列表即时可见(重载事件带动)
        await _lib.Playlists.AddTrackAsync(id, "a.mp3");
        await _lib.Playlists.AddTrackAsync(id, "b.mp3");
        Assert.Equal(["a.mp3", "b.mp3"], _lib.Detail.Tracks.Rows.Select(r => r.Track.FilePath).ToList());

        // 歌单内下移
        await _lib.Playlists.MoveTrackAsync(id, "a.mp3", 1);
        Assert.Equal(["b.mp3", "a.mp3"], _lib.Detail.Tracks.Rows.Select(r => r.Track.FilePath).ToList());

        // 移歌
        await _lib.Playlists.RemoveTrackAsync(id, "a.mp3");
        Assert.Equal("b.mp3", Assert.Single(_lib.Detail.Tracks.Rows).Track.FilePath);

        // 改名:头图卡即时跟随
        await _lib.Detail.RenamePlaylistAsync("晨跑");
        Assert.Equal("晨跑", _lib.Database.GetPlaylists()[0].Name);
        Assert.Equal("晨跑", _lib.Detail.ContextTitle);

        // 删单回落歌单墙
        await _lib.Detail.DeletePlaylistAsync();
        Assert.Equal(MusicPageState.Playlists, _lib.Page.Category);
        Assert.Empty(_lib.Database.GetPlaylists());
    }

    [Fact]
    public async Task AddTrack_Duplicate_SkipsTheInsert_AndSaysSo()
    {
        // 原型语义:重复加入不重复入库并明说(库里 ON CONFLICT 天然去重,这里把「已有这首」讲出来)
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("夜跑");
        await _lib.Playlists.AddTrackAsync(id, "a.mp3");
        Assert.StartsWith("Localization.CMusic_Music.Status.AddedToPlaylistFormat", _lib.Module.StatusLine);

        await _lib.Playlists.AddTrackAsync(id, "a.mp3"); // 同一首再收一次

        Assert.Single(_lib.Database.GetPlaylistTracks(id)); // 不重复入库
        Assert.StartsWith("Localization.CMusic_Music.Status.AlreadyInPlaylistFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task RowPlay_InPlaylistDetail_EnqueuesWholePlaylist()
    {
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("夜跑");
        await _lib.Playlists.AddTrackAsync(id, "b.mp3");
        _lib.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{id}";

        _lib.Detail.Tracks.Rows[0].PlayCommand.Execute(null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Single(_lib.NowPlaying.Queue);
        Assert.EndsWith("b.mp3", _lib.NowPlaying.CurrentItem!.PlayTarget); // PlayTarget 存完整路径
    }

    [Fact]
    public async Task PlaylistCardPlay_EnqueuesFromTheTop()
    {
        var id = await _lib.Playlists.CreatePlaylistNamedAsync("夜跑");
        await _lib.Playlists.AddTrackAsync(id, "a.mp3");
        await _lib.Playlists.AddTrackAsync(id, "b.mp3");
        _lib.Page.Category = MusicPageState.Playlists;

        _lib.Playlists.PlayPlaylistCommand.Execute(_lib.Playlists.PlaylistCards[0]);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Equal(2, _lib.NowPlaying.Queue.Count);
        Assert.Equal("歌A", _lib.NowPlaying.CurrentItem?.Title);
    }

    [Fact]
    public async Task PlaylistCardPlay_WithoutTracks_RequestsNothing()
    {
        await _lib.Playlists.CreatePlaylistNamedAsync("空单");
        _lib.Page.Category = MusicPageState.Playlists;

        _lib.Playlists.PlayPlaylistCommand.Execute(_lib.Playlists.PlaylistCards[0]);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null, 300);

        Assert.Empty(_lib.NowPlaying.Queue);
    }

    [Fact]
    public async Task ImportFromM3U_KeepsLibraryTracksOnly_AndReportsTotal()
    {
        _lib.Page.Category = MusicPageState.Playlists;
        var fullB = Path.Combine(_lib.Root, "b.mp3");

        await _lib.Playlists.ImportFromM3UAsync("导入歌单", ["a.mp3", fullB, "E:/outside/x.mp3", "http://stream.example/live"]);

        var playlist = _lib.Database.GetPlaylists().Single(p => p.Name == "导入歌单");
        Assert.Equal(["a.mp3", "b.mp3"], _lib.Database.GetPlaylistTracks(playlist.Id).Select(t => t.FilePath).ToList());
        Assert.StartsWith("Localization.CMusic_Music.Status.ImportDoneFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task ImportFromM3U_WithoutName_ReportsAndCreatesNothing()
    {
        await _lib.Playlists.ImportFromM3UAsync("  ", ["a.mp3"]);

        Assert.Empty(_lib.Database.GetPlaylists());
        Assert.StartsWith("Localization.CMusic_Music.Status.PlaylistNameRequired", _lib.Module.StatusLine);
    }
    // —— 页内编辑器(原型 .playlist-editor:M164-4) ——

    [Fact]
    public async Task CreateEditor_EmptyName_ShowsRequiredError_AndKeepsFormOpen()
    {
        _lib.Playlists.OpenCreateEditorCommand.Execute(null);
        Assert.True(_lib.Playlists.ShowEditor);

        _lib.Playlists.EditorName = "   ";
        await _lib.Playlists.ConfirmEditorCommand.ExecuteAsync(null);

        Assert.Equal("Localization.CMusic_Music.View.PlaylistEditorErrorRequired", _lib.Playlists.EditorError);
        Assert.True(_lib.Playlists.ShowEditor); // 错误留在表单里,不收起
        Assert.Empty(_lib.Database.GetPlaylists());
    }

    [Fact]
    public async Task CreateEditor_DuplicateName_ShowsDuplicateError()
    {
        _lib.Database.CreatePlaylist("晨跑");
        _lib.Playlists.OpenCreateEditorCommand.Execute(null);
        _lib.Playlists.EditorName = "晨跑";

        await _lib.Playlists.ConfirmEditorCommand.ExecuteAsync(null);

        Assert.Equal("Localization.CMusic_Music.View.PlaylistEditorErrorDuplicate", _lib.Playlists.EditorError);
        Assert.True(_lib.Playlists.ShowEditor);
    }

    [Fact]
    public async Task CreateEditor_OverlongName_ShowsTooLongError()
    {
        _lib.Playlists.OpenCreateEditorCommand.Execute(null);
        _lib.Playlists.EditorName = new string('长', MusicPlaylistViewModel.PlaylistNameLimit + 1);

        await _lib.Playlists.ConfirmEditorCommand.ExecuteAsync(null);

        Assert.Equal("Localization.CMusic_Music.View.PlaylistEditorErrorTooLong", _lib.Playlists.EditorError);
    }

    [Fact]
    public async Task CreateEditor_ValidName_CreatesAndCloses()
    {
        _lib.Playlists.OpenCreateEditorCommand.Execute(null);
        _lib.Playlists.EditorName = " 深夜开车 ";

        await _lib.Playlists.ConfirmEditorCommand.ExecuteAsync(null);

        Assert.False(_lib.Playlists.ShowEditor);
        Assert.Equal(string.Empty, _lib.Playlists.EditorName);
        Assert.Equal("深夜开车", Assert.Single(_lib.Database.GetPlaylists()).Name);
    }

    [Fact]
    public void CancelEditor_ClosesAndClearsError()
    {
        _lib.Playlists.OpenCreateEditorCommand.Execute(null);
        _lib.Playlists.EditorError = "占位";

        _lib.Playlists.CancelEditorCommand.Execute(null);

        Assert.False(_lib.Playlists.ShowEditor);
        Assert.Equal(string.Empty, _lib.Playlists.EditorError);
    }

}
