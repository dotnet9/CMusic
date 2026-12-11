using System.Net.Http;
using System.Text.Json;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// Music-Api 兼容提供者(自建实例:Docker/Node 部署的聚合代理):
/// /v1/search?q=&source=&size=&origin= 与 /v1/song/url?source=&id=&quality=&origin=。
/// </summary>
public sealed class MusicApiProvider : IMusicSourceProvider
{
    public static readonly MusicApiProvider Instance = new();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public string Kind => MusicSourceKinds.MusicApi;

    public bool SupportsSearch => true;

    public async Task<IReadOnlyList<OnlineSong>> SearchAsync(
        MusicSourceConfig source, string keyword, CancellationToken cancellationToken = default)
    {
        var url = $"{source.Url.TrimEnd('/')}/v1/search?q={Uri.EscapeDataString(keyword)}" +
                  $"&source=all&size=20&origin={Uri.EscapeDataString(string.IsNullOrWhiteSpace(source.Origin) ? "cmusic" : source.Origin)}";
        var body = await Http.GetStringAsync(url, cancellationToken).ConfigureAwait(false);
        return ParseSearch(body);
    }

    public async Task<string> ResolvePlayUrlAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default)
    {
        var url = $"{source.Url.TrimEnd('/')}/v1/song/url?source={Uri.EscapeDataString(song.SourceId)}" +
                  $"&id={Uri.EscapeDataString(song.SongId)}&quality={source.Quality}" +
                  $"&origin={Uri.EscapeDataString(string.IsNullOrWhiteSpace(source.Origin) ? "cmusic" : source.Origin)}";
        var body = await Http.GetStringAsync(url, cancellationToken).ConfigureAwait(false);
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.Object
                && data.TryGetProperty("url", out var urlElement)
                && urlElement.ValueKind == JsonValueKind.String
                && urlElement.GetString() is { Length: > 0 } resolved)
            {
                return resolved;
            }
        }
        catch (JsonException)
        {
            // 代理返回了非 JSON(如错误页/空体):统一转用户可读错误,避免炸调用方。
            throw new MusicSourceException(Tr.R(Lang.Provider.InvalidJson));
        }

        throw new MusicSourceException(Tr.R(Lang.Provider.NoPlayableUrl));
    }

    /// <summary>解析 /v1/search 响应(宽松取字段:兼容自建代理的键名差异)。</summary>
    public static IReadOnlyList<OnlineSong> ParseSearch(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var list = document.RootElement;
            if (list.TryGetProperty("data", out var data))
            {
                list = data.ValueKind == JsonValueKind.Object
                    ? (data.TryGetProperty("songs", out var songs) ? songs
                        : data.TryGetProperty("list", out var nested) ? nested : data)
                    : data;
            }

            if (list.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<OnlineSong>();
            foreach (var row in list.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var songId = GdStr(row, "id") ?? GdStr(row, "songId");
                var name = GdStr(row, "name") ?? GdStr(row, "title") ?? GdStr(row, "song");
                if (songId is null || name is null)
                {
                    continue;
                }

                var artist = GdStr(row, "artist") ?? GdStr(row, "artists") ?? GdStr(row, "singer") ?? string.Empty;
                result.Add(new OnlineSong(
                    GdStr(row, "source") ?? GdStr(row, "platform") ?? string.Empty,
                    songId, songId, name, artist));
            }

            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? GdStr(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() is { Length: > 0 } text ? text : null
            : value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
}
