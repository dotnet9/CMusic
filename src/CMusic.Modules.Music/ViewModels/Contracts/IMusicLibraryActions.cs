using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Rows.Cards;

namespace CMusic.Modules.Music.ViewModels.Contracts;

/// <summary>搜歌页要用的库动作(依赖倒置):本地结果行要看专辑/歌手、加进歌单。</summary>
public interface IMusicLibraryActions
{
    /// <summary>可选歌单(行菜单「添加到歌单」那一组)。</summary>
    IReadOnlyList<PlaylistCardViewModel> Playlists { get; }

    /// <summary>按曲目直达专辑详情。</summary>
    void OpenAlbumOf(MusicTrack track);

    /// <summary>按歌手名直达歌手详情。</summary>
    void OpenArtistOf(string artist);

    /// <summary>把一首库内曲目加进歌单。</summary>
    Task AddTrackToPlaylistAsync(long playlistId, string filePath);

    /// <summary>新建歌单并把这首曲目加进去(行菜单「＋ 新歌单」)。</summary>
    Task CreatePlaylistAndAddAsync(string name, string filePath);
}
