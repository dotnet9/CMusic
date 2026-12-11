using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows;

/// <summary>
/// 一页的曲目行(每个页面各持一份:本地曲库 / 收藏 / 最近播放 / 详情 / 首页「最近在听」)。
/// 负责装行(两位序号 + 位次)、整列播放、行内收藏、当前行高亮;自己订阅换歌事件点亮当前行。
/// 起播与收藏落库都不认识播放中心和门面:起播发总线事件,收藏经 <see cref="IMusicFavorites" />。
/// </summary>
public sealed class MusicTrackListViewModel : ObservableObject, IDisposable
{
    private readonly MusicLibraryRoot _root;
    private readonly IEventBus _eventBus;
    private readonly IMusicFavorites _favorites;
    private readonly IMusicTrackRowActions? _actions;
    private readonly EventBusSubscriptions _subscriptions;

    public MusicTrackListViewModel(MusicLibraryRoot root, IEventBus eventBus,
        IMusicFavorites favorites, IMusicTrackRowActions? actions = null)
    {
        _root = root;
        _eventBus = eventBus;
        _favorites = favorites;
        _actions = actions;
        PlayAllCommand = new RelayCommand(PlayAll);
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<NowPlayingChangedEvent>(e => Highlight(e.Item));
    }

    public ObservableCollection<MusicTrackRowViewModel> Rows { get; } = [];

    /// <summary>播放全部(工具条「▶ 播放全部」)。</summary>
    public ICommand PlayAllCommand { get; }

    /// <summary>没有行(视图空态)。</summary>
    public bool IsEmpty => Rows.Count == 0;

    /// <summary>清空后整批装行。</summary>
    public void Fill(IEnumerable<MusicTrack> tracks)
    {
        Rows.Clear();
        Add(tracks);
    }

    /// <summary>追加一批行(序号接在现有行后)。</summary>
    public void Add(IEnumerable<MusicTrack> tracks)
    {
        foreach (var track in tracks)
        {
            var index = Rows.Count;
            Rows.Add(new MusicTrackRowViewModel(track, PlayFrom, ToggleFavorite, _actions)
            {
                Index = index,
                Number = (index + 1).ToString("00"),
            });
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    /// <summary>行 → 队列条目(PlayTarget 存完整路径,续播/落盘用它)。</summary>
    public NowPlayingItem ItemOf(MusicTrackRowViewModel row) => MusicQueueItems.FromTrack(_root, row.Track);

    /// <summary>整列入队、从所点行起播(QQ 音乐式)。</summary>
    public void PlayFrom(MusicTrackRowViewModel row)
    {
        var start = Rows.IndexOf(row);
        if (start >= 0)
        {
            PublishPlay(start, Tr.F(Lang.Status.PlayingFormat, row.Title, row.Artist), row.Track.FilePath);
        }
    }

    /// <summary>整列入队从头播(批量动作)。</summary>
    public void PlayAll()
    {
        if (Rows.Count > 0)
        {
            PublishPlay(0, Tr.F(Lang.Status.PlayingFormat, Rows[0].Title, Rows[0].Artist), Rows[0].Track.FilePath);
        }
    }

    private void PublishPlay(int start, string statusText, string bumpPath) =>
        _eventBus.Publish(new MusicPlayRequestedEvent(Rows.Select(ItemOf).ToList(), start, statusText, bumpPath));

    private void ToggleFavorite(MusicTrackRowViewModel row, bool favorite)
    {
        _favorites.Set(row.Track.FilePath, favorite);
        row.Track = row.Track with { Favorite = favorite };
    }

    /// <summary>
    /// 按播放中心当前条目点亮行:本地条目比完整路径(库里存相对路径,先补全),在线/电台条目不点亮任何行。
    /// </summary>
    public void Highlight(NowPlayingItem? current)
    {
        var currentPath = current is { Kind: NowPlayingKinds.Local } ? current.PlayTarget : null;
        foreach (var row in Rows)
        {
            row.IsCurrent = currentPath is not null
                && _root.FullPathOf(row.Track.FilePath) == currentPath;
        }
    }

    /// <summary>解除总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose() => _subscriptions.Dispose();
}
