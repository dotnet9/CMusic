
namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// 进程内缓存键形(Infrastructure.MemoryStore 的值类型由各调用处约定):
/// 在线搜索结果 / 封面直链 / 封面字节 / 歌词文本。键形集中一处,防各处手拼漂移。
/// </summary>
internal static class MusicCacheKeys
{
    /// <summary>在线搜索结果键:曲库源覆盖(GD 聚合十家)进键,同词不同家不串缓存。</summary>
    public static string Search(string kind, string url, string keyword, string? sourceId = null) =>
        $"music:search:{kind}|{url}|{(string.IsNullOrWhiteSpace(sourceId) ? string.Empty : sourceId + "|")}{keyword.Trim().ToLowerInvariant()}";

    public static string CoverUrl(string sourceId, string songId, string picId) =>
        $"music:cover-url:{sourceId}|{songId}|{picId}";

    public static string CoverBytes(string url) => $"music:cover:{url}";

    public static string Lyric(string sourceId, string songId, string lyricId) =>
        $"music:lyric:{sourceId}|{songId}|{lyricId}";
}
