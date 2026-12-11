using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>测试曲目:字段按 <see cref="MusicTrack" /> 位置顺序填齐,专辑艺术家默认同歌手。</summary>
public static class TrackSeed
{
    public static MusicTrack Create(string file, string title, string artist, string album,
        long durationMs = 180_000, long sizeBytes = 100) =>
        new(file, title, artist, album, artist, string.Empty, null, null, durationMs, sizeBytes, 0);
}
