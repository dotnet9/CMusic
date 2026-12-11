namespace CMusic.Modules.Music.Domain.Playback;

/// <summary>播放中心记住的那几项:播放模式 / 音量 / 桌面歌词(开关、字号、锁定)/ 音效预置。</summary>
public sealed record PlaybackSettings(
    MusicPlayMode Mode,
    double Volume,
    bool DeskLyricsEnabled,
    double DeskLyricsFontSize,
    bool DeskLyricsLocked,
    int EqualizerPreset);
