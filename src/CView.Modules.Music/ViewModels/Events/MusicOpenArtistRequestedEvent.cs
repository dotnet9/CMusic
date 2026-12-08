using CodeWF.Toolkit.EventBus;

namespace CView.Modules.Music.ViewModels.Events;

/// <summary>
/// 请进歌手详情。
/// </summary>
public sealed class MusicOpenArtistRequestedEvent(string artist) : Command
{
    public string Artist { get; } = artist;
}
