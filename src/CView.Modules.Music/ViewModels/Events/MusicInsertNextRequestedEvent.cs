using CView.Infrastructure.Music;
using CView.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;

namespace CView.Modules.Music.ViewModels.Events;

/// <summary>
/// 请把一条插到当前曲目之后(「下一首播放」,不打断播放)。
/// </summary>
public sealed class MusicInsertNextRequestedEvent(NowPlayingItem item) : Command
{
    public NowPlayingItem Item { get; } = item;
}
