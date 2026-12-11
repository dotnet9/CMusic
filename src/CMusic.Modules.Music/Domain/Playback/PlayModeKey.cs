namespace CMusic.Modules.Music.Domain.Playback;

/// <summary>播放模式 ↔ 设置文件里的稳定键(未知键回落列表循环,老配置不丢)。</summary>
public static class PlayModeKey
{
    public const string Loop = "loop";
    public const string OneLoop = "one-loop";
    public const string Shuffle = "shuffle";

    public static string Of(MusicPlayMode mode) => mode switch
    {
        MusicPlayMode.OneLoop => OneLoop,
        MusicPlayMode.Shuffle => Shuffle,
        _ => Loop,
    };

    public static MusicPlayMode Parse(string? key) => key switch
    {
        OneLoop => MusicPlayMode.OneLoop,
        Shuffle => MusicPlayMode.Shuffle,
        _ => MusicPlayMode.Loop,
    };
}
