using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Events;

/// <summary>
/// 请落到搜歌页并把来源范围切到该搜歌源。
/// </summary>
public sealed class MusicOpenSearchSourceEvent(long sourceId) : Command
{
    public long SourceId { get; } = sourceId;
}
