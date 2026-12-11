using System.Text.Json;
using System.Text.Json.Serialization;
using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// 一条音乐源的配置(库表 sources 逐字段展开);
/// 参数字段按 kind 取用:radio-browser 用 Tag/Language/Limit,gdmusic 用 SourceId/Br,musicapi 用 Quality/Origin。
/// </summary>
public sealed record MusicSourceConfig(
    string Name,
    string Kind,
    string Url,
    string Tag = "",
    string Language = "",
    int Limit = 200,
    string SourceId = "",
    int Br = 320,
    string Quality = "standard",
    string Origin = "cmusic")
{
    /// <summary>按 kind 收窄成进库参数包(源 kind 的 URL 已含自身检索参数时其余字段留默认)。</summary>
    public MusicSourceParams ToParams() => new()
    {
        Tag = Tag,
        Language = Language,
        Limit = Limit,
        SourceId = SourceId,
        Br = Br,
        Quality = Quality,
        Origin = Origin,
    };

    /// <summary>从库表行展开配置;paramsJson 为空或解析失败走全默认(旧行/坏数据兜底)。</summary>
    public static MusicSourceConfig FromSource(MusicSource source)
    {
        var config = new MusicSourceConfig(source.Name, source.Kind, source.Url);
        if (string.IsNullOrWhiteSpace(source.ParamsJson))
        {
            return config;
        }

        try
        {
            var parameters = JsonSerializer.Deserialize<MusicSourceParams>(source.ParamsJson, ParamsJsonOptions);
            if (parameters is null)
            {
                return config;
            }

            return config with
            {
                Tag = parameters.Tag,
                Language = parameters.Language,
                Limit = parameters.Limit,
                SourceId = parameters.SourceId,
                Br = parameters.Br,
                Quality = parameters.Quality,
                Origin = parameters.Origin,
            };
        }
        catch (JsonException)
        {
            return config;
        }
    }

    /// <summary>配置进库参数包序列化(AddSource 前调用;稳定选项防往返漂移)。</summary>
    public string EncodeParams() => JsonSerializer.Serialize(ToParams(), ParamsJsonOptions);

    internal static readonly JsonSerializerOptions ParamsJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };
}
