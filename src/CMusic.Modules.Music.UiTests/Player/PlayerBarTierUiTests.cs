using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Player;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Player;

/// <summary>
/// 常驻播放条的三档版式照原型媒体查询,控件吃 Medium / Narrow 两根输入(产品壳把 ShellLayoutState 的档位绑上来,测试直接驱动):
/// 宽档 = 三栏(工具区在)、内边距 24×11(refinement)、封面 48、控制排间距 22;
/// 中档(≤1050)= 工具区收起、内边距 18×10;
/// 窄档(≤700)= 两行——曲目区一行,控制排 + 进度整行落第二行——封面 38、控制排间距 18、内边距 12×9。
/// 会话用测试壳的假播放(无头真引擎起不来,起播失败会话整个回收,播放条就隐了)。
/// </summary>
public sealed class PlayerBarTierUiTests : MusicUiTests
{
    private static MiniPlayerBar BarOf(Window window) => HeadlessUi.Visible<MiniPlayerBar>(window).Single();

    private static T Classed<T>(MiniPlayerBar bar, string @class) where T : Control =>
        bar.GetVisualDescendants().OfType<T>().Single(c => c.Classes.Contains(@class));

    /// <summary>起一次播(主页「随机播放」,假会话立刻就位),播放条有了会话才显示。</summary>
    private static async Task<MusicUiWindow> OpenPlayingShellAsync()
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);
        await HeadlessUi.SettleAsync();
        return ui;
    }

    [Fact]
    public Task WideTier_KeepsThreeColumns_WithTheTools() => Ui(async () =>
    {
        using var ui = await OpenPlayingShellAsync();
        var bar = BarOf(ui.Window);

        Assert.False(bar.Medium);
        Assert.False(bar.Narrow);
        Assert.True(Classed<StackPanel>(bar, "toolsslot").IsEffectivelyVisible); // 工具区在
        Assert.Equal(new Thickness(24, 11), Classed<Border>(bar, "playerbar").Padding);
        Assert.Equal(48.0, Classed<Border>(bar, "coverbox").Bounds.Width, 1); // .now img 48×48(refinement 定稿)
        Assert.Equal(22.0, Classed<StackPanel>(bar, "controlsrow").Spacing);

        // 一行三栏:中区与曲目区同一行(顶对齐在垂直居中的意义上)
        var now = Classed<Border>(bar, "nowslot");
        var center = Classed<StackPanel>(bar, "centerslot");
        var nowCenterY = now.TranslatePoint(new Point(0, now.Bounds.Height / 2), ui.Window)!.Value.Y;
        var centerCenterY = center.TranslatePoint(new Point(0, center.Bounds.Height / 2), ui.Window)!.Value.Y;
        Assert.Equal(nowCenterY, centerCenterY, 1);
    });

    [Fact]
    public Task MediumTier_TakesTheToolsAway() => Ui(async () =>
    {
        using var ui = await OpenPlayingShellAsync();
        var bar = BarOf(ui.Window);

        bar.Medium = true;
        await HeadlessUi.SettleAsync();

        Assert.False(Classed<StackPanel>(bar, "toolsslot").IsEffectivelyVisible); // @media 1050:.player-tools{display:none}
        Assert.Equal(new Thickness(18, 10), Classed<Border>(bar, "playerbar").Padding); // .player{padding:10px 18px}
        Assert.Equal(48.0, Classed<Border>(bar, "coverbox").Bounds.Width, 1); // 封面还是 48(refinement 定稿)
        Assert.True(Classed<StackPanel>(bar, "controlsrow").IsEffectivelyVisible); // 控制排还在

        // 一行两栏:中区还与曲目区同一行
        var now = Classed<Border>(bar, "nowslot");
        var center = Classed<StackPanel>(bar, "centerslot");
        var nowCenterY = now.TranslatePoint(new Point(0, now.Bounds.Height / 2), ui.Window)!.Value.Y;
        var centerCenterY = center.TranslatePoint(new Point(0, center.Bounds.Height / 2), ui.Window)!.Value.Y;
        Assert.Equal(nowCenterY, centerCenterY, 1);
    });

    [Fact]
    public Task NarrowTier_DropsTheCenterToASecondRow_WithTheSmallCover() => Ui(async () =>
    {
        using var ui = await OpenPlayingShellAsync();
        var bar = BarOf(ui.Window);

        bar.Medium = true;
        bar.Narrow = true;
        await HeadlessUi.SettleAsync();

        Assert.False(Classed<StackPanel>(bar, "toolsslot").IsEffectivelyVisible);
        Assert.Equal(new Thickness(12, 9), Classed<Border>(bar, "playerbar").Padding); // .player{padding:9px 12px}
        Assert.Equal(38.0, Classed<Border>(bar, "coverbox").Bounds.Width, 1); // .now img{38px}
        Assert.Equal(18.0, Classed<StackPanel>(bar, "controlsrow").Spacing); // refinement .controls{gap:18px}(700 档)

        // 两行:控制排 + 进度整行落到曲目区下面(.player-center{grid-column:1/-1;grid-row:2})
        var now = Classed<Border>(bar, "nowslot");
        var center = Classed<StackPanel>(bar, "centerslot");
        var nowBottom = now.TranslatePoint(new Point(0, now.Bounds.Height), ui.Window)!.Value.Y;
        var centerTop = center.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
        Assert.True(centerTop >= nowBottom, $"中区顶 {centerTop} 应在曲目区底 {nowBottom} 之下");
        var barRoot = Classed<Border>(bar, "playerbar");
        var barRight = barRoot.TranslatePoint(new Point(barRoot.Bounds.Width, 0), ui.Window)!.Value.X;
        var centerRight = center.TranslatePoint(new Point(center.Bounds.Width, 0), ui.Window)!.Value.X;
        Assert.Equal(barRight - 12, centerRight, 1); // 整行(原型 grid-column:1/-1):到播放条自身右缘(内边距 12)
    });

    [Fact]
    public Task BackToWide_BringsTheToolsBack() => Ui(async () =>
    {
        using var ui = await OpenPlayingShellAsync();
        var bar = BarOf(ui.Window);

        bar.Medium = true;
        bar.Narrow = true;
        await HeadlessUi.SettleAsync();
        Assert.False(Classed<StackPanel>(bar, "toolsslot").IsEffectivelyVisible);
        Assert.Equal(38.0, Classed<Border>(bar, "coverbox").Bounds.Width, 1);

        bar.Medium = false;
        bar.Narrow = false;
        await HeadlessUi.SettleAsync();

        Assert.True(Classed<StackPanel>(bar, "toolsslot").IsEffectivelyVisible);
        Assert.Equal(new Thickness(24, 11), Classed<Border>(bar, "playerbar").Padding);
        Assert.Equal(48.0, Classed<Border>(bar, "coverbox").Bounds.Width, 1);
    });

    /// <summary>产品壳把版式档位绑到播放条的输入上:窄窗里 Narrow=true,宽窗里都 false(此刻没会话,播放条隐着,档位输入照常接上)。</summary>
    [Fact]
    public Task TheProductShell_FeedsTheTiersToTheBar() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();
        var bar = BarOf(app.Window);
        Assert.False(bar.Medium);
        Assert.False(bar.Narrow);

        app.Window.Width = 640;
        app.Window.Height = 860;
        await HeadlessUi.SettleAsync();

        Assert.False(bar.Medium);
        Assert.True(bar.Narrow);
    });
}
