using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="ITrackLibrary" /> 的 SQLite 适配器:把库句柄的方法翻译成曲库端口,元组转值对象。</summary>
public sealed class TrackLibrary : ITrackLibrary
{
    private readonly MusicDatabase _database;

    public TrackLibrary(MusicDatabase database)
    {
        _database = database;
    }

    public IReadOnlyList<MusicTrack> All() => _database.GetAllTracks();

    public IReadOnlyList<MusicTrack> Search(string keyword, int limit) => _database.SearchTracks(keyword, limit);

    public IReadOnlyList<MusicTrack> Favorites() => _database.GetFavoriteTracks();

    public IReadOnlyList<MusicTrack> RecentlyPlayed(int limit) => _database.GetRecentlyPlayed(limit);

    public IReadOnlyList<MusicTrack> MostPlayed() => _database.GetMostPlayed();

    public IReadOnlyList<MusicTrack> InAlbum(string albumKey) => _database.GetTracksByAlbum(albumKey);

    public IReadOnlyList<MusicTrack> ByArtist(string artist) => _database.GetTracksByArtist(artist);

    public MusicTrack? Find(string filePath) => _database.FindTrack(filePath);

    public AlbumSummary? FindAlbum(string albumKey)
    {
        var tracks = _database.GetTracksByAlbum(albumKey);
        if (tracks.Count == 0)
        {
            return null;
        }

        var head = tracks[0];
        return new AlbumSummary(albumKey, head.Album,
            head.AlbumArtist.Length > 0 ? head.AlbumArtist : head.Artist,
            tracks.Count, tracks.Sum(t => t.DurationMs),
            tracks.Select(t => t.CoverPath).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? string.Empty);
    }

    public ArtistSummary? FindArtist(string artist)
    {
        var tracks = _database.GetTracksByArtist(artist);
        return tracks.Count == 0
            ? null
            : new ArtistSummary(artist, tracks.Count, _database.GetAlbums().Count(a => a.Artist == artist));
    }

    public IReadOnlyList<AlbumSummary> Albums() => _database.GetAlbums()
        .Select(a => new AlbumSummary(a.AlbumKey, a.Album, a.Artist, a.Tracks, a.DurationMs, a.CoverPath))
        .ToList();

    public IReadOnlyList<ArtistSummary> Artists() => _database.GetArtists()
        .Select(a => new ArtistSummary(a.Artist, a.Tracks, a.Albums))
        .ToList();

    public long Count() => _database.CountTracks();

    public LibraryStatistics Statistics()
    {
        var stats = _database.GetLibraryStats();
        return new LibraryStatistics(stats.Tracks, stats.Albums, stats.Artists, stats.TotalBytes);
    }

    public void SetFavorites(IReadOnlyList<string> filePaths, bool favorite) =>
        _database.SetTracksFavorite(filePaths, favorite);

    public void RecordPlay(string filePath) => _database.BumpPlay(filePath);

    public long CountPlays(int days) => _database.CountPlayHistory(days);

    public IReadOnlyList<PlayRecord> PlayHistory(int days, int limit) =>
        _database.GetPlayHistory(days, limit).Select(p => new PlayRecord(p.FilePath, p.PlayedAt)).ToList();
}
