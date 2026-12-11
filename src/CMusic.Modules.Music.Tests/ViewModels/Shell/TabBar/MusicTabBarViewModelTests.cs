using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell.TabBar;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell.TabBar;

/// <summary>底部 Tab 条(原型定稿 v2:四枚):当前页对应的那一枚亮着(至多一枚),点了把键交给外壳给的路由。</summary>
public sealed class MusicTabBarViewModelTests
{
    [Fact]
    public void StartsFresh_WithFourTabs_AndNoneLit()
    {
        var bar = new MusicTabBarViewModel(_ => Task.CompletedTask);

        Assert.Equal(4, bar.Tabs.Count);
        Assert.All(bar.Tabs, tab => Assert.False(tab.IsCurrent));
        Assert.Null(bar.CurrentKey);
    }

    [Fact]
    public async Task Select_HandsTheKeyToTheShell()
    {
        var opened = new List<string>();
        var bar = new MusicTabBarViewModel(key =>
        {
            opened.Add(key);
            return Task.CompletedTask;
        });

        await bar.SelectCommand.ExecuteAsync("radio");

        Assert.Equal(new[] { "radio" }, opened);
    }

    [Fact]
    public async Task Select_WithoutAKey_DoesNothing()
    {
        var opened = 0;
        var bar = new MusicTabBarViewModel(_ =>
        {
            opened++;
            return Task.CompletedTask;
        });

        await bar.SelectCommand.ExecuteAsync(null);

        Assert.Equal(0, opened);
    }

    [Fact]
    public void Sync_LightsTheTabOfTheCurrentPage_AndOnlyThatOne()
    {
        var bar = new MusicTabBarViewModel(_ => Task.CompletedTask);

        bar.Sync(MusicPageState.Albums, musicPageShown: true, settingsShown: false);

        Assert.Equal("library", bar.CurrentKey);
        Assert.Equal(new[] { false, true, false, false }, bar.Tabs.Select(t => t.IsCurrent).ToArray());
    }

    [Fact]
    public void Sync_MovesTheLight_AndCanLeaveEveryTabDark()
    {
        var bar = new MusicTabBarViewModel(_ => Task.CompletedTask);

        bar.Sync(MusicPageState.Home, true, false);
        Assert.Equal("home", bar.CurrentKey);

        bar.Sync(MusicPageState.Home, true, true);
        Assert.Equal("settings", bar.CurrentKey);

        bar.Sync(MusicPageState.Recent, true, false);
        Assert.Null(bar.CurrentKey);
        Assert.All(bar.Tabs, tab => Assert.False(tab.IsCurrent));
    }

    [Fact]
    public void ChangingPages_RaisesNotificationsOnTheTabsThatChanged()
    {
        var bar = new MusicTabBarViewModel(_ => Task.CompletedTask);
        var changed = new List<string?>();
        foreach (var tab in bar.Tabs)
        {
            tab.PropertyChanged += (_, e) => changed.Add($"{tab.Key}:{e.PropertyName}");
        }

        bar.Sync(MusicPageState.Radio, true, false);

        Assert.Equal(new[] { "radio:IsCurrent" }, changed);
    }
}
