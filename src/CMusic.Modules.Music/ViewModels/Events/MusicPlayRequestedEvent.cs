using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请起播:整列入队 + 起播位次 + 状态行文案;BumpPath 是要计一次播放的库内相对路径(在线/电台为空)。
/// </summary>
public sealed class MusicPlayRequestedEvent(
    IReadOnlyList<NowPlayingItem> items,
    int startIndex,
    string statusText,
    string? bumpPath = null) : Command
{
    public IReadOnlyList<NowPlayingItem> Items { get; } = items;

    public int StartIndex { get; } = startIndex;

    public string StatusText { get; } = statusText;

    public string? BumpPath { get; } = bumpPath;
}
