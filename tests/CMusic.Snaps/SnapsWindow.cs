using Avalonia.Controls;
using CMusic.Shell.ViewModels;

namespace CMusic.Snaps;

/// <summary>Snaps 测试窗口:直接用卡带真主窗口(ArcWindow 自绘标题栏 + ProductShellView,含底部播放条/播放页覆盖层),与用户视角一致。</summary>
public static class SnapsWindow
{
    public static Window Create(ShellViewModel vm)
    {
        // 品牌画刷挂卡带自家那份(应用级是拾光的);Arc 主题(珊瑚色 + 原型令牌)由出图处的 ProductThemeScope 套。
        var main = new global::CMusic.App.MainWindow { DataContext = vm, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        main.Resources.MergedDictionaries.Add(new SnapsMusicPalette());
        return main;
    }
}
