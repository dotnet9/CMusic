using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views;

/// <summary>
/// 内容顶栏(原型 .topbar):只剩面包屑(原型定稿:搜索唯一入口在标题栏,顶栏不再有搜索框;
/// 面包屑按页显隐——内容页与设置页不显示,详情页与播放中心保留)。宿主显式给
/// <see cref="Crumb" /> / <see cref="ShowCrumb" /> / <see cref="Compact" />,控件自身不认识任何外壳 VM。
/// </summary>
public partial class MusicTopBar : UserControl
{
    /// <summary>面包屑文字(当前视图名:音乐馆 / 播放中心 / 设置 …)。</summary>
    public static readonly StyledProperty<string?> CrumbProperty =
        AvaloniaProperty.Register<MusicTopBar, string?>(nameof(Crumb));

    /// <summary>面包屑显隐(原型定稿:内容页与设置页不显示;详情页 / 播放中心保留)。</summary>
    public static readonly StyledProperty<bool> ShowCrumbProperty =
        AvaloniaProperty.Register<MusicTopBar, bool>(nameof(ShowCrumb), true);

    /// <summary>窄档(原型 @media(max-width:700px)):上下留白 18 / 20、面包屑收起。</summary>
    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<MusicTopBar, bool>(nameof(Compact));

    public MusicTopBar()
    {
        InitializeComponent();
    }

    public string? Crumb
    {
        get => GetValue(CrumbProperty);
        set => SetValue(CrumbProperty, value);
    }

    public bool ShowCrumb
    {
        get => GetValue(ShowCrumbProperty);
        set => SetValue(ShowCrumbProperty, value);
    }

    /// <summary>窄档版式开关。</summary>
    public bool Compact
    {
        get => GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }
}
