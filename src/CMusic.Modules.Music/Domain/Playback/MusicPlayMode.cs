namespace CMusic.Modules.Music.Domain.Playback;

/// <summary>播放模式:列表循环 / 单曲循环 / 随机(稳定键,进设置持久化)。</summary>
public enum MusicPlayMode
{
    Loop,
    OneLoop,
    Shuffle,
}
