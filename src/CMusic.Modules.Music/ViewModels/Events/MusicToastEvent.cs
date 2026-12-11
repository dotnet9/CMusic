using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 动作反馈 toast(宿主订阅;原型 toast 与侧栏状态行同步)。
/// </summary>
public sealed class MusicToastEvent(string text) : Command
{
    public string Text { get; } = text;
}
