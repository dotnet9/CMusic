using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.Domain.Events;

/// <summary>领域事件:某个电台的收藏态变了(宿主据此重建侧栏「收藏电台」分区)。</summary>
public sealed class StationFavoriteChangedEvent(long stationId, bool favorite) : Command
{
    public long StationId { get; } = stationId;

    public bool Favorite { get; } = favorite;
}
