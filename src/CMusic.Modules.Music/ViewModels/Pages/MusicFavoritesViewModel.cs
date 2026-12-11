using System.Windows.Input;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 我的收藏页:收藏曲目行 + 计数 + 空态。订阅收藏变化事件:在本页取消收藏的行即时出列(QQ 音乐行为)。
/// </summary>
public sealed class MusicFavoritesViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly MusicTrackListViewModel _tracks;
    private readonly MusicPageState _page;
    private readonly IEventBus _eventBus;
    private readonly EventBusSubscriptions _subscriptions;

    public MusicFavoritesViewModel(ITrackLibrary library, Func<MusicTrackListViewModel> trackLists,
        MusicPageState page, IEventBus eventBus)
    {
        _library = library;
        _tracks = trackLists();
        _page = page;
        _eventBus = eventBus;
        GoLibraryCommand = new RelayCommand(() =>
            _eventBus.Publish(new MusicNavigationRequestedEvent(MusicPageState.Library)));
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<TrackFavoriteChangedEvent>(e =>
        {
            if (_page.ShowFavorites && !e.Favorite)
            {
                Load(MusicPageState.Favorites);
            }
        });
    }

    public bool Matches(string category) => category == MusicPageState.Favorites;

    /// <summary>本页的曲目行(本页自己的列表)。</summary>
    public MusicTrackListViewModel Tracks => _tracks;

    /// <summary>工具条「▶ 播放全部」。</summary>
    public ICommand PlayAllCommand => _tracks.PlayAllCommand;

    /// <summary>空态「去本地曲库逛逛」。</summary>
    public ICommand GoLibraryCommand { get; }

    private int _count;

    /// <summary>已收藏曲目数。</summary>
    public int Count
    {
        get => _count;
        private set
        {
            if (SetProperty(ref _count, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(CountText));
            }
        }
    }

    public bool IsEmpty => Count == 0;

    /// <summary>工具条「已收藏 N 首歌曲」(原型 collection-toolbar)。</summary>
    public string CountText => Tr.F(Lang.Favorites.CountFormat, Count);

    /// <summary>装收藏曲目。</summary>
    public void Load(string category)
    {
        _tracks.Fill(_library.Favorites());
        Count = _tracks.Rows.Count;
        _eventBus.Publish(new MusicStatusEvent(
            Tr.F(Lang.Status.ListFormat, Tr.R(Lang.Category.Favorites), Count), notify: false));
    }

    /// <summary>解除总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose()
    {
        _tracks.Dispose();
        _subscriptions.Dispose();
    }
}
