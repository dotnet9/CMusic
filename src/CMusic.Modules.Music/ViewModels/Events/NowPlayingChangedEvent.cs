using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 当前播放条目变化(进程内广播):换歌、队列游标移动、收编会话时由播放中心发布。
/// 消费方各自订阅、互不引用:各曲目列表点亮当前行、宿主窗口标题跟播(QQ 音乐任务栏形态)。
/// </summary>
public sealed class NowPlayingChangedEvent : Command
{
    public NowPlayingChangedEvent(string? title, string? artist, string kind, NowPlayingItem? item = null)
    {
        Title = title;
        Artist = artist;
        Kind = kind;
        Item = item;
    }

    /// <summary>当前曲目名(无会话为 null)。</summary>
    public string? Title { get; }

    /// <summary>当前歌手(未知为 null)。</summary>
    public string? Artist { get; }

    /// <summary>条目类型(local/online/station,NowPlayingKinds 稳定键)。</summary>
    public string Kind { get; }

    /// <summary>完整队列条目(订阅方按自己的判据对账;无会话为 null)。</summary>
    public NowPlayingItem? Item { get; }
}
