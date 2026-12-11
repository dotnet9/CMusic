namespace CMusic.Modules.Music.Domain.Radio;

/// <summary>一个源的站点分组(归一化组键 + 站点数);分组芯片行按它装。</summary>
public sealed record StationGroup(string Key, int Count);
