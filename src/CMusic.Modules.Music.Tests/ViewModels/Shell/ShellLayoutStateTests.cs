using CMusic.Modules.Music.ViewModels.Shell;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell;

/// <summary>
/// 外壳版式档位:按原型的三档媒体查询分(≤700 窄、≤1050 中、其余宽),各档的尺寸照原型;
/// 手机 / 平板平台恒按窄档;同一档里拖窗口只广播跟着变的项。
/// </summary>
public sealed class ShellLayoutStateTests
{
    [Theory]
    [InlineData(0, ShellTier.Narrow)]
    [InlineData(700, ShellTier.Narrow)] // @media(max-width:700px) 含 700
    [InlineData(701, ShellTier.Medium)]
    [InlineData(1050, ShellTier.Medium)] // @media(max-width:1050px) 含 1050
    [InlineData(1051, ShellTier.Wide)]
    [InlineData(3000, ShellTier.Wide)]
    public void Tier_FollowsThePrototypeBreakpoints(double width, ShellTier expected)
    {
        Assert.Equal(expected, ShellLayoutState.TierOf(width));
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(700, 16)]
    [InlineData(701, 24)] // 中档:左右留白固定 24
    [InlineData(1050, 24)]
    [InlineData(1051, 35.734)] // 宽档回到 clamp(24px, 3.4vw, 48px)
    [InlineData(1360, 46.24)]
    [InlineData(1412, 48)]
    [InlineData(1920, 48)]
    public void MainPadding_IsThePrototypeCascadeResult(double width, double expected)
    {
        Assert.Equal(expected, ShellLayoutState.MainPaddingOf(width), 3);
    }

    [Fact]
    public void PlayerCompact_FollowsItsOwn950Breakpoint_AndAlwaysAppliesOnMobile()
    {
        Assert.False(new ShellLayoutState().PlayerCompact); // 窗口没量过:按宽档

        var layout = new ShellLayoutState();
        layout.Update(1000, 800, mobilePlatform: false);
        Assert.False(layout.PlayerCompact); // 1000 > 950:两栏
        layout.Update(900, 800, mobilePlatform: false);
        Assert.True(layout.PlayerCompact); // ≤950:单列
        layout.Update(640, 800, mobilePlatform: false);
        Assert.True(layout.PlayerCompact); // 窄档恒紧凑
        layout.Update(1360, 860, mobilePlatform: true);
        Assert.True(layout.PlayerCompact); // 手机平台恒紧凑
    }

    [Fact]
    public void BeforeTheWindowIsMeasured_ItIsLaidOutAsWide()
    {
        var layout = new ShellLayoutState();

        Assert.Equal(ShellTier.Wide, layout.Tier);
        Assert.True(layout.ShowSidebar);
        Assert.Equal(208, layout.SidebarColumn);
        Assert.Equal(420, layout.SearchWidth);
        Assert.Equal((390.0, 510.0, 92.0), (layout.DockWidth, layout.DockHeight, layout.DockBottom));
    }

    [Fact]
    public void WideTier_Sidebar208_FluidPadding_SearchCappedAt420_Dock390x510()
    {
        var layout = new ShellLayoutState();

        layout.Update(1360, 860, mobilePlatform: false);

        Assert.Equal(ShellTier.Wide, layout.Tier);
        Assert.True(layout.IsWide);
        Assert.Equal(208, layout.SidebarWidth);
        Assert.Equal(46.24, layout.MainPadding, 3); // 3.4vw
        Assert.Equal(420, layout.SearchWidth); // 主区 1059.5,48% 远超上限
        Assert.Equal((390.0, 510.0, 92.0), (layout.DockWidth, layout.DockHeight, layout.DockBottom));
    }

    [Fact]
    public void MediumTier_Sidebar190_Padding24_SearchFollows48Percent_DockUnchanged()
    {
        var layout = new ShellLayoutState();

        layout.Update(900, 700, mobilePlatform: false);

        Assert.Equal(ShellTier.Medium, layout.Tier);
        Assert.True(layout.IsMedium);
        Assert.Equal(190, layout.SidebarColumn);
        Assert.Equal(24, layout.MainPadding);
        Assert.Equal(662, layout.MainWidth, 3); // 900 − 190 − 24 × 2
        Assert.Equal(317.76, layout.SearchWidth, 3); // min(420, 662 × 48%)
        Assert.Equal((390.0, 510.0, 92.0), (layout.DockWidth, layout.DockHeight, layout.DockBottom));
    }

    [Fact]
    public void NarrowTier_DropsTheSidebarColumn_TightensPadding_LiftsTheDock()
    {
        var layout = new ShellLayoutState();

        layout.Update(640, 860, mobilePlatform: false);

        Assert.Equal(ShellTier.Narrow, layout.Tier);
        Assert.True(layout.IsNarrow);
        Assert.False(layout.ShowSidebar);
        Assert.Equal(0, layout.SidebarColumn);
        Assert.Equal(208, layout.SidebarWidth); // 侧栏自身的宽不变,只是不摆
        Assert.Equal(16, layout.MainPadding);
        Assert.Equal(608, layout.MainWidth, 3);
        Assert.Equal((390.0, 440.0, 142.0), (layout.DockWidth, layout.DockHeight, layout.DockBottom)); // 高 min(440, 60vh),底 50 + 92
    }

    [Fact]
    public void NarrowTier_ShrinksTheDockOnShortOrThinWindows()
    {
        var layout = new ShellLayoutState();

        layout.Update(360, 600, mobilePlatform: false);

        Assert.Equal(330, layout.DockWidth); // 窗口宽 − 30
        Assert.Equal(360, layout.DockHeight); // 60vh
    }

    [Fact]
    public void MobilePlatforms_AreNarrowHoweverWideTheWindowIs()
    {
        var layout = new ShellLayoutState();

        layout.Update(1280, 800, mobilePlatform: true);

        Assert.Equal(ShellTier.Narrow, layout.Tier);
        Assert.False(layout.ShowSidebar);
    }

    [Fact]
    public void ResizingWithinATier_AnnouncesOnlyWhatMoved()
    {
        var layout = new ShellLayoutState();
        layout.Update(1360, 860, mobilePlatform: false);
        var announced = new List<string?>();
        layout.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        layout.Update(1300, 860, mobilePlatform: false); // 还在宽档:只有留白随 3.4vw 变(搜索框仍封顶 420,浮窗没动)

        Assert.Equal(new[] { nameof(ShellLayoutState.MainPadding) }, announced);

        layout.Update(640, 700, mobilePlatform: false); // 落到窄档
        announced.Clear();
        layout.Update(620, 600, mobilePlatform: false); // 同在窄档里改宽高:浮窗高与搜索框宽跟着变

        Assert.Equal(new[] { nameof(ShellLayoutState.SearchWidth), nameof(ShellLayoutState.DockHeight) }, announced);
    }

    [Fact]
    public void CrossingABreakpoint_AnnouncesTheTierAndEverythingThatDependsOnIt()
    {
        var layout = new ShellLayoutState();
        layout.Update(1360, 860, mobilePlatform: false);
        var announced = new List<string?>();
        layout.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        layout.Update(640, 860, mobilePlatform: false);

        foreach (var name in new[]
                 {
                     nameof(ShellLayoutState.Tier), nameof(ShellLayoutState.IsNarrow), nameof(ShellLayoutState.ShowSidebar),
                     nameof(ShellLayoutState.SidebarColumn), nameof(ShellLayoutState.MainPadding), nameof(ShellLayoutState.DockHeight),
                     nameof(ShellLayoutState.DockBottom),
                 })
        {
            Assert.Contains(name, announced);
        }

        Assert.DoesNotContain(nameof(ShellLayoutState.DockWidth), announced); // 390 没变就不广播
    }
}
