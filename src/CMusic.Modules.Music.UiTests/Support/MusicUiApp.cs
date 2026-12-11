using Avalonia.Controls;
using Avalonia;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>测试宿主 Application:没有 App.axaml,只挂画刷字典。</summary>
public sealed class MusicUiApp : Avalonia.Application
{
    public override void Initialize()
    {
        Resources.MergedDictionaries.Add(new UiPalette());
        // 主题分档投影(M163)与真实运行同挂一份:ThemedShadows.axaml 在 App.axaml 与这里共享。
        // 代码侧经运行时加载器取 Styles(此版本 StyleInclude 代码构造不生效,仅 XAML 可用)。
        Styles.Add((Avalonia.Styling.Styles)Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(
            new Uri("avares://CMusic/Themes/ThemedShadows.axaml")));
    }
}
