using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Playlists;

/// <summary>歌单(领域端口):歌单本身的增删改与歌内收歌 / 移歌 / 排序。</summary>
public interface IPlaylistRepository
{
    IReadOnlyList<MusicDatabase.PlaylistRow> All();

    MusicDatabase.PlaylistRow Create(string name);

    void Rename(long id, string name);

    void Delete(long id);

    IReadOnlyList<MusicTrack> Tracks(long id);

    void AddTracks(long id, IEnumerable<string> filePaths);

    void RemoveTrack(long id, string filePath);

    /// <summary>歌内上移(-1)/下移(+1)一曲;越界或无效返回 false。</summary>
    bool MoveTrack(long id, string filePath, int direction);
}
