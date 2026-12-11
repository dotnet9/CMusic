
using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Library;

/// <summary>
/// 本地曲库(领域端口):曲目、专辑、歌手、收藏、播放历史与统计的读写口径。
/// 展示层与应用层只认这个口;SQLite 落库在基础设施层的适配器里。
/// </summary>
public interface ITrackLibrary
{
    IReadOnlyList<MusicTrack> All();

    /// <summary>按关键词搜曲目(标题/艺术家/专辑/流派)。</summary>
    IReadOnlyList<MusicTrack> Search(string keyword, int limit);

    IReadOnlyList<MusicTrack> Favorites();

    /// <summary>最近播放(按播放时间倒序)。</summary>
    IReadOnlyList<MusicTrack> RecentlyPlayed(int limit);

    IReadOnlyList<MusicTrack> MostPlayed();

    IReadOnlyList<MusicTrack> InAlbum(string albumKey);

    IReadOnlyList<MusicTrack> ByArtist(string artist);

    /// <summary>按库内相对路径取一条曲目(没有返回 null)。</summary>
    MusicTrack? Find(string filePath);

    /// <summary>按专辑归并键取专辑概览(库里没有这张专辑返回 null)。</summary>
    AlbumSummary? FindAlbum(string albumKey);

    /// <summary>按歌手名取歌手概览(库里没有返回 null)。</summary>
    ArtistSummary? FindArtist(string artist);

    IReadOnlyList<AlbumSummary> Albums();

    IReadOnlyList<ArtistSummary> Artists();

    long Count();

    LibraryStatistics Statistics();

    void SetFavorites(IReadOnlyList<string> filePaths, bool favorite);

    /// <summary>记一次播放(播放次数 + 播放明细)。</summary>
    void RecordPlay(string filePath);

    /// <summary>近 N 天的播放次数。</summary>
    long CountPlays(int days);

    IReadOnlyList<PlayRecord> PlayHistory(int days, int limit);
}
