namespace CMusic.Modules.Music.Domain.Library;

/// <summary>一条播放明细(值对象):哪首(unix 秒)何时播的。</summary>
public sealed record PlayRecord(string FilePath, long PlayedAt);
