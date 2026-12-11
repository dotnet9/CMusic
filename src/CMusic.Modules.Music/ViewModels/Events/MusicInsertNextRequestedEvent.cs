using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请把一条插到当前曲目之后(「下一首播放」,不打断播放)。
/// </summary>
public sealed class MusicInsertNextRequestedEvent(NowPlayingItem item) : Command
{
    public NowPlayingItem Item { get; } = item;
}
