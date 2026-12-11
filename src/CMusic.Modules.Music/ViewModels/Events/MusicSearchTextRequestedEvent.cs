using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请把顶栏搜索框换成指定词(搜歌页历史/推荐芯片点击,原型同步输入框内容)。
/// </summary>
public sealed class MusicSearchTextRequestedEvent(string text) : Command
{
    public string Text { get; } = text;
}
