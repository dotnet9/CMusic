namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>源参数包(sources.params_json 列的载体;与 MusicSourceConfig 的参数字段一一对应)。</summary>
public sealed record MusicSourceParams
{
    public string Tag { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public int Limit { get; set; }
    public string SourceId { get; set; } = string.Empty;
    public int Br { get; set; }
    public string Quality { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
}
