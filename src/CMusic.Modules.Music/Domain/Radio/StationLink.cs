
namespace CMusic.Modules.Music.Domain.Radio;

/// <summary>站点入库条目(值对象):站点名、流地址、分组与所属源。</summary>
public sealed record StationLink(string Name, string Url, string Group, long SourceId);
