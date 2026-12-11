using System.Net.Http;
using System.Text.Json;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// GD音乐台提供者:music-api.gdstudio.xyz/api.php,
/// types=search(歌曲检索)/types=url(播放地址解析,br=码率档)。
/// 响应字段形态对齐官方实现:id/url_id/name/lyric_id/artist[]/source。
/// 上游支持的 source 随时间变化(2026-12 实测:netease/joox/bilibili;tencent/kuwo 等已下架,
/// 请求回 400 且 detail 指名 source)——搜索遇到下架源自动退回 netease 把结果带回来,
/// 歌曲行自带 source,缓存与起播解析仍按真实源走。
/// </summary>
public sealed class GdMusicProvider : IMusicSourceProvider
{
    public static readonly GdMusicProvider Instance = new();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>上游波动时的回退源(种子清单同款默认)。</summary>
    private const string FallbackSource = "netease";

    /// <summary>上游已下架所选曲库源(400 + detail 指名 source):继承音源异常,失败链可直接展示。</summary>
    private sealed class GdSourceUnsupportedException(string message) : MusicSourceException(message);

    public string Kind => MusicSourceKinds.GdMusic;

    public bool SupportsSearch => true;

    public async Task<IReadOnlyList<OnlineSong>> SearchAsync(
        MusicSourceConfig source, string keyword, CancellationToken cancellationToken = default)
    {
        var sourceId = SourceIdOf(source);
        try
        {
            return await SearchOnceAsync(source, keyword, sourceId, cancellationToken).ConfigureAwait(false);
        }
        catch (GdSourceUnsupportedException) when (sourceId != FallbackSource)
        {
            return await SearchOnceAsync(source, keyword, FallbackSource, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>单次检索(源 id 已定):URL 构造与结果解析。</summary>
    private static async Task<IReadOnlyList<OnlineSong>> SearchOnceAsync(
        MusicSourceConfig source, string keyword, string sourceId, CancellationToken cancellationToken)
    {
        var url = $"{source.Url.TrimEnd('/')}?types=search&source={Uri.EscapeDataString(sourceId)}" +
                  $"&count=20&pages=1&name={Uri.EscapeDataString(keyword)}";
        var body = await GetAsyncWithRetry(url, cancellationToken).ConfigureAwait(false);
        return ParseSongs(body, sourceId);
    }

    public async Task<string> ResolvePlayUrlAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default)
    {
        var sourceId = string.IsNullOrEmpty(song.SourceId) ? source.SourceId : song.SourceId;
        var url = $"{source.Url.TrimEnd('/')}?types=url&source={Uri.EscapeDataString(sourceId)}" +
                  $"&br={source.Br}&id={Uri.EscapeDataString(song.UrlId)}";
        var body = await GetAsyncWithRetry(url, cancellationToken).ConfigureAwait(false);
        return EnsurePlayableUrl(ParseUrl(body));
    }

    /// <summary>
    /// GET 带短退避重试:GD 公共实例在 Cloudflare 后面,后端坏节点会随机吐 503/429
    /// (实测同一请求时好时坏,单发命中率不低)——同一 URL 重试两次,
    /// 把「搜索→解析」整条链路抬到可用水位;其余状态码转成带原因的音源异常走失败链
    /// (不再漏框架英文消息),网络异常照旧上抛。
    /// </summary>
    private static async Task<string> GetAsyncWithRetry(string url, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await Http.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode is 503 or 429 && attempt < 3)
            {
                response.Dispose();
                await Task.Delay(attempt * 800, cancellationToken).ConfigureAwait(false);
                continue;
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return body;
                }

                if ((int)response.StatusCode == 400 && body.Contains("`source`", StringComparison.Ordinal))
                {
                    throw new GdSourceUnsupportedException(Tr.R(Lang.Provider.GdSourceUnsupported));
                }

                throw new MusicSourceException(Tr.F(Lang.Provider.FetchFailedFormat,
                    (int)response.StatusCode, response.ReasonPhrase ?? string.Empty));
            }
        }
    }

    /// <summary>空地址统一转 MusicSourceException:上游偶发 {"url":""}(null/空串/纯空白同视),
    /// 放出去会让 new Uri 抛 UriFormatException 逃出失败链,点击播放静默无反应。</summary>
    public static string EnsurePlayableUrl(string? url) =>
        string.IsNullOrWhiteSpace(url)
            ? throw new MusicSourceException(Tr.R(Lang.Provider.NoPlayableUrl))
            : url;

    public async Task<string?> FetchLyricAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default)
    {
        var lyricId = string.IsNullOrEmpty(song.LyricId) ? song.SongId : song.LyricId;
        var url = $"{source.Url.TrimEnd('/')}?types=lyric&source={Uri.EscapeDataString(SourceIdOf(source))}" +
                  $"&id={Uri.EscapeDataString(lyricId)}";
        var body = await GetAsyncWithRetry(url, cancellationToken).ConfigureAwait(false);
        return ParseLyric(body);
    }

    public async Task<string?> FetchCoverUrlAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(song.PicId))
        {
            return null;
        }

        var url = $"{source.Url.TrimEnd('/')}?types=pic&source={Uri.EscapeDataString(SourceIdOf(source))}" +
                  $"&size=300&id={Uri.EscapeDataString(song.PicId)}";
        var body = await GetAsyncWithRetry(url, cancellationToken).ConfigureAwait(false);
        return ParseUrl(body);
    }

    /// <summary>解析搜索结果 JSON 数组(纯逻辑可测):id/url_id/name/artist[]/source。</summary>
    public static IReadOnlyList<OnlineSong> ParseSongs(string body, string fallbackSource)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<OnlineSong>();
            foreach (var row in document.RootElement.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var songId = Str(row, "id");
                var urlId = Str(row, "url_id");
                var name = Str(row, "name");
                if (songId is null && urlId is null)
                {
                    continue;
                }

                var artist = row.TryGetProperty("artist", out var artistElement)
                    ? artistElement.ValueKind switch
                    {
                        JsonValueKind.Array => string.Join(" / ", artistElement.EnumerateArray()
                            .Select(a => a.ValueKind == JsonValueKind.String ? a.GetString() : null)
                            .Where(s => !string.IsNullOrEmpty(s))),
                        JsonValueKind.String => artistElement.GetString() ?? string.Empty,
                        _ => string.Empty,
                    }
                    : string.Empty;
                result.Add(new OnlineSong(
                    Str(row, "source") ?? fallbackSource,
                    songId ?? urlId ?? string.Empty,
                    urlId ?? songId ?? string.Empty,
                    name ?? string.Empty,
                    artist,
                    Str(row, "album") ?? string.Empty,
                    Str(row, "pic_id") ?? string.Empty,
                    Str(row, "lyric_id") ?? string.Empty));
            }

            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>解析播放地址响应({url: …});空/失败返回 null(封面接口同形态复用)。</summary>
    public static string? ParseUrl(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("url", out var urlElement)
                && urlElement.ValueKind == JsonValueKind.String
                ? urlElement.GetString()?.Trim()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>解析歌词响应({lyric: LRC 文本});空/失败返回 null。</summary>
    public static string? ParseLyric(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("lyric", out var lyricElement)
                && lyricElement.ValueKind == JsonValueKind.String
                && lyricElement.GetString() is { Length: > 0 } lyric
                ? lyric
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string SourceIdOf(MusicSourceConfig source) =>
        string.IsNullOrWhiteSpace(source.SourceId) ? "netease" : source.SourceId;

    private static string? Str(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() is { Length: > 0 } text ? text : null
            : null;
}
