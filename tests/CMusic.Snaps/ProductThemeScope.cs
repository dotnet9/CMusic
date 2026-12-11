using Avalonia.Media;
using CMusic.App.Themes;
using TKCode.Arc;

namespace CMusic.Snaps;

/// <summary>
/// 卡带窗口的出图主题。Arc 主题是应用级全局(三个产品的窗口共用一个主题管理器),所以进这块作用域时
/// 套上卡带自己的主题——珊瑚种子 + 原型令牌预设(替换拾光预设)+ 指定外观(缺省原型默认的深色),
/// 出作用域时整体还原,前后的拾光窗口快照不受影响。
/// </summary>
internal sealed class ProductThemeScope : IDisposable
{
    private readonly ArcThemeState _before = ArcThemeManager.Current!.State;

    public ProductThemeScope(ArcAppearance appearance = ArcAppearance.Dark)
    {
        ArcThemeManager.Current!.Apply(t => t.Appearance(appearance)
            .Accent(Color.Parse(CMusicThemePreset.AccentHex))
            .ClearPresets()
            .Preset(CMusicThemePreset.Create()));
    }

    public void Dispose() => ArcThemeManager.Current!.Apply(_before);
}
