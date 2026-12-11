namespace CMusic.Modules.Music.Domain.Library;

/// <summary>歌手概览(值对象):曲数与专辑数。</summary>
public sealed record ArtistSummary(string Artist, int Tracks, int Albums);
