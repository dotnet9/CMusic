using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>曲目列表的行级开关(挂在列表容器上,行控件沿可视树继承):目前只有「是否显示上次播放时间」。</summary>
public static class MusicRowOptions
{
    public static readonly AttachedProperty<bool> ShowLastPlayedProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("ShowLastPlayed", typeof(MusicRowOptions), inherits: true);

    public static bool GetShowLastPlayed(Control control) => control.GetValue(ShowLastPlayedProperty);

    public static void SetShowLastPlayed(Control control, bool value) => control.SetValue(ShowLastPlayedProperty, value);
}
