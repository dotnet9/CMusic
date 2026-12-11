using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;

namespace CMusic.Modules.Music.ViewModels.Player;

/// <summary>库曲目 → 播放队列条目(本地条目的 PlayTarget 是完整路径;封面缺失转 null)。</summary>
public static class MusicQueueItems
{
    public static NowPlayingItem FromTrack(string musicRoot, MusicTrack track) =>
        new(track.Title, track.Artist, track.Album, NowPlayingKinds.Local,
            Path.IsPathRooted(track.FilePath) ? track.FilePath : Path.Combine(musicRoot, track.FilePath),
            CoverPath: NullIfEmpty(track.CoverPath));

    /// <summary>库根下的曲目 → 队列条目。</summary>
    public static NowPlayingItem FromTrack(MusicLibraryRoot root, MusicTrack track) =>
        FromTrack(root.Folder, track);

    public static IReadOnlyList<NowPlayingItem> FromTracks(string musicRoot, IEnumerable<MusicTrack> tracks) =>
        tracks.Select(t => FromTrack(musicRoot, t)).ToList();

    /// <summary>库根下的一批曲目 → 队列条目(保持顺序)。</summary>
    public static IReadOnlyList<NowPlayingItem> FromTracks(MusicLibraryRoot root, IEnumerable<MusicTrack> tracks) =>
        FromTracks(root.Folder, tracks);

    /// <summary>空白串转 null(封面路径缺失的统一口径)。</summary>
    public static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
