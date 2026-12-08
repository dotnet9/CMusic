using CodeWF.Toolkit.EventBus;

namespace CView.Modules.Music.ViewModels.Events;

/// <summary>
/// 请进专辑详情(键 = 专辑归并键 album_artist + 换行 + album)。
/// </summary>
public sealed class MusicOpenAlbumRequestedEvent(string albumKey) : Command
{
    public string AlbumKey { get; } = albumKey;
}
