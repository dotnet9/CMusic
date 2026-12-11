using System.Collections.ObjectModel;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio.Scope;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>
/// 在线电台页:站点墙(按来源范围 / 分组 / 站名过滤)、源芯片、分组芯片。
/// 站点墙怎么筛在领域服务 <see cref="StationWall" />,选了哪个源、按哪个组过滤在 <see cref="RadioScope" />;
/// 这里只管编排:装墙、点播、收藏,以及把它们接起来。
/// 源本身的增删与状态在 <see cref="MusicSourceListViewModel" />;
/// 点播发总线的起播事件;点到搜歌源发换页事件;自己订阅换歌事件点亮当前电台卡。
/// </summary>
public sealed partial class MusicRadioViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly IStationDirectory _directory;
    private readonly MusicSourceListViewModel _sources;
    private readonly IEventBus _eventBus;
    private readonly EventBusSubscriptions _subscriptions;

    public MusicRadioViewModel(IStationDirectory directory, MusicSourceListViewModel sources, IEventBus eventBus)
    {
        _directory = directory;
        _sources = sources;
        _eventBus = eventBus;
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<NowPlayingChangedEvent>(e => Highlight(e.Item));
    }

    public bool Matches(string category) => category == MusicPageState.Radio;

    /// <summary>装站点墙(站清单在库;可达性探测后台自行进行)。</summary>
    public void Load(string category) => _ = ReloadAsync();

    /// <summary>解除总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>源清单(「我的电台源」区绑定它的站点源行;增删/重拉经它)。</summary>
    public MusicSourceListViewModel Sources => _sources;

    /// <summary>浏览范围:选中的站点源 + 分组过滤,连同源芯片行与分组芯片行。</summary>
    public RadioScope Scope { get; } = new();

    /// <summary>电台页站点卡(当前范围 / 分组 / 过滤词下的结果)。</summary>
    public ObservableCollection<MusicStationRowViewModel> Stations { get; } = [];

    // —— 站名过滤(原型 radio-toolbar) ——

    /// <summary>站名/分组过滤词(与顶栏搜索互不相干;逐字过滤,清空恢复全部)。</summary>
    [ObservableProperty]
    public partial string StationFilter { get; set; } = string.Empty;

    partial void OnStationFilterChanged(string value) => _ = ReloadAsync();

    // —— 装载 ——

    /// <summary>按当前范围/分组/过滤词装站点墙,并重装两行芯片。</summary>
    public Task ReloadAsync()
    {
        var allStations = _directory.Stations();
        var sourceNames = _directory.Sources().ToDictionary(s => s.Id, s => s.Name);
        _sources.ReloadRows();
        Scope.Rebind(_sources.StationRows); // 源行对象可能刚被重建替换:先找回选中,再按范围装墙

        Stations.Clear();
        foreach (var station in StationWall.Filter(allStations, Scope.SelectedSourceId, Scope.GroupFilter, StationFilter))
        {
            Stations.Add(StationRow(station, sourceNames.GetValueOrDefault(station.SourceId, string.Empty)));
        }

        // 源芯片行就是电台页的换源入口;分组芯片随选中源。
        Scope.RebuildChips(StationWall.GroupsOf(allStations, Scope.SelectedSourceId),
            SelectSourceChipCommand, ApplyGroupFilterCommand);

        // 「我的电台源」状态行:没探测过的源后台探一次。
        _sources.ProbeUnknown(_sources.StationRows.Select(r => r.Source));
        Post(Tr.F(Lang.Status.RadioFormat, Stations.Count, _sources.StationRows.Count), notify: false);
        return Task.CompletedTask;
    }

    private MusicStationRowViewModel StationRow(MusicStation station, string sourceName)
    {
        var row = new MusicStationRowViewModel(station, r => PlayStation(r.Station), r => ToggleFavorite(r));
        row.SourceName = sourceName;
        return row;
    }

    private void PlayStation(MusicStation station)
    {
        _eventBus.Publish(new MusicPlayRequestedEvent(
            [new NowPlayingItem(station.Name, Kind: NowPlayingKinds.Station, PlayTarget: station.Url)], 0,
            Tr.F(Lang.Status.PlayingFormat, station.Name, station.Group)));
    }

    private bool ToggleFavorite(MusicStationRowViewModel row)
    {
        var now = _directory.SetFavorite(row.Station.Id, !row.Station.Favorite);
        row.Station = row.Station with { Favorite = now };
        row.RefreshFavorite();
        _eventBus.Publish(new StationFavoriteChangedEvent(row.Station.Id, now)); // 侧栏「收藏电台」分区随之增删
        return now;
    }

    /// <summary>侧栏「收藏电台」点击即播。</summary>
    public void PlayStationById(long stationId)
    {
        if (_directory.Stations().FirstOrDefault(st => st.Id == stationId) is { } station)
        {
            PlayStation(station);
        }
    }

    /// <summary>连播换歌/手动切歌时点亮当前电台卡。</summary>
    public void Highlight(NowPlayingItem? current)
    {
        foreach (var row in Stations)
        {
            row.IsCurrent = current is { Kind: NowPlayingKinds.Station }
                && row.Station.Url == current.PlayTarget;
        }
    }

    // —— 换源 / 分组 ——

    /// <summary>源芯片点击:全部来源 = 清选中看聚合;其余按 id 选中该源(组过滤清零)。</summary>
    [RelayCommand]
    private async Task SelectSourceChip(string? key)
    {
        if (string.IsNullOrEmpty(key) || key == RadioScope.AllKey)
        {
            await ClearSourceSelectionAsync();
            return;
        }

        if (long.TryParse(key, out var id))
        {
            Scope.Select(_sources.StationRows.FirstOrDefault(s => s.Source.Id == id));
            await ReloadAsync();
        }
    }

    /// <summary>「我的电台源」行点击:搜歌源 → 请门面转搜歌页;站点源 → 把站点墙范围切到该源(组过滤清零)。</summary>
    [RelayCommand]
    private async Task SelectSourceRow(MusicSourceRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        if (row.IsSearchKind)
        {
            _eventBus.Publish(new MusicOpenSearchSourceEvent(row.Source.Id));
            return;
        }

        Scope.Select(row);
        await ReloadAsync();
    }

    /// <summary>回「全部来源」:清除源选中与分组过滤,站点墙重装为全源聚合。</summary>
    public Task ClearSourceSelectionAsync()
    {
        Scope.Select(null);
        return ReloadAsync();
    }

    /// <summary>
    /// 把站点墙范围切到某源:搜歌源 → 请门面转搜歌页;站点源 → 本页选中该源(组过滤清除)。
    /// 跨页导航由门面负责先切到电台页再调这里。
    /// </summary>
    public void OpenSourceById(long id)
    {
        if (_directory.Sources().FirstOrDefault(s => s.Id == id) is not { } source)
        {
            return;
        }

        if (MusicSourceKinds.IsSearchKind(source.Kind))
        {
            _eventBus.Publish(new MusicOpenSearchSourceEvent(id));
            return;
        }

        Scope.Select(_sources.StationRows.FirstOrDefault(s => s.Source.Id == id));
        _ = ReloadAsync();
    }

    /// <summary>选中站点源 + 按组过滤站点墙(分组直达入口)。</summary>
    public void OpenSourceGroup(long id, string group)
    {
        // 组过滤在选中之后应用:换源会清组过滤,顺序敏感。
        if (Scope.SelectedSourceId != id)
        {
            Scope.Select(_sources.StationRows.FirstOrDefault(s => s.Source.Id == id));
        }

        Scope.FilterByGroup(group);
        _ = ReloadAsync();
    }

    /// <summary>分组芯片点击:按归一化组键过滤站点(空 / "all" = 该源全部)。</summary>
    [RelayCommand]
    private async Task ApplyGroupFilter(string? key)
    {
        Scope.FilterByGroup(key);
        await ReloadAsync();
    }

    /// <summary>「搜索电台」键(过滤已随输入逐字生效,这里只是给习惯点按钮的人一个确认)。</summary>
    [RelayCommand]
    private Task SearchStations() => ReloadAsync();

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
