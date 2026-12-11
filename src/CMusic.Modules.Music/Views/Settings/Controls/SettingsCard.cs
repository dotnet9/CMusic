using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Settings.Controls;

/// <summary>
/// 设置卡(原型 .settings-card):面板底 + 细线描边 + 14 圆角,顶上一行小字标题,下面装若干 <see cref="SettingRow" />。
/// 外观在 SettingsStyles 的主题里;这里只声明「标题」这一个属性。
/// </summary>
public class SettingsCard : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<SettingsCard, string>(nameof(Title), string.Empty);

    /// <summary>卡片标题(原型 h3:10px、字距 1、弱色、粗体)。</summary>
    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
}
