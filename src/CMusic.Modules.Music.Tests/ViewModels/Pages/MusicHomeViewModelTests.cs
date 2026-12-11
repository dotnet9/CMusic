using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>音乐馆(首页):统计、最近在听、精选专辑、快速进入;起播与换页都发总线事件。</summary>
public sealed class MusicHomeViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly List<MusicPlayRequestedEvent> _plays = [];

    public MusicHomeViewModelTests()
    {
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(Capture);
        _lib.SeedThreeTracks();
        _lib.Module.Reload();
    }

    public void Dispose()
    {
        _lib.Bus.Unsubscribe<MusicPlayRequestedEvent>(Capture);
        _lib.Dispose();
    }

    private void Capture(MusicPlayRequestedEvent e) => _plays.Add(e);

    [Fact]
    public void Load_FillsStatsRecentAlbumsAndQuickLinks()
    {
        Assert.True(_lib.Page.ShowHome);
        Assert.False(_lib.Home.IsEmpty);
        Assert.Equal((3L, 2, 2, 600L), (_lib.Home.Stats.Tracks, _lib.Home.Stats.Albums, _lib.Home.Stats.Artists,
            _lib.Home.Stats.TotalBytes));

        Assert.Equal(["c.mp3", "a.mp3"], _lib.Home.Recent.Rows.Select(r => r.Track.FilePath).ToList()); // 只统计播过的,最新在前
        Assert.Equal(2, _lib.Home.Albums.Count); // 专辑一(2 首)在前
        Assert.Equal("专辑一", _lib.Home.Albums[0].Album);
        Assert.Equal("专辑二", _lib.Home.FeatureAlbum?.Album); // 最近在听那首所在的专辑上唱盘
        Assert.Equal(
        [
            MusicPageState.Recent, MusicPageState.Favorites, MusicPageState.Library, MusicPageState.Radio,
        ], _lib.Home.QuickLinks.Select(q => q.Target).ToList());
    }

    [Fact]
    public void RecentRows_CarryTheSameMenuAsLibraryRows()
    {
        var rows = _lib.Home.Recent.Rows.ToList();

        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.True(row.HasActions)); // 首页的行也有 ⋯ 菜单(原型 rowmenu)
        Assert.All(rows, row => Assert.True(row.CanToggleFavorite));
        Assert.All(rows, row => Assert.Equal(Lang.View.Favorite, Assert.IsType<TrackMenuAction>(row.MenuItems[0]).Header));
    }

    [Fact]
    public void EmptyLibrary_ShowsEmptyState()
    {
        using var empty = new MusicTestLibrary();
        empty.Module.Reload();

        Assert.True(empty.Home.IsEmpty);
        Assert.Empty(empty.Home.Recent.Rows);
        Assert.Empty(empty.Home.Albums);
        Assert.Null(empty.Home.FeatureAlbum);
        Assert.Equal(4, empty.Home.QuickLinks.Count);
    }

    [Fact]
    public void ShuffleAll_PublishesWholeLibraryAsOneQueue()
    {
        _lib.Home.ShuffleAllCommand.Execute(null);

        var request = Assert.Single(_plays);
        Assert.Equal(3, request.Items.Count);
        Assert.Equal(0, request.StartIndex);
        Assert.Contains(request.BumpPath, new[] { "a.mp3", "b.mp3", "c.mp3" });
        Assert.StartsWith("Localization.CMusic_Music.Home.ShuffleStarted", request.StatusText);
    }

    [Fact]
    public async Task ShuffleAllAsync_PublishesTheSameQueue_AsTheAwaitableEntry()
    {
        // --resume 回落路径的直连入口(M169 补):与 Hero 命令同一实现,宿主可 await。
        await _lib.Home.ShuffleAllAsync();

        var request = Assert.Single(_plays);
        Assert.Equal(3, request.Items.Count);
        Assert.Equal(0, request.StartIndex);
        Assert.Contains(request.BumpPath, new[] { "a.mp3", "b.mp3", "c.mp3" });
        Assert.StartsWith("Localization.CMusic_Music.Home.ShuffleStarted", request.StatusText);
    }

    [Fact]
    public async Task ShuffleAllAsync_WithEmptyLibrary_PublishesNothing()
    {
        using var empty = new MusicTestLibrary();
        var plays = new List<MusicPlayRequestedEvent>();
        void Capture(MusicPlayRequestedEvent e) => plays.Add(e);
        empty.Bus.Subscribe<MusicPlayRequestedEvent>(Capture);
        empty.Module.Reload();
        try
        {
            await empty.Home.ShuffleAllAsync();
            Assert.Empty(plays); // 空库不发起播请求(订阅失效会让这条空过,须与命令同一泛型形式)
        }
        finally
        {
            empty.Bus.Unsubscribe<MusicPlayRequestedEvent>(Capture);
        }
    }

    [Fact]
    public void ChooseFolder_PublishesOpenLibraryIntent()
    {
        // 空态「选择音乐文件夹」(M170):模块只发意图,选目录与开库在宿主壳视图(ShellNavigation)。
        var opened = new List<MusicOpenLibraryRequestedEvent>();
        void Capture(MusicOpenLibraryRequestedEvent e) => opened.Add(e);
        _lib.Bus.Subscribe<MusicOpenLibraryRequestedEvent>(Capture);
        try
        {
            _lib.Home.ChooseFolderCommand.Execute(null);
        }
        finally
        {
            _lib.Bus.Unsubscribe<MusicOpenLibraryRequestedEvent>(Capture);
        }

        Assert.Single(opened);
    }

    [Fact]
    public void PlayAlbum_EnqueuesAlbumTracksFromTheTop()
    {
        _lib.Home.PlayAlbumCommand.Execute(_lib.Home.Albums[0]);

        var request = Assert.Single(_plays);
        Assert.Equal(2, request.Items.Count);
        Assert.Equal("a.mp3", request.BumpPath); // 专辑首曲计一次播放
        Assert.StartsWith("Localization.CMusic_Music.Status.PlayingFormat", request.StatusText);
    }

    [Fact]
    public void PlayAlbum_WithoutTarget_PublishesNothing()
    {
        _lib.Home.PlayAlbumCommand.Execute(null);

        Assert.Empty(_plays);
    }

    [Fact]
    public void SearchMusic_AndNavigate_RequestPageSwitch()
    {
        _lib.Home.SearchMusicCommand.Execute(null);
        Assert.Equal(MusicPageState.Search, _lib.Page.Category);

        _lib.Home.NavigateCommand.Execute(MusicPageState.Radio);
        Assert.Equal(MusicPageState.Radio, _lib.Page.Category);
    }
}
