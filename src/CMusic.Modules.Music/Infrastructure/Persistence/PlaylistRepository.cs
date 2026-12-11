using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Playlists;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="IPlaylistRepository" /> 的 SQLite 适配器。</summary>
public sealed class PlaylistRepository : IPlaylistRepository
{
    private readonly MusicDatabase _database;

    public PlaylistRepository(MusicDatabase database)
    {
        _database = database;
    }

    public IReadOnlyList<MusicDatabase.PlaylistRow> All() => _database.GetPlaylists();

    public MusicDatabase.PlaylistRow Create(string name) => _database.CreatePlaylist(name);

    public void Rename(long id, string name) => _database.RenamePlaylist(id, name);

    public void Delete(long id) => _database.DeletePlaylist(id);

    public IReadOnlyList<MusicTrack> Tracks(long id) => _database.GetPlaylistTracks(id);

    public void AddTracks(long id, IEnumerable<string> filePaths) => _database.AddTracksToPlaylist(id, filePaths);

    public void RemoveTrack(long id, string filePath) => _database.RemoveTrackFromPlaylist(id, filePath);

    public bool MoveTrack(long id, string filePath, int direction) => _database.MovePlaylistTrack(id, filePath, direction);
}
