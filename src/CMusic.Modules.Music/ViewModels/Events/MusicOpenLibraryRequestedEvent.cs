using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 模块请求打开/切换音乐文件夹(首页空库空态的「选择音乐文件夹」入口,M170):
/// 模块只发意图,选目录的文件夹选择器与开库流程由宿主壳视图接(ShellNavigation.ChooseLibraryAsync)。
/// </summary>
public sealed class MusicOpenLibraryRequestedEvent : Command
{
}
