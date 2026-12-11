using System.Collections.ObjectModel;
using CMusic.Infrastructure.Messaging;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using CMusic.Modules.Music.ViewModels.Pages.Search.Ai;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 在线搜歌页(原型 searchView):顶栏搜索框是唯一入口——输入即过滤当前结果,回车落本页真搜;
/// 本地曲库与各搜歌源的结果同列,来源芯片切范围,搜索历史与推荐歌手给入口;骨架/空态/错误态三态。
/// 检索本身在应用层(<see cref="IMusicSearch" />),这里只管页面状态与编排:
/// 播放、插播、同步搜索框都发总线事件;本地结果行的专辑/歌手/歌单动作经 <see cref="IMusicLibraryActions" /> 回到库。
/// </summary>
public sealed partial class MusicSearchViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly MusicLibraryRoot _root;
    private readonly IMusicLibraryActions _actions;
    private readonly IMusicSearch _search;
    private readonly IEventBus _eventBus;
    private readonly EventBusSubscriptions _subscriptions;
    private readonly KeywordPlay _keywordPlay;
    private readonly ICatalogSourceMemory _catalogMemory;
    private readonly HashSet<string> _fallbackNotified = []; // 同一所选源的回退提示只发一次,别每词都弹

    public MusicSearchViewModel(MusicLibraryRoot root, IMusicLibraryActions actions, ISearchHistory history,
        IMusicSearch search, IEventBus eventBus, ICatalogSourceMemory catalogMemory)
    {
        _root = root;
        _actions = actions;
        _search = search;
        _eventBus = eventBus;
        _keywordPlay = new KeywordPlay(search, eventBus);
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<NowPlayingChangedEvent>(e => Highlight(e.Item));
        _catalogMemory = catalogMemory;
        History = new SearchHistoryList(history);
        GdSource = catalogMemory.Last() ?? GdMusicSourceCatalog.Default.Id; // 默认=上次成功的源,首装目录默认(空词不触发重搜)
    }

    public bool Matches(string category) => category == MusicPageState.Search;

    /// <summary>进搜歌页装载(来源芯片/历史/推荐;没有任何结果时默认搜首位推荐歌手开屏)。</summary>
    public void Load(string category) => Activate();

    /// <summary>解除总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose() => _subscriptions.Dispose();

    /// <summary>统一搜索结果行(本地曲库在前,其后按源顺序接在线结果;来源列区分)。</summary>
    public ObservableCollection<SearchResultRowViewModel> SearchResults { get; } = [];

    /// <summary>来源芯片与当前范围(全部来源 / 本地曲库 / 各搜歌源)。</summary>
    public SearchScopeChips Sources { get; } = new();

    /// <summary>曲库源选项(GD 聚合十家;标题栏搜索的「曲库源」下拉数据,M157 接 UI)。</summary>
    public static IReadOnlyList<GdMusicSourceCatalog.GdSourceOption> GdSourceOptions => GdMusicSourceCatalog.Options;

    /// <summary>当前曲库源(原型定稿:默认 QQ 音乐):gdmusic 检索/落库歌曲的 source 参数按它走。</summary>
    [ObservableProperty]
    public partial string GdSource { get; set; } = GdMusicSourceCatalog.Default.Id; // 初值在构造器里被记忆覆盖

    /// <summary>回退后把选中静默同步成实际生效的源:不走带词重搜(那次搜索已经完成)。</summary>
    private bool _suppressGdSourceAutoSearch;

    /// <summary>换曲库源:框里有词就按新家重搜(原型:切换后带词即重搜),空词不动;回退同步不重搜。</summary>
    partial void OnGdSourceChanged(string value)
    {
        if (_suppressGdSourceAutoSearch)
        {
            _suppressGdSourceAutoSearch = false;
            return;
        }

        if (SearchQuery.Length > 0)
        {
            _ = RunSearchAsync(SearchQuery);
        }
    }

    /// <summary>搜索历史芯片(库内 app_kv;有命中的搜索记一条)。</summary>
    public SearchHistoryList History { get; }

    /// <summary>推荐歌手芯片(进页默认搜首位歌手开屏;点击换歌手)。</summary>
    public RecommendArtistChips Recommend { get; } = new();

    /// <summary>搜索纪元:每次发起搜索自增;落后纪元的结果直接丢弃(新搜索取代在飞请求,防乱序覆盖)。</summary>
    private int _searchEpoch;

    private bool _isSearching;
    private string _liveFilter = string.Empty;
    private string _searchError = string.Empty;
    private int _failedSourceCount;

    /// <summary>本次实际执行的搜索词(空 = 还没搜过)。</summary>
    [ObservableProperty]
    public partial string SearchQuery { get; private set; } = string.Empty;

    public bool ShowSearchLoading => _isSearching;

    public bool ShowSearchError => _searchError.Length > 0;

    public string SearchError => _searchError;

    /// <summary>还没搜过(进页瞬间;推荐开屏装载前的一小段)。</summary>
    public bool ShowSearchWelcome =>
        !_isSearching && !ShowSearchError && SearchQuery.Length == 0 && SearchResults.Count == 0;

    /// <summary>空态:搜过(或实时过滤后)一行都不剩。</summary>
    public bool ShowSearchEmpty =>
        !_isSearching && !ShowSearchError && !ShowSearchWelcome && VisibleSearchCount == 0;

    public bool HasSearchResults => SearchResults.Count > 0;

    /// <summary>实时过滤后仍可见的行数(空态判据)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSearchEmpty))]
    public partial int VisibleSearchCount { get; private set; }

    /// <summary>部分在线源失败的说明(全部失败走错误态;有成功的源才在这里提示)。</summary>
    public string SearchFailureNote => _failedSourceCount > 0 && !ShowSearchError
        ? Tr.F(Lang.Search.PartialFailureFormat, _failedSourceCount)
        : string.Empty;

    /// <summary>搜索状态一次广播(装载/错误/空态/说明行互相牵连,统一刷新)。</summary>
    private void NotifySearchState()
    {
        OnPropertyChanged(nameof(ShowSearchLoading));
        OnPropertyChanged(nameof(ShowSearchError));
        OnPropertyChanged(nameof(SearchError));
        OnPropertyChanged(nameof(ShowSearchWelcome));
        OnPropertyChanged(nameof(ShowSearchEmpty));
        OnPropertyChanged(nameof(HasSearchResults));
        OnPropertyChanged(nameof(SearchFailureNote));
    }

    // —— 进页装载 ——

    /// <summary>进搜歌页装载:来源芯片/历史芯片/推荐芯片装一次;没有任何结果时默认搜首位推荐歌手开屏。</summary>
    public void Activate()
    {
        RebuildSourceChips();
        History.Refresh();
        Recommend.Build(ApplyRecommendCommand);

        if (SearchResults.Count == 0 && SearchQuery.Length == 0 && !_isSearching)
        {
            _ = RunRecommendAsync(RecommendArtistChips.DefaultArtist);
        }
    }

    /// <summary>语言切换:来源芯片的「全部来源/本地曲库」重译。</summary>
    public void RefreshLocalized() => RebuildSourceChips();

    private void RebuildSourceChips() => Sources.Rebuild(_search.SearchSources(), SelectSearchScopeCommand);

    // —— 搜索 ——

    /// <summary>
    /// 执行统一搜索(应用层:本地库即时命中 + 范围内各源并发检索,失败源带原因返回);
    /// 全部在线源失败落错误态(可重试),部分失败记入说明行。空词等于清空搜索(回历史/推荐开屏态)。
    /// </summary>
    public async Task RunSearchAsync(string query)
    {
        var keyword = query.Trim();
        if (keyword.Length == 0)
        {
            ResetSearch();
            return;
        }

        var epoch = ++_searchEpoch;
        SearchQuery = keyword;
        _searchError = string.Empty;
        _failedSourceCount = 0;
        _isSearching = true;
        _liveFilter = string.Empty;
        // 芯片高亮只认当前词,发起时就落定(结果上屏之前就是定态):搜的正是哪位推荐歌手就点亮谁,手工关键词都不亮;
        // 被新搜索取代的旧结果有纪元兜底,不会再碰芯片。
        Recommend.SelectByKeyword(keyword);
        NotifySearchState();

        var outcome = await _search.SearchAsync(keyword, Sources.Scope, GdSource);
        if (epoch != _searchEpoch)
        {
            return; // 期间又发起了新搜索:本次结果作废。
        }

        _isSearching = false;
        FillSearchResults(outcome);
        _failedSourceCount = outcome.FailedSources;
        if (outcome.AllSourcesFailed)
        {
            _searchError = Tr.F(Lang.Search.FailedFormat, outcome.FirstError);
            Post(Tr.F(Lang.Status.OnlineSearchFailedFormat, outcome.FirstError));
        }
        else
        {
            if (SearchResults.Count > 0 || outcome.RespondedSources > 0)
            {
                History.Record(keyword); // QQ 音乐式搜索历史:有命中(或在线源有应答)记一条。
            }

            Post(Tr.F(Lang.Status.SearchDoneFormat, SearchResults.Count), notify: false);
            SettleGdSource(outcome); // 成功即记「上次成功的源」;上游下架回退时静默跟随实际生效的源并提示一次
        }

        NotifySearchState();
    }

    /// <summary>曲库源成败收尾:GD 源有应答就记住实际生效的源(下次默认用它,首装目录默认);
    /// 结果全部不来自所选曲库源(上游已下架,Provider 回退了网易云)时,选中静默同步成实际生效的源——
    /// 下拉与下次检索不再打死源;提示每所源只发一次,不逐词弹。</summary>
    private void SettleGdSource(SongSearchResult outcome)
    {
        if (GdSource.Length == 0)
        {
            return;
        }

        var gdAnswer = outcome.Online.FirstOrDefault(answer =>
            answer.Source.Kind == MusicSourceKinds.GdMusic && answer.Songs is { Count: > 0 });
        if (gdAnswer?.Songs is not { Count: > 0 } songs)
        {
            return; // GD 源没应答:不动选中、不记成败。
        }

        var effective = songs[0].SourceId; // 歌曲行自带真实来源(回退时 = 网易云)
        if (effective != GdSource)
        {
            if (_fallbackNotified.Add(GdSource))
            {
                Post(Tr.F(Lang.Search.GdSourceFallbackFormat, GdSourceDisplay.TitleOf(GdSource)));
            }

            _suppressGdSourceAutoSearch = true;
            GdSource = effective;
        }

        _catalogMemory.Remember(GdSource); // 成功即落库,下次默认就用它
    }

    /// <summary>清空搜索(顶栏清空后回车):回历史/推荐开屏态,结果与错误一并清掉。</summary>
    public void ResetSearch()
    {
        _searchEpoch++;
        SearchResults.Clear();
        SearchQuery = string.Empty;
        _searchError = string.Empty;
        _failedSourceCount = 0;
        _isSearching = false;
        _liveFilter = string.Empty;
        VisibleSearchCount = 0;
        NotifySearchState();
        Activate();
    }

    /// <summary>输入即过滤(原型 applySearchFilter):只筛当前结果行不发请求;回车才真正搜索。</summary>
    public void ApplySearchFilter(string text)
    {
        _liveFilter = text.Trim();
        var visible = 0;
        foreach (var row in SearchResults)
        {
            row.IsVisible = row.Matches(_liveFilter);
            if (row.IsVisible)
            {
                visible++;
            }
        }

        VisibleSearchCount = visible;
        OnPropertyChanged(nameof(ShowSearchEmpty));
    }

    /// <summary>结果落列表(本地行在前,其后按源顺序接在线行)。</summary>
    private void FillSearchResults(SongSearchResult outcome)
    {
        SearchResults.Clear();
        foreach (var row in SearchResultRows.Build(outcome, _root, PlayFrom, QueueNext, _actions))
        {
            SearchResults.Add(row);
        }

        ApplySearchFilter(_liveFilter);
    }

    // —— 来源范围 / 重试 / 芯片 ——

    /// <summary>来源芯片点击:换范围后用当前搜索词重搜(结果有进程内缓存,换芯片秒回)。</summary>
    public async Task SelectSearchScopeAsync(string? key)
    {
        Sources.Select(key);
        if (SearchQuery.Length > 0)
        {
            await RunSearchAsync(SearchQuery);
        }
    }

    [RelayCommand]
    private Task SelectSearchScope(string? key) => SelectSearchScopeAsync(key);

    /// <summary>错误态「↻ 重试」:按当前搜索词与范围再来一次。</summary>
    [RelayCommand]
    private Task RetrySearch() => RunSearchAsync(SearchQuery);

    /// <summary>搜索历史/推荐芯片点击:同步顶栏输入框(原型行为)并按该词搜索。</summary>
    public async Task SearchKeywordAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return;
        }

        RequestSearchText(keyword);
        await RunSearchAsync(keyword);
    }

    [RelayCommand]
    private Task SearchHistoryChip(string? keyword) =>
        keyword is null ? Task.CompletedTask : SearchKeywordAsync(keyword);

    /// <summary>清空搜索历史(芯片旁的清空键)。</summary>
    [RelayCommand]
    private void ClearSearchHistory()
    {
        History.Clear();
        Post(Tr.R(Lang.Status.HistoryCleared));
    }

    /// <summary>推荐歌手点击:搜该歌手填列表(点播/封面/歌词与搜索结果同管线);同步顶栏输入框。</summary>
    [RelayCommand]
    private Task ApplyRecommend(string? artist) =>
        string.IsNullOrWhiteSpace(artist) ? Task.CompletedTask : RunRecommendAsync(artist, syncSearchBox: true);

    private async Task RunRecommendAsync(string artist, bool syncSearchBox = false)
    {
        if (syncSearchBox)
        {
            RequestSearchText(artist);
        }

        // 高亮不在这里补:RunSearchAsync 发起时就按当前词落定(推荐歌手词即点亮)。
        await RunSearchAsync(artist);
    }

    // —— 行动作 ——

    /// <summary>点播搜索结果行:整结果列入队(该行起播);地址解析与连播由播放中心负责。</summary>
    private void PlayFrom(SearchResultRowViewModel row)
    {
        var index = SearchResults.IndexOf(row);
        if (index < 0)
        {
            return;
        }

        _eventBus.Publish(new MusicPlayRequestedEvent(SearchResults.Select(r => r.Item).ToList(), index,
            Tr.F(Lang.Status.PlayingFormat, row.Title, row.Artist)));
    }

    /// <summary>标题栏联想层真检索(M165-2 拍板:输入防抖后直接查在线源,不走页面状态/历史/骨架):
    /// 范围锁定曲库源所在的 GD 源,选中家随检索走;没有 GD 源就空应答。</summary>
    public async Task<SongSearchResult> SuggestAsync(string keyword)
    {
        var gd = _search.SearchSources().FirstOrDefault(source => source.Kind == MusicSourceKinds.GdMusic);
        return gd is null
            ? new SongSearchResult([], [])
            : await _search.SearchAsync(keyword, gd.Id.ToString(), GdSource);
    }

    /// <summary>联想行工厂(与结果页同一工厂;playFrom 由联想层给:整联想列入队、该行起播)。</summary>
    public IReadOnlyList<SearchResultRowViewModel> BuildSuggestionRows(
        SongSearchResult outcome, Action<SearchResultRowViewModel> playFrom) =>
        SearchResultRows.Build(new SongSearchResult([],
                outcome.Online.Where(answer => answer.Songs is { Count: > 0 }).ToList()),
            _root, playFrom, _ => { }, _actions).ToList();

    /// <summary>搜索行「下一首播放」:插到当前曲目之后,不打断播放。</summary>
    public void QueueNext(SearchResultRowViewModel row)
    {
        _eventBus.Publish(new MusicInsertNextRequestedEvent(row.Item));
        Post(Tr.F(Lang.Status.PlayNextFormat, row.Title));
    }

    /// <summary>请宿主把顶栏搜索框换成指定词(历史/推荐芯片点击,原型同步改输入框内容)。</summary>
    private void RequestSearchText(string text)
    {
        SearchBoxText = text;
        _eventBus.Publish(new MusicSearchTextRequestedEvent(text));
    }

    /// <summary>顶栏搜索框文本:逐字输入即过滤当前结果(原型「输入即过滤」),回车才真正搜索。</summary>
    [ObservableProperty]
    public partial string SearchBoxText { get; set; } = string.Empty;

    partial void OnSearchBoxTextChanged(string value)
    {
        ApplySearchFilter(value);
        OnPropertyChanged(nameof(ShowSearchAssist));
    }

    /// <summary>搜索引导区(历史/推荐)可见 = 顶栏搜索框为空:有词即收起让结果成为重点,清空回到开屏入口(原型 2026-12-05 设计变更,同批对齐)。</summary>
    public bool ShowSearchAssist => SearchBoxText.Trim().Length == 0; // 标题栏框有词即收起推荐区(开屏自动搜不打扰,与 M155 同款语义)

    /// <summary>顶栏搜索框回车:按当前文本真搜(空词 = 清空搜索)。</summary>
    [RelayCommand]
    private Task SubmitSearch() => RunSearchAsync(SearchBoxText);

    /// <summary>连播换歌/手动切歌时点亮当前结果行。</summary>
    public void Highlight(NowPlayingItem? current)
    {
        var currentPath = current is { Kind: NowPlayingKinds.Local } ? current.PlayTarget : null;
        foreach (var row in SearchResults)
        {
            row.IsCurrent = row.IsLocal
                ? currentPath is not null && row.Item.PlayTarget == currentPath
                : current is { Kind: NowPlayingKinds.Online, OnlineRef: { } playing }
                  && row.Item.OnlineRef is { } song
                  && song.SourceId == playing.SourceId && song.SongId == playing.SongId;
        }
    }

    /// <summary>AI play_online_music 工具:按关键词在线搜歌并整列连播(优先当前来源范围);转发给 <see cref="KeywordPlay" />。</summary>
    public Task<string> PlayKeywordAsync(string keyword) => _keywordPlay.PlayAsync(keyword, Sources.Scope);

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
