using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CMusic.Modules.Music.ViewModels.Player;

namespace CMusic.Modules.Music.Views.Player;

/// <summary>
/// 常驻播放条:进度条拖动期间暂停进度回写、松手提交;滚轮调音量;点曲目区展开播放页。
/// 三档版式照原型媒体查询,宿主经 <see cref="Medium" /> / <see cref="Narrow" /> 喂(ShellLayoutState),控件不认识外壳 VM。
/// </summary>
public partial class MiniPlayerBar : UserControl
{
    /// <summary>中档(原型 @media(max-width:1050px)):工具区收起。</summary>
    public static readonly StyledProperty<bool> MediumProperty =
        AvaloniaProperty.Register<MiniPlayerBar, bool>(nameof(Medium));

    /// <summary>窄档(原型 @media(max-width:700px)):两行版式、封面 38、控制排间距 16。</summary>
    public static readonly StyledProperty<bool> NarrowProperty =
        AvaloniaProperty.Register<MiniPlayerBar, bool>(nameof(Narrow));

    public MiniPlayerBar()
    {
        InitializeComponent();
    }

    /// <summary>中档版式开关(窄档隐含它:工具区在两档都收起)。</summary>
    public bool Medium
    {
        get => GetValue(MediumProperty);
        set => SetValue(MediumProperty, value);
    }

    /// <summary>窄档版式开关。</summary>
    public bool Narrow
    {
        get => GetValue(NarrowProperty);
        set => SetValue(NarrowProperty, value);
    }

    private NowPlayingViewModel? Vm => DataContext as NowPlayingViewModel;

    /// <summary>播放条滚轮调音量:一格 ±5,0-100 钳制;输入框等不拦(整条无文本控件)。</summary>
    private void OnBarWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Vm is not { } vm)
        {
            return;
        }

        var step = e.Delta.Y > 0 ? 5 : -5;
        vm.VolumePercent = Math.Clamp(vm.VolumePercent + step, 0, 100);
        e.Handled = true;
    }

    /// <summary>曲目区点击:展开播放页(整行热区;收藏键在独立热区,不会误触)。</summary>
    private void OnBarReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (Vm is { Session: not null } vm)
        {
            vm.IsExpanded = true;
        }
    }

    // 进度条按下即写值:拖动期间让会话进入「拖动中」,不把写入当作用户跳播,也不被播放进度拽回去。

    private void OnSeekStarted(object? sender, RoutedEventArgs e) => Vm?.Session?.BeginSeekCommand.Execute(null);

    private void OnSeekCompleted(object? sender, RoutedEventArgs e) => Vm?.Session?.EndSeekCommand.Execute(null);

    /// <summary>进度条聚焦时的键盘(原型 role=slider):←→ ±5s、PageUp/Down ±15s、Home/End=0/总时长;标已处理防全局键再跳。</summary>
    private void OnSeekKeyDown(object? sender, KeyEventArgs e)
    {
        if (Vm?.Session is { } session && session.HandleSeekKey(e.Key))
        {
            e.Handled = true;
        }
    }
}
