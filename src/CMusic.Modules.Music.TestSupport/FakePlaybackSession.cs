using CMusic.Playback;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>
/// 假播放会话:记录起播/停止,时长与位置可控(连播/续播/队列测试用,不出声、不碰播放器内核)。
/// </summary>
public sealed class FakePlaybackSession(long lengthMs = 0, bool isPlaying = true) : IPlaybackSession
{
    public string EngineName => "fake";

    public bool IsPlaying { get; private set; } = isPlaying;

    public long TimeMs { get; set; }

    public long LengthMs { get; } = lengthMs;

    public (int Width, int Height) NaturalSize => (0, 0);

    public int PlayCount { get; private set; }

    public bool Stopped { get; private set; }

    public double Volume { get; set; }

    public bool IsMuted { get; set; }

    public void Play(Uri source)
    {
        PlayCount++;
        IsPlaying = true;
    }

    public void Resume() => IsPlaying = true;

    public void Pause() => IsPlaying = false;

    public void SetRate(double rate)
    {
    }

    public void SetAspect(string? ratio)
    {
    }

    public void Stop()
    {
        Stopped = true;
        IsPlaying = false;
    }

    public IReadOnlyList<string> AudioTrackNames => [];

    public string? SelectAudioTrack(int index) => null;

    public IReadOnlyList<string> SubtitleTrackNames => [];

    public string? SelectSubtitleTrack(int index) => null;

    public event EventHandler? Ended;

    public event EventHandler<string>? Failed;

    public event EventHandler<string?>? SubtitleCueChanged;

    public void Dispose()
    {
    }
}
