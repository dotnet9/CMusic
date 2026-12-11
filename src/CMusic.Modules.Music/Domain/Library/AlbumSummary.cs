namespace CMusic.Modules.Music.Domain.Library;

/// <summary>专辑概览(值对象):专辑归并键、艺术家、曲目数、总时长与封面缓存路径。</summary>
public sealed record AlbumSummary(
    string AlbumKey,
    string Album,
    string Artist,
    int Tracks,
    long DurationMs,
    string CoverPath);
