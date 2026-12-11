using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 状态行文案:Notify=true 是动作反馈(同时弹 toast),false 是装载信息(只写状态行)。
/// </summary>
public sealed class MusicStatusEvent(string text, bool notify = true) : Command
{
    public string Text { get; } = text;

    public bool Notify { get; } = notify;
}
