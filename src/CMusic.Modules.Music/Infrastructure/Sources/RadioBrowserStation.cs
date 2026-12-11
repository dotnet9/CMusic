namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>一条 RadioBrowser 电台检索结果。</summary>
public sealed record RadioBrowserStation(string Name, string Url, string Group);
