using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using CView.Modules.Music.ViewModels.Shell;
using TKCode.Arc;

namespace CMusic.App;

/// <summary>
/// CMusic 主窗口:壳层宿主。标题栏(ArcWindow 自绘)= 品牌 + 设置入口 + 窗口键,
/// 见 MainWindow.axaml;这里只管窗口几何记忆与全局键盘。
/// </summary>
public partial class MainWindow : ArcWindow
{
    public MainWindow()
    {
        InitializeComponent();
        KeyDown += OnWindowKeyDown; // 全局键盘控制(M94):输入框聚焦时不抢键
        Opened += (_, _) => RestoreWindowBounds(); // 窗口几何记忆(M102)
        Closing += (_, _) => SaveWindowBounds();
        FloatingScrollbars.Attach(this); // 滚动条浮出(M162):树上每个 ScrollViewer 滚动/悬停浮出细滑块
    }

    /// <summary>恢复上次窗口几何:越出当前可视区域的坐标回落居中默认(QQ 音乐式记忆)。</summary>
    private void RestoreWindowBounds()
    {
        var settings = (DataContext as MusicAppViewModel)?.Settings.Load();
        if (settings is not { } saved
            || saved.WindowWidth < 400 || saved.WindowHeight < 300)
        {
            return; // 从未保存或尺寸过小:保持 XAML 默认
        }

        Width = saved.WindowWidth;
        Height = saved.WindowHeight;
        var target = new Avalonia.PixelPoint((int)saved.WindowX, (int)saved.WindowY);
        Position = IsPointOnAnyScreen(target) ? target : Position; // 屏外(拔显示器等)回落居中
    }

    private bool IsPointOnAnyScreen(Avalonia.PixelPoint point)
    {
        foreach (var screen in Screens.All)
        {
            if (screen.WorkingArea.Contains(point))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>关窗时保存几何;设置落盘失败不影响关闭。</summary>
    private void SaveWindowBounds()
    {
        if (DataContext is not MusicAppViewModel vm)
        {
            return;
        }

        try
        {
            vm.Settings.Save(vm.Settings.Load() with
            {
                WindowX = Position.X,
                WindowY = Position.Y,
                WindowWidth = Width,
                WindowHeight = Height,
            });
            vm.NowPlaying?.SaveQueueSnapshot(); // 队列快照(M110):重开恢复播放列表
        }
        catch (Exception)
        {
            // 几何/快照是锦上添花。
        }
    }

    /// <summary>全局键盘:空格=播放/暂停,Media 键四连(PlayPause/Next/Previous/Stop);设置页里 Esc=「← 返回」;打字焦点在输入框时让路。</summary>
    private void OnWindowKeyDown(object? sender, Avalonia.Input.KeyEventArgs e)
    {
        if (DataContext is not MusicAppViewModel vm)
        {
            return;
        }

        if (e.Key == Avalonia.Input.Key.Escape && vm.ShowSettings)
        {
            // 设置页里 Esc 就是「← 返回」(原型 keydown):回进设置前所在的模块,输入框聚焦时也一样。
            vm.SettingsPage.BackCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (vm.NowPlaying is not { } nowPlaying)
        {
            return;
        }

        // 输入框/可编辑控件不抢空格(文本输入优先;arc:Input 模板内含 TextBox,查祖先覆盖)。
        if (e.Source is Avalonia.Controls.TextBox
            || (e.Source as Avalonia.Visual)?.FindAncestorOfType<Avalonia.Controls.TextBox>() is not null)
        {
            return;
        }

        if (e.Handled)
        {
            return; // 深处已处理(如进度条聚焦时的键盘):全局快捷键不再重复跳
        }

        switch (e.Key)
        {
            case Avalonia.Input.Key.Space:
                nowPlaying.ToggleCommand.Execute(null);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.MediaPlayPause:
                nowPlaying.ToggleCommand.Execute(null);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.MediaNextTrack:
                _ = nowPlaying.NextAsync();
                e.Handled = true;
                break;
            case Avalonia.Input.Key.MediaPreviousTrack:
                _ = nowPlaying.PreviousAsync();
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Left when nowPlaying.Session is not null:
                nowPlaying.Session.NudgeSeek(-5); // 原型 ←/→:跳 5 秒
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Right when nowPlaying.Session is not null:
                nowPlaying.Session.NudgeSeek(+5);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Up when nowPlaying.IsExpanded:
                // 原型 ↑/↓:音量 ±5。只在播放页占住内容区时接管——列表页的方向键留给键盘导航。
                nowPlaying.VolumePercent = Math.Min(100, nowPlaying.VolumePercent + 5);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Down when nowPlaying.IsExpanded:
                nowPlaying.VolumePercent = Math.Max(0, nowPlaying.VolumePercent - 5);
                e.Handled = true;
                break;
        }
    }
}
