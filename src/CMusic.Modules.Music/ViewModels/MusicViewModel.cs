using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels;

/// <summary>
/// 音乐模块门面:组合各页面子模块并对外露出;订阅它们发到总线的事件并编排——
/// 起播(记播放历史 → 交给播放中心)、换页、重载、插播。
/// 自己不装任何一页的数据:页面装载是各子模块的 <see cref="IMusicPage" /> 策略。
/// </summary>
public sealed partial class MusicViewModel : ObservableObject, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly MusicLibraryRoot _root;
    private readonly NowPlayingViewModel _nowPlaying;
    private readonly IEventBus _eventBus;
    private readonly IReadOnlyList<IMusicPage> _pages;
    private readonly EventBusSubscriptions _subscriptions;

    public MusicViewModel(
        ITrackLibrary library,
        MusicLibraryRoot root,
        NowPlayingViewModel nowPlaying,
        IEventBus eventBus,
        MusicPageState page,
        MusicHomeViewModel home,
        MusicLibraryViewModel libraryPage,
        MusicFavoritesViewModel favorites,
        MusicSearchViewModel search,
        MusicRadioViewModel radio,
        MusicSourceListViewModel sourceList,
        MusicPlaylistViewModel playlists,
        MusicRecentViewModel recent,
        MusicDetailViewModel detail,
        IEnumerable<IMusicPage> pages)
    {
        _library = library;
        _root = root;
        _nowPlaying = nowPlaying;
        _eventBus = eventBus;
        _pages = pages.ToList();
        Page = page;
        Home = home;
        Library = libraryPage;
        Favorites = favorites;
        Search = search;
        Radio = radio;
        SourceList = sourceList;
        Playlists = playlists;
        Recent = recent;
        Detail = detail;

        Page.PropertyChanged += OnPageChanged;
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<MusicPlayRequestedEvent>(OnPlayRequested);
        _subscriptions.Add<MusicStatusEvent>(e => Post(e.Text, e.Notify));
        _subscriptions.Add<MusicNavigationRequestedEvent>(e => Page.Category = e.Category);
        _subscriptions.Add<MusicOpenSearchSourceEvent>(OnOpenSearchSource);
        _subscriptions.Add<MusicInsertNextRequestedEvent>(e => _nowPlaying.InsertNext(e.Item));
        _subscriptions.Add<MusicSourcesChangedEvent>(e => Reload());
        _subscriptions.Add<MusicReloadRequestedEvent>(e => Reload());
    }

    /// <summary>解除总线订阅与页面状态订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose()
    {
        _subscriptions.Dispose();
        Page.PropertyChanged -= OnPageChanged;
    }

    // —— 组成(视图按页绑定;宿主经门面取子模块)——

    /// <summary>页面分类状态(在哪个页面、哪些视图可见、详情往哪返回)。</summary>
    public MusicPageState Page { get; }

    /// <summary>音乐馆(首页)。</summary>
    public MusicHomeViewModel Home { get; }

    /// <summary>本地曲库页(歌曲/专辑/歌手/最常听;含整库重扫)。</summary>
    public MusicLibraryViewModel Library { get; }

    /// <summary>我的收藏页。</summary>
    public MusicFavoritesViewModel Favorites { get; }

    /// <summary>在线搜歌页。</summary>
    public MusicSearchViewModel Search { get; }

    /// <summary>在线电台页。</summary>
    public MusicRadioViewModel Radio { get; }

    /// <summary>音乐源清单(增删/拉取/探测/状态;设置页与电台页共用)。</summary>
    public MusicSourceListViewModel SourceList { get; }

    /// <summary>歌单数据。</summary>
    public MusicPlaylistViewModel Playlists { get; }

    /// <summary>最近播放页(排序/摘要/明细)。</summary>
    public MusicRecentViewModel Recent { get; }

    /// <summary>专辑 / 歌手 / 歌单详情。</summary>
    public MusicDetailViewModel Detail { get; }

    /// <summary>当前分类(稳定键):宿主与视图的换页入口。</summary>
    public string Category
    {
        get => Page.Category;
        set => Page.Category = value;
    }

    /// <summary>音乐根目录(设置页展示)。</summary>
    public string MusicRoot => _root.Folder;

    /// <summary>设置页「本地音乐扫描」副行:「路径 · N 首 · 占用」。</summary>
    public string LibraryScanSummary => Library.Stats.Summary(_root.Folder);

    /// <summary>
    /// 侧栏状态行。装载信息只写这里;动作反馈另发 <see cref="MusicToastEvent" /> 给宿主弹 toast。
    /// </summary>
    [ObservableProperty]
    public partial string StatusLine { get; private set; } = Tr.R(Lang.Status.Initial);

    /// <summary>按当前分类重载:离开详情先清头图卡,再让认领这一分类的页面装载。</summary>
    public void Reload()
    {
        void Run()
        {
            var category = Page.Category;
            if (!Page.IsDetailPage)
            {
                Detail.ClearHeader();
            }

            foreach (var page in _pages.Where(p => p.Matches(category)))
            {
                page.Load(category);
            }
        }

        // 自动重扫等链路可能在后台线程发布重载事件:集合变更必须回到 Avalonia UI 线程,
        // 否则 ItemsControl 会出现重复实化/视觉树错乱(用户实测空库扫描后快速卡双排)。
        // 纯单测(Music.Tests)没有 Avalonia 运行时(Application.Current 为 null,UIThread 也不可用):
        // 就地执行保持 VM 可测性;真应用里后台线程投递回 UI 线程。
        if (Avalonia.Application.Current is null)
        {
            Run();
        }
        else if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Run();
        }
        else
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(Run);
        }
    }

    /// <summary>语言切换:重译分类名,重载当前页(各页重装时自带重译芯片与说明行)。</summary>
    public void RefreshLocalized()
    {
        Page.RefreshNames();
        Reload();
    }

    /// <summary>
    /// 进某个源的范围(侧栏源项 / 分组直达):搜歌源落搜歌页并切到它的来源范围,站点源落电台页选中该源。
    /// </summary>
    public void OpenSource(long sourceId)
    {
        var source = SourceList.All.FirstOrDefault(s => s.Id == sourceId);
        if (source is null)
        {
            return;
        }

        if (MusicSourceKinds.IsSearchKind(source.Kind))
        {
            OnOpenSearchSource(new MusicOpenSearchSourceEvent(sourceId));
        }
        else
        {
            Page.Category = MusicPageState.Radio;
            Radio.OpenSourceById(sourceId);
        }
    }

    // —— 总线编排 ——

    private void OnPlayRequested(MusicPlayRequestedEvent e)
    {
        if (e.BumpPath is { } path)
        {
            _library.RecordPlay(path); // 播放历史 / 最近播放 / 最常听的唯一数据源
        }

        _ = _nowPlaying.PlayQueueAsync(e.Items, e.StartIndex);
        Post(e.StatusText, notify: true);
    }

    private void OnOpenSearchSource(MusicOpenSearchSourceEvent e)
    {
        Page.Category = MusicPageState.Search;
        _ = Search.SelectSearchScopeAsync(e.SourceId.ToString());
    }

    /// <summary>状态落侧栏状态行;动作反馈再发一条 toast 事件给宿主(原型:toast 与状态行同步)。</summary>
    private void Post(string text, bool notify)
    {
        StatusLine = text;
        if (notify)
        {
            _eventBus.Publish(new MusicToastEvent(text));
        }
    }

    private void OnPageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicPageState.Category))
        {
            OnPropertyChanged(nameof(Category));
            // 切页即收起展开的播放中心:它是盖在内容区上的一页(原型 showView 切走即失活)。
            // 不收起的话侧栏/设置返回的导航都发生在被盖住的图层里,用户看到的就是「点了没反应」。
            _nowPlaying.IsExpanded = false;
            Reload();
        }
    }
}
