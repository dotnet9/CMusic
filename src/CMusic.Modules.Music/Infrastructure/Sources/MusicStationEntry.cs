namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>电台/站点清单条目(station-list 源的拉取产出)。</summary>
public sealed record MusicStationEntry(string Name, string Url, string Group);
