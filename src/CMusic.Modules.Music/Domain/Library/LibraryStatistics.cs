namespace CMusic.Modules.Music.Domain.Library;

/// <summary>曲库统计(值对象):曲数、专辑数、歌手数与占用字节。</summary>
public sealed record LibraryStatistics(long Tracks, int Albums, int Artists, long TotalBytes);
