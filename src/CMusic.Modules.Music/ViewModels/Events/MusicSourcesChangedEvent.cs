using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 源清单变了(增删源 / 站点清单重拉):宿主据此重建侧栏,门面据此重载当前页。
/// </summary>
public sealed class MusicSourcesChangedEvent : Command;
