using Avalonia.Threading;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 宿主节拍器(500ms 一拍):回调里做进度回填(含续播时机 / 歌词推进 / 自动连播)与本地曲目进度落盘。
/// 播放中心有会话后才起拍,起来后常驻(换歌换的是会话,不是节拍器)。
/// </summary>
public sealed class PlaybackTicker : IDisposable
{
    private readonly DispatcherTimer _timer;

    public PlaybackTicker(Action tick)
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => tick();
    }

    /// <summary>起拍;重复调用无副作用。</summary>
    public void Start() => _timer.Start();

    public void Dispose() => _timer.Stop();
}
