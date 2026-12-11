namespace CMusic.Modules.Music.Domain.Playback;

/// <summary>播放中心设置的存取端口:读出来的一定是能直接用的值(越界的音量 / 字号已在适配器里归一)。</summary>
public interface IPlaybackSettingsStore
{
    PlaybackSettings Load();

    void Save(PlaybackSettings settings);
}
