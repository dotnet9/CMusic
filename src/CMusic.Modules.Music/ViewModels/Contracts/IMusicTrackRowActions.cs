using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows;

namespace CMusic.Modules.Music.ViewModels.Contracts;

/// <summary>曲目行「⋯」菜单动作(下一首播放 / 查看专辑 / 查看歌手 / 添加到歌单 / 歌单内整理)。</summary>
public interface IMusicTrackRowActions
{
    /// <summary>可选歌单。</summary>
    IReadOnlyList<PlaylistCardViewModel> Playlists { get; }

    /// <summary>当前是否在某张歌单的详情里(此时菜单多出「移出歌单 / 上移 / 下移」)。</summary>
    bool CanEditPlaylist { get; }

    /// <summary>下一首播放:插到当前曲目之后。</summary>
    void QueueNext(MusicTrackRowViewModel row);

    void ViewAlbum(MusicTrackRowViewModel row);

    void ViewArtist(MusicTrackRowViewModel row);

    Task AddToPlaylistAsync(MusicTrackRowViewModel row, long playlistId);

    Task RemoveFromPlaylistAsync(MusicTrackRowViewModel row);

    /// <summary>歌单内上移(-1)/下移(+1)一曲。</summary>
    Task MoveInPlaylistAsync(MusicTrackRowViewModel row, int direction);

    /// <summary>菜单「＋ 新歌单」:按名字建单并把这行收进去。</summary>
    Task CreatePlaylistAndAddAsync(MusicTrackRowViewModel row, string name);
}
