using System.Collections.ObjectModel;
using CMusic.Infrastructure.Music;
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
/// 最近播放页的页级状态:排序档(策略)、近 7 天摘要、可展开的播放明细(M111)。
/// 曲目行是本页自己的列表——排序一变就发重载事件,由门面按新顺序重装。
/// </summary>
public sealed partial class MusicRecentViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly IEventBus _eventBus;

    public MusicRecentViewModel(ITrackLibrary library, Func<MusicTrackListViewModel> trackLists, IEventBus eventBus)
    {
        _library = library;
        Tracks = trackLists();
        _eventBus = eventBus;
    }

    /// <summary>解除曲目行列表的总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose() => Tracks.Dispose();

    /// <summary>最多列出多少首最近播放(与库层默认口径一致)。</summary>
    private const int HistoryLimit = 200;

    /// <summary>排序档:固定 0(按最近播放时间 ↓;排序键已随原型定稿移除,列表恒按最近播放)。</summary>
    private int _sort = 0;

    public bool Matches(string category) => category == MusicPageState.Recent;

    /// <summary>本页的曲目行(本页自己的列表)。</summary>
    public MusicTrackListViewModel Tracks { get; }

    /// <summary>排序策略固定:按最近播放时间 ↓(排序键已随原型定稿移除)。</summary>
    public IReadOnlyList<MusicTrack> SortTracks(IReadOnlyList<MusicTrack> tracks) => tracks;

    /// <summary>页头摘要:近 7 天播放次数与去重曲目数(M105 数据面首用;没播过为空)。</summary>
    public string Summary
    {
        get
        {
            var plays = _library.CountPlays(7);
            return plays == 0 ? string.Empty : Tr.F(Lang.Summary.RecentSummaryFormat, plays, TrackCount);
        }
    }

    private int _trackCount;

    /// <summary>摘要里的去重曲目数(装完曲目行后回填)。</summary>
    public int TrackCount
    {
        get => _trackCount;
        private set
        {
            if (SetProperty(ref _trackCount, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    /// <summary>装最近播放:按当前排序档填本页的曲目行。</summary>
    public void Load(string category)
    {
        Tracks.Fill(SortTracks(_library.RecentlyPlayed(HistoryLimit)));
        TrackCount = Tracks.Rows.Count;
        _eventBus.Publish(new MusicStatusEvent(
            Tr.F(Lang.Status.ListFormat, Tr.R(Lang.Category.RecentlyPlayed), TrackCount), notify: false));
    }

}
