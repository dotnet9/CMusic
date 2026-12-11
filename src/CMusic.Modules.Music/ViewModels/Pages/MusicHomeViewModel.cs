using System.Collections.ObjectModel;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 音乐馆(首页):Hero(精选唱盘 + 随机播放/搜索)、为你精选专辑、最近在听。
/// 只认数据库与一个共用的曲库统计;起播与换页发总线事件,由门面编排。
/// 「最近在听」的曲目列表是本页自己拥有的子对象(随本页一起销毁、解除订阅)。
/// </summary>
public sealed partial class MusicHomeViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly MusicLibraryRoot _root;
    private readonly IEventBus _eventBus;
    private readonly IMusicSearch _search;
    private readonly MusicSearchViewModel _searchVm;

    public MusicHomeViewModel(ITrackLibrary library, MusicLibraryRoot root, MusicLibraryStats stats,
        IMusicCardActions cards, IEventBus eventBus, Func<MusicTrackListViewModel> trackLists,
        IMusicSearch search, MusicSearchViewModel searchVm)
    {
        _library = library;
        _root = root;
        Stats = stats;
        Cards = cards;
        Recent = trackLists(); // 与别的页同一份装法:行带 ⋯ 菜单(下一首播放 / 查看专辑 / 查看歌手 / 添加到歌单 / 收藏)
        _eventBus = eventBus;
        _search = search;
        _searchVm = searchVm;
    }

    public void Dispose() => Recent.Dispose();

    public bool Matches(string category) => category == MusicPageState.Home;

    public MusicLibraryStats Stats { get; }

    /// <summary>精选专辑卡点击进详情。</summary>
    public IMusicCardActions Cards { get; }

    /// <summary>「最近在听」的曲目列表(最多 6 首;行的菜单动作与曲库页的行相同)。</summary>
    public MusicTrackListViewModel Recent { get; }

    /// <summary>快速进入四卡(每次装载按当前语言重建)。</summary>
    public ObservableCollection<QuickLink> QuickLinks { get; } = [];

    /// <summary>为你精选(专辑按曲目数降序取前 5;悬停播放键整张入队)。</summary>
    public ObservableCollection<AlbumCardViewModel> Albums { get; } = [];

    private AlbumCardViewModel? _featureAlbum;

    /// <summary>Hero 右侧「EDITOR'S PICK」唱盘专辑(最近在听那首所在的专辑优先;空库 null)。</summary>
    public AlbumCardViewModel? FeatureAlbum
    {
        get => _featureAlbum;
        private set => SetProperty(ref _featureAlbum, value);
    }

    /// <summary>首页空态(整库无曲目)。</summary>
    public bool IsEmpty => Stats.Tracks == 0;

    /// <summary>在线推荐行(本地精选不足时从所选曲库源拉取;复用搜歌行的懒加载封面与在线起播)。</summary>
    public ObservableCollection<SearchResultRowViewModel> OnlineRecs { get; } = [];

    /// <summary>在线推荐装载中(骨架态)。</summary>
    [ObservableProperty]
    public partial bool FetchingRecs { get; private set; }

    /// <summary>本地没有精选、在线推荐也没拿到(无源 / 失败):显示空态提示行(方案 A)。</summary>
    [ObservableProperty]
    public partial bool ShowRecsEmpty { get; private set; }

    /// <summary>在线推荐区显隐:装载中 / 有推荐 / 空态提示 任一为真。</summary>
    public bool ShowRecSection => FetchingRecs || OnlineRecs.Count > 0 || ShowRecsEmpty;

    /// <summary>推荐拉取纪元:换页重进 / 新一轮装载时作废在飞请求。</summary>
    private int _recsEpoch;

    /// <summary>装首页:统计、最近在听、精选专辑、Hero 唱盘;本地精选不足 5 时从所选曲库源拉在线推荐补足。</summary>
    public void Load(string category)
    {
        Stats.Refresh();
        var recent = _library.RecentlyPlayed(6);
        Recent.Fill(recent);
        Albums.Clear();
        foreach (var album in _library.Albums().OrderByDescending(a => a.Tracks).Take(5))
        {
            Albums.Add(AlbumCardViewModel.From(album));
        }

        QuickLinks.Clear();
        foreach (var link in QuickLink.Standard())
        {
            QuickLinks.Add(link);
        }

        var recentKey = recent.Count > 0 ? recent[0].AlbumKey : null;
        FeatureAlbum = Albums.FirstOrDefault(a => a.Key == recentKey) ?? Albums.FirstOrDefault();
        OnPropertyChanged(nameof(IsEmpty));

        _ = FetchOnlineRecsAsync(++_recsEpoch);
    }

    /// <summary>
    /// 在线推荐(用户拍板:方案 A + 从 GD 曲库源获取推荐信息):
    /// 本地精选不足 5 时,按当前曲库源(默认 QQ 音乐)检索默认推荐歌手的歌曲补足;
    /// 失败 / 无源静默回落空态提示行,不弹错误打扰首页。
    /// </summary>
    private async Task FetchOnlineRecsAsync(int epoch)
    {
        if (Albums.Count >= 5)
        {
            OnlineRecs.Clear();
            ShowRecsEmpty = false;
            OnPropertyChanged(nameof(ShowRecSection));
            return; // 本地精选足够:不拉在线
        }

        var gdRow = _search.SearchSources().FirstOrDefault(s => s.Kind == MusicSourceKinds.GdMusic);
        if (gdRow is null)
        {
            ShowRecsEmpty = Albums.Count == 0;
            OnPropertyChanged(nameof(ShowRecSection));
            return; // 没配 GD 源:只有空态提示
        }

        FetchingRecs = true;
        OnPropertyChanged(nameof(ShowRecSection));
        try
        {
            var outcome = await _search.SearchAsync(
                RecommendArtistChips.DefaultArtist, gdRow.Id.ToString(), _searchVm.GdSource);
            if (epoch != _recsEpoch)
            {
                return; // 期间换页 / 重载:在飞结果作废
            }

            void PlayRec(SearchResultRowViewModel row)
            {
                var index = OnlineRecs.IndexOf(row);
                _eventBus.Publish(new MusicPlayRequestedEvent(
                    OnlineRecs.Select(r => r.Item).ToList(), index,
                    Tr.F(Lang.Status.PlayingFormat, row.Title, row.Artist)));
            }

            var rows = SearchResultRows.Build(outcome, _root, PlayRec, queueNext: null, library: null)
                .Where(r => r.Online is not null).ToList(); // 只留在线行(该范围没有本地命中)
            OnlineRecs.Clear();
            foreach (var row in rows)
            {
                OnlineRecs.Add(row);
            }

            ShowRecsEmpty = OnlineRecs.Count == 0;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or MusicSourceException or TaskCanceledException)
        {
            if (epoch != _recsEpoch)
            {
                return;
            }

            OnlineRecs.Clear();
            ShowRecsEmpty = Albums.Count == 0; // 在线拿不到:回落方案 A 空态提示
        }
        finally
        {
            if (epoch == _recsEpoch)
            {
                FetchingRecs = false;
                OnPropertyChanged(nameof(ShowRecSection));
            }
        }
    }

    /// <summary>整库随机播放(Hero 主键):全部曲目洗牌入队从头起播,随机一首计一次播放。</summary>
    [RelayCommand]
    private void ShuffleAll() => ShuffleAllAsync();

    /// <summary>整库随机的异步主体(Hero 键经命令走这里;--resume 回落等宿主路径直接 await 同一实现)。</summary>
    public Task ShuffleAllAsync()
    {
        var tracks = _library.All();
        if (tracks.Count == 0)
        {
            return Task.CompletedTask;
        }

        var items = MusicQueueItems.FromTracks(_root, tracks).ToList();
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = Random.Shared.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }

        _eventBus.Publish(new MusicPlayRequestedEvent(items, 0,
            Tr.R(Lang.Home.ShuffleStarted), tracks[Random.Shared.Next(tracks.Count)].FilePath));
        return Task.CompletedTask;
    }

    /// <summary>
    /// 空库空态的「选择音乐文件夹」(M170):侧栏精简后壳里没有开库入口(欢迎窗只在从未开库时出现),
    /// 空态是唯一的功能性指路——模块只发意图,选目录与开库由宿主壳视图接(ShellNavigation.ChooseLibraryAsync)。
    /// </summary>
    [RelayCommand]
    private void ChooseFolder() => _eventBus.Publish(new MusicOpenLibraryRequestedEvent());

    /// <summary>精选专辑悬停播放:整张入队。</summary>
    [RelayCommand]
    private void PlayAlbum(AlbumCardViewModel? album)
    {
        if (album is not null && _library.InAlbum(album.Key) is { Count: > 0 } tracks)
        {
            _eventBus.Publish(new MusicPlayRequestedEvent(MusicQueueItems.FromTracks(_root, tracks), 0,
                Tr.F(Lang.Status.PlayingFormat, album.Album, album.Artist), tracks[0].FilePath));
        }
    }

    /// <summary>Hero「⌕ 搜索音乐」:进在线搜歌页。</summary>
    [RelayCommand]
    private void SearchMusic() => Navigate(MusicPageState.Search);

    /// <summary>快速进入卡片 / 「查看全部」:按稳定键换页。</summary>
    [RelayCommand]
    private void Navigate(string? key)
    {
        if (key is not null)
        {
            _eventBus.Publish(new MusicNavigationRequestedEvent(key));
        }
    }
}
