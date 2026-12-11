using System.Text.Json;

namespace CMusic.Modules.Music.ViewModels.Ai.Presenting;

/// <summary>读工具调用参数 / 工具返回里的 JSON:坏 JSON、形状不对一律当没有——讲解员只认字段、不抛异常。</summary>
internal static class ToolResultJson
{
    /// <summary>顶层是一个对象时取出它(调用参数就是这种形状;空串当空对象)。</summary>
    public static bool TryOpenObject(string? json, out JsonElement root)
    {
        root = default;
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            root = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>工具返回是 <c>{ok:true, payload:{…}}</c> 时取出 payload;失败回执、坏 JSON、没有 payload 都返回 false。</summary>
    public static bool TryOpenPayload(string? json, out JsonElement payload)
    {
        payload = default;
        if (!TryOpenObject(json, out var root)
            || !root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True
            || !root.TryGetProperty("payload", out var body) || body.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        payload = body.Clone();
        return true;
    }

    /// <summary>字符串字段;不是字符串当空。</summary>
    public static string Str(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    /// <summary>整数字段;不是整数当没有。</summary>
    public static long? Long(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number)
            ? number
            : null;

    /// <summary>数组字段里的各项(不是数组当空)。</summary>
    public static IReadOnlyList<JsonElement> List(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray()]
            : [];
}
