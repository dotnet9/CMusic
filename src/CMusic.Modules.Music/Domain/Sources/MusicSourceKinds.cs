namespace CMusic.Modules.Music.Domain.Sources;

/// <summary>音乐源类型(kind,与配置文件/库列一致)。</summary>
public static class MusicSourceKinds
{
    public const string M3u = "m3u";
    public const string RadioBrowser = "radio-browser";
    public const string GdMusic = "gdmusic";
    public const string MusicApi = "musicapi";

    /// <summary>全部类型,按给人挑的顺序(添加音源的类型芯片按它排)。</summary>
    public static readonly string[] All = [M3u, RadioBrowser, GdMusic, MusicApi];

    /// <summary>支持在线搜歌的源(歌曲级检索+播放地址解析)。</summary>
    public static readonly string[] SearchKinds = [GdMusic, MusicApi];

    public static bool IsSearchKind(string? kind) =>
        kind is not null && SearchKinds.Contains(kind.ToLowerInvariant());
}
