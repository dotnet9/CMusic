using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.Domain.Events;

/// <summary>领域事件:库内一曲的收藏态变了(收藏页据此把取消收藏的行出列,播放条键同步字形)。</summary>
public sealed class TrackFavoriteChangedEvent(string filePath, bool favorite) : Command
{
    public string FilePath { get; } = filePath;

    public bool Favorite { get; } = favorite;
}
