using Avalonia.Threading;

namespace CMusic.Modules.Music.ViewModels.Toast;

/// <summary>toast 的界面时钟:1.7 秒后在界面线程上收起(原型 toast() 的 setTimeout 1700)。</summary>
internal static class MusicToastClock
{
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(1700);

    /// <summary>登记「到点收起」,返回「取消登记」。</summary>
    public static Action HideLater(Action hide)
    {
        DispatcherTimer? timer = null;
        timer = new DispatcherTimer(Duration, DispatcherPriority.Background, (_, _) =>
        {
            timer!.Stop(); // 只响一次(不停会每 1.7 秒响一回)
            hide();
        });
        timer.Start();
        return timer.Stop;
    }
}
