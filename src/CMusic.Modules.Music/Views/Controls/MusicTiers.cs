using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 版式档位级联(挂在音乐页面区上,整棵可视树继承):窄档 / 中档 / 播放页紧凑档的页面级反应
/// (曲目行收列、统计两列、播放页单列)都从它读——相当于原型媒体查询在 Avalonia 里的落点,页面控件不用各自认识外壳。
/// </summary>
public static class MusicTiers
{
    public static readonly AttachedProperty<bool> IsNarrowProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsNarrow", typeof(MusicTiers), inherits: true);

    public static readonly AttachedProperty<bool> IsMediumProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsMedium", typeof(MusicTiers), inherits: true);

    /// <summary>播放页紧凑档(原型 @media(max-width:950px) 的单列版式;断点与 1050/700 档位不同,单独一路)。</summary>
    public static readonly AttachedProperty<bool> IsPlayerCompactProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsPlayerCompact", typeof(MusicTiers), inherits: true);

    public static bool GetIsNarrow(Control control) => control.GetValue(IsNarrowProperty);

    public static void SetIsNarrow(Control control, bool value) => control.SetValue(IsNarrowProperty, value);

    public static bool GetIsMedium(Control control) => control.GetValue(IsMediumProperty);

    public static void SetIsMedium(Control control, bool value) => control.SetValue(IsMediumProperty, value);

    public static bool GetIsPlayerCompact(Control control) => control.GetValue(IsPlayerCompactProperty);

    public static void SetIsPlayerCompact(Control control, bool value) => control.SetValue(IsPlayerCompactProperty, value);
}
