using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请重载当前页(歌单增删改、重扫完成、排序切换等数据面变化)。
/// </summary>
public sealed class MusicReloadRequestedEvent : Command;
