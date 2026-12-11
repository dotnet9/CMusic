using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 外壳版式的派生状态:现在落在哪一档、这一档下侧栏列多宽 / 主区留白多少 / 顶栏搜索框多宽 / AI 浮窗多大贴多高。
/// 只算数,不认识任何控件;窗口尺寸由产品壳视图喂进来(<see cref="Update" />)。
/// 手机 / 平板没有侧栏可用,不看宽度恒按窄档。
/// </summary>
public sealed partial class ShellLayoutState : ObservableObject
{
    /// <summary>原型 @media(max-width:1050px):这个宽度及以下落中档。</summary>
    public const double MediumMaxWidth = 1050;

    /// <summary>原型 @media(max-width:700px):这个宽度及以下落窄档。</summary>
    public const double NarrowMaxWidth = 700;

    /// <summary>底部 Tab 条高(原型 .mobile-tabs{height:50px});窄档下播放条让出这么多。</summary>
    public const double TabBarHeight = 50;

    /// <summary>播放页紧凑断点(原型 @media(max-width:950px):播放页收成单列;与 1050/700 档位不同,单独一路)。</summary>
    public const double PlayerCompactMaxWidth = 950;

    /// <summary>侧栏宽(原型 .app 第一列:宽档 208、中档 190;窄档整列收成 0)。</summary>
    public const double WideSidebarWidth = 208;

    public const double MediumSidebarWidth = 190;

    /// <summary>宽档主区左右留白 clamp(24px, 3.4vw, 48px);中档 24、窄档 16。</summary>
    private const double WidePaddingMin = 24;

    private const double WidePaddingMax = 48;

    private const double WidePaddingRatio = 0.034;

    /// <summary>顶栏搜索框宽 min(420px, 主区的 48%)(原型 .topbar .search);窄档不看它,撑满。</summary>
    private const double SearchMaxWidth = 420;

    private const double SearchWidthRatio = 0.48;

    /// <summary>AI 浮窗(原型 .ai-panel):宽 min(390, 窗口宽 - 30);宽档高 510,窄档高 min(440, 窗口高 × 0.6)。</summary>
    private const double DockMaxWidth = 390;

    private const double DockWideHeight = 510;

    private const double DockNarrowMaxHeight = 440;

    private const double DockBottomAbovePlayer = 92;

    private double _width = double.PositiveInfinity;
    private double _height = double.PositiveInfinity;

    /// <summary>窗口还没量过:先按宽档摆着,量到第一次尺寸再落档。</summary>
    public ShellLayoutState()
    {
    }

    [ObservableProperty]
    public partial ShellTier Tier { get; private set; } = ShellTier.Wide;

    public bool IsWide => Tier == ShellTier.Wide;

    public bool IsMedium => Tier == ShellTier.Medium;

    public bool IsNarrow => Tier == ShellTier.Narrow;

    /// <summary>播放页紧凑(原型 @media(max-width:950px)):窄档恒紧凑,宽档在 ≤950 时紧凑。窗口没量过按宽档(不紧凑)。</summary>
    public bool PlayerCompact => IsNarrow || (!double.IsPositiveInfinity(_width) && _width <= PlayerCompactMaxWidth);

    /// <summary>侧栏在不在(窄档收起,它的那一列随之归零)。</summary>
    public bool ShowSidebar => !IsNarrow;

    /// <summary>侧栏列占的宽(侧栏收起时为 0)。</summary>
    public double SidebarColumn => ShowSidebar ? SidebarWidth : 0;

    /// <summary>侧栏自身的宽(收起与否都是这个数)。</summary>
    public double SidebarWidth => IsMedium ? MediumSidebarWidth : WideSidebarWidth;

    /// <summary>主区左右留白。</summary>
    public double MainPadding => Tier switch
    {
        ShellTier.Narrow => 16,
        ShellTier.Medium => 24,
        _ => WideMainPadding(_width),
    };

    /// <summary>主区去掉左右留白后的内容宽(顶栏、页面都在这个宽里摆)。窗口没量过时是无穷大。</summary>
    public double MainWidth => double.IsPositiveInfinity(_width)
        ? double.PositiveInfinity
        : Math.Max(0, _width - SidebarColumn - (2 * MainPadding));

    /// <summary>顶栏搜索框宽;窗口没量过时取上限。</summary>
    public double SearchWidth => double.IsPositiveInfinity(_width) ? SearchMaxWidth : Math.Min(SearchMaxWidth, MainWidth * SearchWidthRatio);

    /// <summary>AI 浮窗宽:窗口比 420 还窄时跟着收(两侧各留 15)。</summary>
    public double DockWidth => Math.Min(DockMaxWidth, Math.Max(0, _width - 30));

    /// <summary>AI 浮窗高。</summary>
    public double DockHeight => IsNarrow ? Math.Min(DockNarrowMaxHeight, _height * 0.6) : DockWideHeight;

    /// <summary>AI 浮窗距窗口底:播放条之上 92;窄档播放条自己让出了底部 50,浮窗跟着抬。</summary>
    public double DockBottom => (IsNarrow ? TabBarHeight : 0) + DockBottomAbovePlayer;

    /// <summary>只按宽度定档(不看平台)。</summary>
    public static ShellTier TierOf(double width) =>
        width <= NarrowMaxWidth ? ShellTier.Narrow : width <= MediumMaxWidth ? ShellTier.Medium : ShellTier.Wide;

    /// <summary>只按宽度算主区左右留白(原型 main 的 padding 左右:三档媒体查询的最终结果)。</summary>
    public static double MainPaddingOf(double width) => TierOf(width) switch
    {
        ShellTier.Narrow => 16,
        ShellTier.Medium => 24,
        _ => WideMainPadding(width),
    };

    private static double WideMainPadding(double width) =>
        Math.Clamp(width * WidePaddingRatio, WidePaddingMin, WidePaddingMax);

    /// <summary>喂窗口的客户区尺寸:档位变了先广播档位与侧栏的几项,再逐项广播量出来变了的数。</summary>
    public void Update(double width, double height, bool mobilePlatform)
    {
        var before = Numbers();
        var tierBefore = Tier;
        var compactBefore = PlayerCompact;
        _width = width;
        _height = height;
        Tier = mobilePlatform ? ShellTier.Narrow : TierOf(width);
        var after = Numbers();

        if (tierBefore != Tier)
        {
            foreach (var name in TierFlags)
            {
                OnPropertyChanged(name);
            }
        }

        if (compactBefore != PlayerCompact)
        {
            OnPropertyChanged(nameof(PlayerCompact));
        }

        for (var i = 0; i < after.Length; i++)
        {
            if (after[i].Value != before[i].Value)
            {
                OnPropertyChanged(after[i].Name);
            }
        }
    }

    private static readonly string[] TierFlags =
    [
        nameof(IsWide), nameof(IsMedium), nameof(IsNarrow), nameof(ShowSidebar), nameof(SidebarWidth),
    ];

    /// <summary>随窗口尺寸变的几个数(顺序即广播顺序)。</summary>
    private (string Name, double Value)[] Numbers() =>
    [
        (nameof(SidebarColumn), SidebarColumn),
        (nameof(MainPadding), MainPadding),
        (nameof(SearchWidth), SearchWidth),
        (nameof(DockWidth), DockWidth),
        (nameof(DockHeight), DockHeight),
        (nameof(DockBottom), DockBottom),
    ];
}
