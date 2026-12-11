using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.Domain.Playback;

namespace CMusic.Modules.Music.Infrastructure.Playback;

/// <summary>
/// 播放中心设置落在通用设置文件上(读时归一越界值;写在已落盘记录上改字段,不清掉别的设置)。
/// </summary>
public sealed class PlaybackSettingsStore(SettingsStore store) : IPlaybackSettingsStore
{
    private const double DefaultDeskLyricsFontSize = 17;

    public PlaybackSettings Load()
    {
        var saved = store.Load();
        return new PlaybackSettings(
            PlayModeKey.Parse(saved.MusicPlayMode),
            Math.Clamp(saved.Volume, 0.0, 1.0),
            saved.DeskLyricsEnabled,
            saved.DeskLyricsFontSize is > 8 and < 72 ? saved.DeskLyricsFontSize : DefaultDeskLyricsFontSize,
            saved.DeskLyricsLocked,
            saved.EqualizerPreset);
    }

    public void Save(PlaybackSettings settings) => store.Save(store.Load() with
    {
        MusicPlayMode = PlayModeKey.Of(settings.Mode),
        Volume = settings.Volume,
        DeskLyricsEnabled = settings.DeskLyricsEnabled,
        DeskLyricsFontSize = settings.DeskLyricsFontSize,
        DeskLyricsLocked = settings.DeskLyricsLocked,
        EqualizerPreset = settings.EqualizerPreset,
    });
}
