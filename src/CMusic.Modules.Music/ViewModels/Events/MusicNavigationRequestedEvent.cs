using CMusic.Modules.Music.ViewModels.Pages;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请换页(参数是分类稳定键,见 MusicPageState)。
/// </summary>
public sealed class MusicNavigationRequestedEvent(string category) : Command
{
    public string Category { get; } = category;
}
