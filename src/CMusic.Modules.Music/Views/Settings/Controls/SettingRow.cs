using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Settings.Controls;

/// <summary>
/// 设置行(原型 .settings-row):左边「标题 + 一行小字说明」,右边一颗键;下面可以挂一块展开后才出现的内容
/// (点「添加…」才出的表单)。右侧有两种给法——简单的单键用 <see cref="ButtonText" /> + <see cref="ButtonCommand" />,
/// 要摆别的东西(状态文字、几颗键)用 <see cref="Action" />。外观在 SettingsStyles 的主题里。
/// </summary>
public class SettingRow : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<SettingRow, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<string> HintProperty =
        AvaloniaProperty.Register<SettingRow, string>(nameof(Hint), string.Empty);

    public static readonly StyledProperty<string> ButtonTextProperty =
        AvaloniaProperty.Register<SettingRow, string>(nameof(ButtonText), string.Empty);

    public static readonly StyledProperty<ICommand?> ButtonCommandProperty =
        AvaloniaProperty.Register<SettingRow, ICommand?>(nameof(ButtonCommand));

    public static readonly StyledProperty<object?> ActionProperty =
        AvaloniaProperty.Register<SettingRow, object?>(nameof(Action));

    /// <summary>是否画行顶分隔线(原型 .settings-row{border-top};卡内首行 .settings-row:first-of-type 不画,置 false)。</summary>
    public static readonly StyledProperty<bool> ShowTopLineProperty =
        AvaloniaProperty.Register<SettingRow, bool>(nameof(ShowTopLine), true);

    /// <summary>行顶分隔线开关(卡内首行置 false)。</summary>
    public bool ShowTopLine
    {
        get => GetValue(ShowTopLineProperty);
        set => SetValue(ShowTopLineProperty, value);
    }

    /// <summary>行标题。</summary>
    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>标题下的一行小字说明(空则不占位)。</summary>
    public string Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>右侧那颗键的文字(单键行用;空则不出这颗键)。</summary>
    public string ButtonText
    {
        get => GetValue(ButtonTextProperty);
        set => SetValue(ButtonTextProperty, value);
    }

    /// <summary>右侧那颗键的命令。</summary>
    public ICommand? ButtonCommand
    {
        get => GetValue(ButtonCommandProperty);
        set => SetValue(ButtonCommandProperty, value);
    }

    /// <summary>右侧自定义内容(状态文字、多颗键;设了它就不出单键)。</summary>
    public object? Action
    {
        get => GetValue(ActionProperty);
        set => SetValue(ActionProperty, value);
    }
}
