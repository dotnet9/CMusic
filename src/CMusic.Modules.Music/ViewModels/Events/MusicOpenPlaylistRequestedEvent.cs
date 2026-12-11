using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>请进歌单详情(键 = 歌单 id)。</summary>
public sealed class MusicOpenPlaylistRequestedEvent(long playlistId) : Command
{
    public long PlaylistId { get; } = playlistId;
}
