using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.Views;
using CMusic.Modules.Music.Views.Player;
using CMusic.Modules.Music.Views.Shell;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using LucideIcon = TKCode.Arc.Icons.Lucide.LucideIcon;
using LucideIconKind = TKCode.Arc.Icons.Lucide.LucideIconKind;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Shell;

/// <summary>
/// 外壳版式跟窗口宽度走(原型三档媒体查询:宽 / ≤1050 中 / ≤700 窄):宽窗是侧栏 208,中窗侧栏 190、留白 24,
/// 窗口拉到 700 以下侧栏收起、那一列归零、底部出五 Tab 条(⌂ 音乐馆 / ⌕ 搜歌 / ▤ 曲库 / ◉ 电台 / ⚙ 设置),
/// 面包屑收起、搜索框撑满,浮窗抬到底部 Tab 之上;拉回宽窗一切复原。
/// </summary>
public sealed class NarrowShellUiTests : MusicUiTests
{
    private static T Find<T>(Window window, string @class) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(c => c.Classes.Contains(@class));

    private static double LeftIn(Control control, Window window) => control.TranslatePoint(new Point(0, 0), window)!.Value.X;

    private static double BottomIn(Control control, Window window) =>
        control.TranslatePoint(new Point(0, control.Bounds.Height), window)!.Value.Y;

    private static object BrushOf(string key)
    {
        // 调色板按主题字典分深浅:界面会话固定深色,照深色字典取。
        Avalonia.Application.Current!.TryFindResource(key, ThemeVariant.Dark, out var brush);
        return Assert.IsAssignableFrom<IBrush>(brush);
    }

    private static async Task ResizeAsync(Window window, double width, double height)
    {
        window.Width = width;
        window.Height = height;
        // Avalonia 12 的 Window 没有公开的 Resize(SignalResize 一类也收进了内部):改 Width / Height 让窗口自己重设客户区,
        // 无头窗口照常广播 Resized,壳视图的 SizeChanged 随之触发。
        await HeadlessUi.SettleAsync();
        Assert.Equal((width, height), (window.Bounds.Width, window.Bounds.Height)); // 窗口真被拉动
    }

    private static async Task<MusicTestApp> OpenShellAsync()
    {
        var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();
        return app;
    }

    private static TextBlock CrumbOf(Window window) =>
        HeadlessUi.Visible<MusicTopBar>(window).Single().GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("crumb"));

    private static List<ArcButton> TabKeys(Window window) =>
        Find<Border>(window, "mobiletabs").GetVisualDescendants().OfType<ArcButton>().Where(b => b.Classes.Contains("mtab")).ToList();

    private static bool IsLit(ArcButton tab) => tab.Classes.Contains("mtabcur");

    [Fact]
    public Task WideWindow_ShowsTheSidebar_AndNoTabBar() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        Assert.Equal(ShellTier.Wide, app.App.Layout.Tier);
        var sidebar = HeadlessUi.Visible<MusicSidebarView>(app.Window).Single();
        var main = Find<Border>(app.Window, "mainarea");
        Assert.Equal(208.0, sidebar.Bounds.Width, 1); // 原型 .app 第一列
        Assert.Equal(208.0, LeftIn(main, app.Window) - main.Margin.Left, 0); // 主区(扣掉它自己的留白)紧挨侧栏;排版取整到像素
        Assert.Equal(46.24, main.Margin.Left, 2); // 1360 × 3.4vw
        Assert.False(Find<Border>(app.Window, "mobiletabs").IsEffectivelyVisible); // 原型 .mobile-tabs{display:none}
        Assert.False(CrumbOf(app.Window).IsEffectivelyVisible); // 原型定稿:首页是内容页,面包屑不显示(搜索框已收口到标题栏)
    });

    [Fact]
    public Task MediumWindow_NarrowsTheSidebarTo190_AndThePaddingTo24() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 900, 800);

        Assert.Equal(ShellTier.Medium, app.App.Layout.Tier);
        var sidebar = HeadlessUi.Visible<MusicSidebarView>(app.Window).Single();
        var main = Find<Border>(app.Window, "mainarea");
        Assert.Equal(190.0, sidebar.Bounds.Width, 1); // @media(max-width:1050px) .app{grid-template-columns:190px …}
        Assert.Equal(190.0, LeftIn(main, app.Window) - main.Margin.Left, 0);
        Assert.Equal(24.0, main.Margin.Left, 1);
        Assert.False(Find<Border>(app.Window, "mobiletabs").IsEffectivelyVisible);
    });

    [Fact]
    public Task NarrowWindow_DropsTheSidebarColumn_AndPutsTheTabBarUnderneath() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);

        Assert.Equal(ShellTier.Narrow, app.App.Layout.Tier);
        var main = Find<Border>(app.Window, "mainarea");
        Assert.Empty(HeadlessUi.Visible<MusicSidebarView>(app.Window)); // .sidebar{display:none}
        Assert.Equal(0.0, LeftIn(main, app.Window) - main.Margin.Left, 1); // 侧栏那一列归零,主区从窗口最左开始
        Assert.Equal(640.0, main.Bounds.Width + main.Margin.Left + main.Margin.Right, 1); // 连留白占满整窗
        Assert.Equal(16.0, main.Margin.Left, 1); // main{padding:18px 16px 130px}
        var tabs = Find<Border>(app.Window, "mobiletabs");
        Assert.True(tabs.IsEffectivelyVisible); // .mobile-tabs{display:grid}
        Assert.Equal(50.0, tabs.Bounds.Height, 1); // height:50px
        Assert.Equal((0.0, 640.0), (LeftIn(tabs, app.Window), tabs.Bounds.Width)); // left:0;right:0
        Assert.Equal(860.0, BottomIn(tabs, app.Window), 1); // bottom:0,贴窗口底
        Assert.Equal(ShellLayoutState.TabBarHeight, tabs.Bounds.Height);
    });

    [Fact]
    public Task NarrowWindow_HidesTheCrumb_AndTightensTheBar() => Ui(async () =>
    {
        using var app = await OpenShellAsync();
        var wideMargin = HeadlessUi.Visible<MusicTopBar>(app.Window).Single().GetVisualDescendants().OfType<Grid>()
            .First(g => g.Classes.Contains("topbar")).Margin;
        Assert.Equal(new Thickness(0, 24, 0, 26), wideMargin);

        await ResizeAsync(app.Window, 640, 860);

        var topBar = HeadlessUi.Visible<MusicTopBar>(app.Window).Single();
        var bar = topBar.GetVisualDescendants().OfType<Grid>().First(g => g.Classes.Contains("topbar"));
        Assert.Equal(new Thickness(0, 18, 0, 20), bar.Margin); // main 上留白 18 + .topbar{margin-bottom:20px}(单列顶栏,无列间距)
        Assert.False(CrumbOf(app.Window).IsEffectivelyVisible); // .crumb{display:none}(搜索已收口到标题栏,顶栏无搜索框)
    });

    [Fact]
    public Task TheTabBar_ShowsTheFourTabs_AndLightsTheCurrentPage() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);

        var tabs = TabKeys(app.Window);
        Assert.Equal(
            new[] { "首页", "曲库", "电台", "设置" },
            tabs.Select(HeadlessUi.TextOf).ToArray());
        Assert.Equal((0.0, 640.0), (LeftIn(tabs[0], app.Window), tabs[^1].TranslatePoint(new Point(tabs[^1].Bounds.Width, 0), app.Window)!.Value.X));
        Assert.All(tabs, tab => Assert.Equal(160.0, tab.Bounds.Width, 1)); // repeat(4,1fr)
        var icons = tabs.Select(tab => tab.GetVisualDescendants().OfType<LucideIcon>().Single()).ToList();
        Assert.Equal(
            new[] { LucideIconKind.Home, LucideIconKind.LibraryBig, LucideIconKind.Radio, LucideIconKind.Settings },
            icons.Select(icon => icon.Kind).ToArray()); // ⌂ ▤ ◉ ⚙
        Assert.All(icons, icon => Assert.Equal(15.0, icon.Size, 1)); // span{font-size:15px}
        Assert.All(tabs, tab => Assert.Equal(11.0, tab.GetVisualDescendants().OfType<TextBlock>().First().FontSize, 1)); // font-size:11px

        Assert.Equal(new[] { true, false, false, false }, tabs.Select(IsLit).ToArray()); // 开库落在首页
        Assert.Same(BrushOf("CMusicModeResource"), tabs[0].GetVisualDescendants().OfType<TextBlock>().First().Foreground); // .active 取 accent-text
        Assert.Same(BrushOf("CMusicMutedText"), tabs[1].GetVisualDescendants().OfType<TextBlock>().First().Foreground); // 其余 muted
    });

    [Fact]
    public Task TappingATab_NavigatesThere_AndMovesTheLight() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);
        var tabs = TabKeys(app.Window);
        var page = app.App.MusicModule!.Page;

        await HeadlessUi.ClickAsync(app.Window, tabs[2]);
        Assert.Equal(MusicPageState.Radio, page.Category);
        Assert.Equal(new[] { false, false, true, false }, tabs.Select(IsLit).ToArray());

        await HeadlessUi.ClickAsync(app.Window, tabs[3]);
        Assert.Equal("settings", app.App.CurrentModule);
        Assert.Equal(new[] { false, false, false, true }, tabs.Select(IsLit).ToArray());
        Assert.Equal(Tr.R(ShellLang.Nav.Settings), CrumbOf(app.Window).Text);

        await HeadlessUi.ClickAsync(app.Window, tabs[0]);
        Assert.Equal("music", app.App.CurrentModule);
        Assert.Equal(MusicPageState.Home, page.Category);
        Assert.Equal(new[] { true, false, false, false }, tabs.Select(IsLit).ToArray());
    });

    [Fact]
    public Task PagesWithoutATab_LeaveTheBarDark_LikeThePrototype() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);
        var tabs = TabKeys(app.Window);
        var page = app.App.MusicModule!.Page;

        page.Category = MusicPageState.Recent; // 原型高亮是「视图键精确相等」:最近播放没有对应的 Tab
        await HeadlessUi.SettleAsync();
        Assert.All(tabs, tab => Assert.False(IsLit(tab)));

        page.Category = MusicPageState.Albums; // 曲库页的四个 Tab 共用「曲库」这一枚
        await HeadlessUi.SettleAsync();
        Assert.Equal(new[] { false, true, false, false }, tabs.Select(IsLit).ToArray());

        app.App.NowPlaying!.IsExpanded = true; // 播放中心占住内容区
        await HeadlessUi.SettleAsync();
        Assert.All(tabs, tab => Assert.False(IsLit(tab)));

        app.App.NowPlaying.IsExpanded = false;
        await HeadlessUi.SettleAsync();
        Assert.Equal(new[] { false, true, false, false }, tabs.Select(IsLit).ToArray());
    });

    [Fact]
    public Task GrowingBackToWide_BringsTheSidebarBack_AndTakesTheTabBarAway() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);
        await ResizeAsync(app.Window, 700, 800); // 断点两侧各量一次
        Assert.Equal(ShellTier.Narrow, app.App.Layout.Tier);
        await ResizeAsync(app.Window, 701, 800);
        Assert.Equal(ShellTier.Medium, app.App.Layout.Tier);

        await ResizeAsync(app.Window, 1360, 860);

        Assert.Equal(ShellTier.Wide, app.App.Layout.Tier);
        Assert.Equal(208.0, HeadlessUi.Visible<MusicSidebarView>(app.Window).Single().Bounds.Width, 1);
        Assert.False(Find<Border>(app.Window, "mobiletabs").IsEffectivelyVisible);
        Assert.False(CrumbOf(app.Window).IsEffectivelyVisible); // 原型定稿:内容页面包屑不显示
    });

    [Fact]
    public Task NarrowWindow_LiftsTheAiDockAboveTheTabBar_AndCapsItsHeight() => Ui(async () =>
    {
        using var app = new ScriptedAiApp();
        await app.OpenDockAsync();
        await ResizeAsync(app.Window, 640, 860);

        var dock = (Control)app.Dock().Parent!;
        Assert.Equal((390.0, 440.0), (dock.Bounds.Width, dock.Bounds.Height)); // height:min(440px,60vh)
        Assert.Equal(860 - 142, BottomIn(dock, app.Window), 1); // bottom:142px = 底部 Tab 50 + 92
        Assert.Equal(640 - 22, dock.TranslatePoint(new Point(dock.Bounds.Width, 0), app.Window)!.Value.X, 1);

        await ResizeAsync(app.Window, 640, 600);

        Assert.Equal(360.0, dock.Bounds.Height, 1); // 窗口矮了:60vh
        Assert.Equal(600 - 142, BottomIn(dock, app.Window), 1);
    });

    [Fact]
    public Task TheToast_KeepsItsPlaceInNarrowWindows() => Ui(async () =>
    {
        using var app = await OpenShellAsync();

        await ResizeAsync(app.Window, 640, 860);

        app.Bus.Publish(new MusicToastEvent("已加入歌单「通勤」"));
        await HeadlessUi.SettleAsync();

        var toast = Find<Border>(app.Window, "toast");
        Assert.Equal(860 - 88, BottomIn(toast, app.Window), 1); // 原型窄屏没改 .toast 的 bottom:88
        Assert.Equal(320.0, LeftIn(toast, app.Window) + toast.Bounds.Width / 2, 1); // 整窗居中
    });
}
