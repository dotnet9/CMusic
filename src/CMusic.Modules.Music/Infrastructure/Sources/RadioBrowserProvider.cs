using System.Net.Http;
using System.Text;
using System.Text.Json;
using CMusic.Modules.Music.Domain.Sources;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// radio-browser.info 社区电台目录提供者(4.5万+ 台,免费开源 API):
/// 配置 Url = 完整检索端点(含 tag/language/limit 参数),返回站点转电台清单。
/// </summary>
public sealed class RadioBrowserProvider : IMusicSourceProvider
{
    public static readonly RadioBrowserProvider Instance = new();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public string Kind => MusicSourceKinds.RadioBrowser;

    public bool SupportsStationPull => true;

    public async Task<IReadOnlyList<MusicStationEntry>> PullStationsAsync(
        MusicSourceConfig source, CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(source.Url, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new MusicSourceException($"RadioBrowser 返回 {(int)response.StatusCode}");
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var stations = ParseStations(json);
        return stations
            .Select(s => new MusicStationEntry(s.Name, s.Url, s.Group))
            .ToList();
    }

    /// <summary>解析 stations 检索 JSON 数组(纯逻辑可测);坏条目跳过,分组取首个标签或国家。</summary>
    public static IReadOnlyList<RadioBrowserStation> ParseStations(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            var result = new List<RadioBrowserStation>();
            foreach (var row in document.RootElement.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var name = Str(row, "name");
                var url = Str(row, "url_resolved") ?? Str(row, "url");
                if (name is null || url is null)
                {
                    continue;
                }

                var group = Str(row, "tags") is { Length: > 0 } tags
                    ? tags.Split(',')[0].Trim()
                    : Str(row, "country") ?? "radio";
                result.Add(new RadioBrowserStation(name, url, group));
            }

            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>站点列表转 M3U 文本(与 M3U 拉取管线互通)。</summary>
    public static string BuildM3U(IEnumerable<RadioBrowserStation> stations)
    {
        var builder = new StringBuilder("#EXTM3U\n");
        foreach (var station in stations)
        {
            var group = station.Group.Replace("\"", string.Empty);
            builder.Append("#EXTINF:-1,tvg-group=\"").Append(group).Append("\",")
                .Append(station.Name.Replace("\"", string.Empty)).Append('\n');
            builder.Append(station.Url).Append('\n');
        }

        return builder.ToString();
    }

    private static string? Str(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim() is { Length: > 0 } text ? text : null
            : null;
}
