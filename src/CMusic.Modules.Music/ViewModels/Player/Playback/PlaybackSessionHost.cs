using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 会话宿主:管「当前这一路会话」的生老病死——换会话时停旧的(进度收尾落盘、释放按次创建的内核),
/// 恢复保存的音效预置,起节拍器驱动回填;音效预置被用户切过就回报给持有者去持久化。
/// </summary>
public sealed class PlaybackSessionHost
{
    private readonly PlaybackTicker _ticker;
    private readonly Action<int> _equalizerChanged;
    private PlayerViewModel? _current;

    /// <param name="tick">每拍回调(进度回填、续播、歌词推进、连播、落盘)。</param>
    /// <param name="equalizerChanged">用户切了音效预置(传新档位)。</param>
    public PlaybackSessionHost(Action tick, Action<int> equalizerChanged)
    {
        _ticker = new PlaybackTicker(tick);
        _equalizerChanged = equalizerChanged;
    }

    /// <summary>当前会话(没在播为 null)。</summary>
    public PlayerViewModel? Current => _current;

    /// <summary>换到新会话:停旧 → 挂音效预置 → 起节拍器。</summary>
    public void SwitchTo(PlayerViewModel player, int equalizerPreset)
    {
        Stop();
        _current = player;
        player.EqualizerChanged += (_, preset) => _equalizerChanged(preset);
        if (player.ShowEq && equalizerPreset >= 0)
        {
            player.ApplyEqualizer(equalizerPreset); // 恢复上次档(libvlc 会话才有 EQ)
        }

        _ticker.Start();
    }

    /// <summary>停当前会话:进度收尾落盘(本地曲目)、停播、释放;停旧失败不挡切歌。</summary>
    public void Stop()
    {
        if (_current is not { } old)
        {
            return;
        }

        _current = null;
        try
        {
            // 进度收尾落盘(本地曲目;最后 10 秒内 Save 自动清零)。
            old.Persist?.Invoke(old.Session.TimeMs, old.Session.LengthMs);
            old.Stop();
            if (old.Session is not VideoPlayerSession)
            {
                // libvlc 共享单例不能销毁;Arc 等按次创建的会话用完即释(对齐 PlayerWindow 语义)。
                old.Session.Dispose();
            }
        }
        catch (Exception)
        {
            // 停旧会话失败不挡切歌(会话可能已自行结束)。
        }
    }
}
