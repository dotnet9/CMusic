using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell;

/// <summary>主区当前视图的派生状态:面包屑随模块 / 播放页 / 音乐页名变化,结果变了才通知。</summary>
public sealed class ShellContentStateTests : IDisposable
{
    private readonly MusicTestLibrary _library = new();
    private readonly ShellContentState _state = new();
    private int _changes;

    public ShellContentStateTests()
    {
        _library.SeedThreeTracks();
        _library.Module.Reload();
        _state.SetPlayer(_library.NowPlaying);
        _state.SetMusicPage(_library.Page);
        _state.Changed += (_, _) => _changes++;
    }

    public void Dispose() => _library.Dispose();

    [Fact]
    public void PlayerPage_Expansion_SetsCrumbAndFlag_AndCollapsesBack()
    {
        Assert.Equal(_library.Page.Crumb, _state.Crumb);
        Assert.False(_state.IsPlayerPage);
        var before = _changes;

        _library.NowPlaying.IsExpanded = true;

        Assert.True(_state.IsPlayerPage);
        Assert.Equal(Tr.R(Lang.Player.PlayerCenter), _state.Crumb);
        Assert.Equal(before + 1, _changes);

        _library.NowPlaying.IsExpanded = false;

        Assert.False(_state.IsPlayerPage);
        Assert.Equal(_library.Page.Crumb, _state.Crumb);
        Assert.Equal(before + 2, _changes);
    }

    [Fact]
    public void OtherPlayerProperties_DoNotNotify()
    {
        var before = _changes;

        _library.NowPlaying.Volume = 0.33;
        _library.NowPlaying.Mode = CMusic.Modules.Music.Domain.Playback.MusicPlayMode.Shuffle;

        Assert.Equal(before, _changes);
    }

    [Fact]
    public void SettingsAndAiModules_WinOverThePlayerPage()
    {
        _state.SetModule("settings");
        Assert.Equal(Tr.R(ShellLang.Nav.Settings), _state.Crumb);

        _library.NowPlaying.IsExpanded = true;

        Assert.False(_state.IsPlayerPage); // 设置页占着内容区,播放页展开态不算数
        Assert.Equal(Tr.R(ShellLang.Nav.Settings), _state.Crumb);

        _state.SetModule("ai");
        Assert.Equal(Tr.R(ShellLang.Nav.Ai), _state.Crumb);

        _state.SetModule("music");

        Assert.True(_state.IsPlayerPage);
        Assert.Equal(Tr.R(Lang.Player.PlayerCenter), _state.Crumb);
    }

    [Fact]
    public void Crumb_FollowsTheMusicPage_WhilePlayerPageIsClosed()
    {
        var home = _state.Crumb;
        var before = _changes;

        _library.Page.Category = MusicPageState.Radio;

        Assert.NotEqual(home, _state.Crumb);
        Assert.Equal(_library.Page.Crumb, _state.Crumb);
        Assert.Equal(before + 1, _changes);
    }

    [Fact]
    public void Reattaching_StopsFollowingTheOldPlayerAndPage()
    {
        using var second = new MusicTestLibrary();
        second.SeedThreeTracks();
        second.Module.Reload();
        _state.SetPlayer(second.NowPlaying);
        _state.SetMusicPage(second.Page);
        var before = _changes;

        _library.NowPlaying.IsExpanded = true;
        _library.Page.Category = MusicPageState.Radio;

        Assert.False(_state.IsPlayerPage); // 旧播放中心不再影响(换库后整棵对象图都换)
        Assert.Equal(second.Page.Crumb, _state.Crumb);
        Assert.Equal(before, _changes);

        second.NowPlaying.IsExpanded = true;

        Assert.True(_state.IsPlayerPage);
        Assert.Equal(before + 1, _changes);
    }

    [Fact]
    public void Category_IsReportedEvenWhenTheCrumbStaysTheSame()
    {
        _library.Page.Category = MusicPageState.Library;
        var crumb = _state.Crumb;
        var before = _changes;

        _library.Page.Category = MusicPageState.Albums; // 面包屑仍是「本地曲库」,但页面已经不是歌曲列表

        Assert.Equal(crumb, _state.Crumb);
        Assert.Equal(MusicPageState.Albums, _state.Category);
        Assert.Equal(before + 1, _changes);
    }

    [Fact]
    public void MissingPage_FallsBackToTheMusicModuleName()
    {
        var state = new ShellContentState();

        state.SetMusicPage(null);

        Assert.Equal(Tr.R(ShellLang.Nav.Music), state.Crumb);
    }
}
