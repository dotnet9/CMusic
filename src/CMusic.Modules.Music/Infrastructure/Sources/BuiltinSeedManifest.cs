using System.Text.Json;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Localization;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// 出厂源清单(music-radio.json,format=cmusic.sources)条目 → 源配置的解析器。
/// 语言感知:条目可选 nameByLang/urlByLang 映射(两位语言码),按界面语言取用,
/// 缺映射回落基础 name/url —— 数据全在 JSON,代码只管解析。
/// </summary>
public static class BuiltinSeedManifest
{
    /// <summary>解析一条清单条目;URL 缺失返回 null(调用方跳过)。</summary>
    public static MusicSourceConfig? ToConfig(JsonElement source, string lang)
    {
        // 出厂清单可显式关闭条目:例如本机自建服务,未部署时不应制造一个默认失败源。
        // 用户仍可通过「添加在线音源」手动配置该服务。
        if (source.TryGetProperty("enabled", out var enabled)
            && enabled.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        var (name, url) = ResolveByLang(source, lang);
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return new MusicSourceConfig(
            name,
            GetString(source, "kind") ?? MusicSourceKinds.M3u,
            url,
            Tag: GetString(source, "tag") ?? string.Empty,
            Language: GetString(source, "language") ?? string.Empty,
            Limit: source.TryGetProperty("limit", out var limit) && limit.TryGetInt32(out var limitValue) ? limitValue : 200,
            SourceId: GetString(source, "source") ?? string.Empty,
            Br: source.TryGetProperty("br", out var br) && br.TryGetInt32(out var brValue) ? brValue : 320,
            Quality: GetString(source, "quality") ?? "standard",
            Origin: GetString(source, "origin") ?? "cmusic");
    }

    /// <summary>按语言取名字与 URL:nameByLang/urlByLang 命中两位语言码用之,否则回落基础字段。</summary>
    public static (string Name, string Url) ResolveByLang(JsonElement source, string lang)
    {
        var name = ByLang(source, "nameByLang", lang) ?? GetString(source, "name") ?? string.Empty;
        var url = ByLang(source, "urlByLang", lang) ?? GetString(source, "url");
        return (name, url ?? string.Empty);
    }

    private static string? ByLang(JsonElement source, string property, string lang)
    {
        if (!source.TryGetProperty(property, out var map) || map.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // 两位码优先(zh),全码回落(zh-CN):映射键写什么就用什么。
        return map.TryGetProperty(lang, out var exact) && exact.ValueKind == JsonValueKind.String
            ? exact.GetString()
            : map.TryGetProperty(lang.Split('-')[0], out var prefix) && prefix.ValueKind == JsonValueKind.String
                ? prefix.GetString()
                : null;
    }

    private static string? GetString(JsonElement source, string property) =>
        source.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
