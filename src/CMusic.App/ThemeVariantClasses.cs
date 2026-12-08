using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace CMusic.App;

/// <summary>
/// 主题类镜像:把窗口当前的深浅外观挂成 themelight / themedark 两个类。
/// 「主题分档」的 BoxShadow(原型 refinement 的卡片投影 / 主视觉投影)没法从 ThemeDictionaries
/// 取值——投影不是画刷;样式选择器需要一个随主题翻转的锚点,画刷走不了这条路,类可以。
/// MainWindow 挂一次即全局生效;主题切换(设置页单选 / Arc 管理器)即时翻转。
/// </summary>
public static class ThemeVariantClasses
{
    private const string LightClass = "themelight";

    private const string DarkClass = "themedark";

    /// <summary>挂到宿主并跟随主题变化;宿主生命周期即监听生命周期,不必摘。</summary>
    public static void Attach(TopLevel host)
    {
        Apply(host);
        host.ActualThemeVariantChanged += (_, _) => Apply(host);
    }

    private static void Apply(TopLevel host)
    {
        var light = host.ActualThemeVariant == ThemeVariant.Light;
        SetClass(host, LightClass, light);
        SetClass(host, DarkClass, !light);
    }

    private static void SetClass(TopLevel host, string className, bool on)
    {
        if (on && !host.Classes.Contains(className))
        {
            host.Classes.Add(className);
        }
        else if (!on)
        {
            host.Classes.Remove(className);
        }
    }
}
