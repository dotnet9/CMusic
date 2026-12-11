using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.Application.Favorites;

/// <summary>曲目收藏用例:写曲库 + 广播领域事件。调用方(行、详情页、播放条)都不直接碰库。</summary>
public sealed class MusicFavorites : IMusicFavorites
{
    private readonly ITrackLibrary _library;
    private readonly MusicLibraryRoot _root;
    private readonly IEventBus _eventBus;

    public MusicFavorites(ITrackLibrary library, MusicLibraryRoot root, IEventBus eventBus)
    {
        _library = library;
        _root = root;
        _eventBus = eventBus;
    }

    public bool IsFavorite(string fullPath) =>
        (_library.Find(_root.RelativePathOf(fullPath)) ?? _library.Find(fullPath))?.Favorite ?? false;

    public void Set(string libraryPath, bool favorite) => SetAll([libraryPath], favorite);

    public void SetAtFullPath(string fullPath, bool favorite) => Set(_root.RelativePathOf(fullPath), favorite);

    public void SetAll(IReadOnlyList<string> libraryPaths, bool favorite)
    {
        _library.SetFavorites(libraryPaths, favorite);
        foreach (var path in libraryPaths)
        {
            _eventBus.Publish(new TrackFavoriteChangedEvent(path, favorite));
        }
    }
}
