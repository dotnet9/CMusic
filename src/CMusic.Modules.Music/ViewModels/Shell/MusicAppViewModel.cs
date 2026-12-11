using CMusic.Content.Ai;
using CMusic.Infrastructure.Library;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.ViewModels.Ai.Presenting;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Infrastructure.Playback;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Player.Ai;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Settings;
using CMusic.Modules.Music.ViewModels.Shell.TabBar;
using CMusic.Modules.Music.ViewModels.Toast;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using CMusic.Shell.ViewModels.Ai;
using CMusic.Shell.ViewModels.Ai.Cards;
using System.ComponentModel;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 音乐产品外壳:音乐模块装配;壳层导航与播放管线在 <see cref="ShellViewModel" />。
/// 本地曲目走 PlayFile(带进度),电台流走 PlayLiveTv(直播态,不落进度)。
/// 模块对象图由 <see cref="MusicModuleServices" /> 建(每个打开的音乐库一棵,换库整棵销毁)。
/// </summary>
public partial class MusicAppViewModel : ShellViewModel, IDisposable
{
    /// <summary>助手的模型客户端:产品里缺省真连网,测试注入脚本化应答把对话循环钉成确定性。</summary>
    private readonly LlmClient? _aiClient;
    private readonly EventBusSubscriptions _subscriptions;
    private readonly LibraryAutoRescan _autoRescan;
    private readonly ShellContentState _content = new();
    private ServiceProvider? _musicServices;

    public MusicAppViewModel(
        ShellProduct product,
        ILibrarySessionFactory sessionFactory,
        Func<VideoPlayerSession> playerFactory,
        SettingsStore settings,
        IEventBus eventBus,
        LlmClient? aiClient = null)
        : base(product, sessionFactory, playerFactory, settings)
    {
        _aiClient = aiClient;
        _subscriptions = new EventBusSubscriptions(eventBus);
        // 模块发到总线上的界面事件:侧栏状态行同步最近动作;要提醒的动作另弹 toast(原型:toast 与状态行同步)。
        _subscriptions.Add<MusicStatusEvent>(e => StatusLine = e.Text);
        _subscriptions.Add<MusicToastEvent>(e => ShowToast(e.Text));
        _subscriptions.Add<StationFavoriteChangedEvent>(e => RebuildNavItems()); // 侧栏「收藏电台」分区随收藏增删
        // 曲库目录有变化就静默重扫;曲目数变了补一句来源说明(重扫自带完成状态行)。
        _autoRescan = new LibraryAutoRescan(
            () => MusicModule?.Library is { IsBusy: false },
            async () =>
            {
                var library = MusicModule!.Library;
                var before = library.Tracks.Rows.Count;
                await library.RescanAsync(); // 扫完发重载事件,门面重载当前页。
                return library.Tracks.Rows.Count != before;
            },
            () => StatusLine = $"[自动同步] {StatusLine}");

        // 主区当前视图(面包屑 / 播放页占位 / 底部 Tab 高亮)由 ShellContentState 算,这里只把结果转发成外壳属性通知。
        _content.SetModule(CurrentModule);
        TabBar = new MusicTabBarViewModel(OpenMobileTabAsync);
        _content.Changed += (_, _) =>
        {
            OnPropertyChanged(nameof(ShowPlayerPage));
            OnPropertyChanged(nameof(ShowMusicPage));
            OnPropertyChanged(nameof(Crumb));
            OnPropertyChanged(nameof(ShowCrumb));
            TabBar.Sync(_content.Category, ShowMusicPage, ShowSettings);
            SyncSidebarHighlight();
        };

        // 设置页:外壳级的卡(外观 / 关于)现在就能用;随库的卡开库时再挂上。
        SettingsPage = new MusicSettingsViewModel(this, eventBus);
    }

    /// <summary>内容顶栏面包屑(当前视图名:音乐馆 / 正在播放 / 设置 …)。</summary>
    public string Crumb => _content.Crumb;

    /// <summary>面包屑显隐(原型定稿):内容页与设置页不显示;详情页与播放中心保留。</summary>
    public bool ShowCrumb => ShowPlayerPage
        || (ShowMusicPage && MusicPageState.IsDetailCategory(_content.Category));

    /// <summary>
    /// 外壳版式档位(宽 / 中 / 窄,按窗口宽度分,原型三档媒体查询):侧栏多宽、主区留白多少、AI 浮窗多大贴多高都从它取;
    /// 窗口尺寸由产品壳视图喂进来,这里不管量尺寸。
    /// </summary>
    public ShellLayoutState Layout { get; } = new();

    /// <summary>底部 Tab 条(原型 .mobile-tabs,窄档替代侧栏):五枚、当前哪枚亮着在这里,点了走 <see cref="OpenMobileTabAsync" />。</summary>
    public MusicTabBarViewModel TabBar { get; }

    /// <summary>
    /// 销毁外壳:解除总线订阅、停目录监听、销毁当前库的对象图与设置页。
    /// 产品退出时进程随之结束不必调;测试与换产品的宿主用它收干净。
    /// </summary>
    public void Dispose()
    {
        _subscriptions.Dispose();
        _autoRescan.Dispose();
        _musicServices?.Dispose();
        SettingsPage.Dispose();
    }

    /// <summary>设置页的数据面(原型 #settingsView:各张设置卡 + 「← 返回」)。</summary>
    public MusicSettingsViewModel SettingsPage { get; }

    /// <summary>标题栏居中搜索(原型 .titlebar-search:「电台/音乐」单选 + 搜索框 + 联想层);开库后可用。</summary>
    public TitleSearchViewModel? TitleBarSearch { get; private set; }

    /// <summary>播放页占住内容区(原型 #playerView 是普通视图,与音乐馆等互斥)。</summary>
    public bool ShowPlayerPage => _content.IsPlayerPage;

    /// <summary>音乐页面可见:停在音乐模块,且播放页没占住内容区。</summary>
    public bool ShowMusicPage => ShowMusic && !ShowPlayerPage;

    /// <summary>模块键变化喂给主区视图状态(基类用分部方法占了 CurrentModule 的变化钩子,这里走通知兜底)。</summary>
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(CurrentModule))
        {
            _content.SetModule(CurrentModule);
            OnPropertyChanged(nameof(ShowCrumb)); // 面包屑显隐随模块切换广播(设置页不显示)
        }

        // 壳层建行 / 切模块时按「行 = 当前模块」点亮(通用于三个产品);卡带的行是按页面分的,再按当前页落一次。
        if (e.PropertyName is nameof(CurrentModule) or nameof(NavItems))
        {
            SyncSidebarHighlight();
        }
    }

    /// <summary>侧栏高亮与底部 Tab 同一条规则(原型 .nav button.active 只认当前视图键):当前页对应哪行亮哪行;设置页亮 ⚙ 设置行,播放中心页没有一行亮着。</summary>
    private void SyncSidebarHighlight()
    {
        var action = ShowSettings
            ? MusicSidebarItems.SettingsAction
            : ShowMusicPage ? MusicSidebarItems.CurrentAction(_content.Category) : null;
        foreach (var item in NavItems)
        {
            item.IsSelected = item.Module == action;
        }
    }

    /// <summary>音乐模块(开库后创建)。</summary>
    public MusicViewModel? MusicModule { get; private set; }

    /// <summary>播放中心(开库后创建;常驻播放条/播放页/队列的数据面)。</summary>
    public NowPlayingViewModel? NowPlaying { get; private set; }

    /// <summary>AI 助手模块(开库后创建,工具面 = 音乐)。</summary>
    public override AiViewModel? AiModule { get; set; }

    /// <summary>toast(原型 .toast):动作反馈,窗口底部居中、播放条之上,亮 1.7 秒淡出。</summary>
    public MusicToastViewModel Toast { get; } = new(MusicToastClock.HideLater);

    /// <summary>有人要弹 toast(留给只关心文字的订阅者;界面画的是 <see cref="Toast" />)。</summary>
    public event EventHandler<string>? ToastRequested;

    /// <summary>弹一句 toast,同时写侧栏状态行(原型 toast())。</summary>
    private void ShowToast(string text)
    {
        StatusLine = text;
        Toast.Show(text);
        ToastRequested?.Invoke(this, text);
    }

    /// <summary>产品配置的 AI 欢迎案例(product.json 的 welcomeCases);未配置返回 null 走默认集。</summary>
    public IReadOnlyList<WelcomeCaseViewModel>? ProductWelcomeCases() =>
        Product.WelcomeCases.Count == 0
            ? null
            : Product.WelcomeCases.Select(w => new WelcomeCaseViewModel(
                w.Title, w.Detail, w.Prompt, w.TitleEn, w.DetailEn, w.PromptEn)).ToList();

    public override IReadOnlySet<CMusic.Infrastructure.Intelligence.AiToolModule>? ProductToolModules() =>
        new HashSet<CMusic.Infrastructure.Intelligence.AiToolModule>
        {
            CMusic.Infrastructure.Intelligence.AiToolModule.Music,
        };

    /// <summary>侧栏结构在 <see cref="MusicSidebarItems" />(原型 .sidebar:音乐 / 我的音乐 / 收藏电台)。</summary>
    protected override List<ShellNavItem> BuildNavItems() =>
        MusicSidebarItems.Build(_session?.Music.GetFavoriteStations() ?? []);

    /// <summary>
    /// 侧栏与助手工具共用的动作:cat:{key} 落对应页面;opensearch 进在线搜歌;
    /// source:{id} 进该源资源;allstations 回全部来源;playstation:{id} 即播收藏电台;
    /// removesource:{id} 删源;addsource:{url} 建在线源(默认 m3u,名取 host)。
    /// </summary>
    public override void RunSidebarAction(string action)
    {
        if (action == "shell:settings") // ⚙ 设置行(ShellNavigation 已剥 action: 前缀;原型定稿:标题栏齿轮并入侧栏)
        {
            _ = NavigateToAsync("settings");
            HighlightNavItem(MusicSidebarItems.SettingsAction);
            return;
        }

        if (action.StartsWith("cat:", StringComparison.Ordinal))
        {
            _ = OpenCategoryAsync(action["cat:".Length..]);
            HighlightNavItem(action); // 浏览型动作:模块键不匹配 action:*,选中态显式点名。
            return;
        }

        if (action == "opensearch")
        {
            _ = OpenCategoryAsync(MusicPageState.Search);
            HighlightNavItem(action);
            return;
        }

        if (action.StartsWith("source:", StringComparison.Ordinal)
            && long.TryParse(action["source:".Length..], out var id))
        {
            _ = OpenMusicSourceAsync(id);
            HighlightNavItem($"action:source:{id}"); // 浏览型动作:源节点即选中态。
            return;
        }

        if (action == "allstations")
        {
            _ = OpenAllStationsAsync();
            HighlightNavItem("action:allstations");
            return;
        }

        if (action.StartsWith("playstation:", StringComparison.Ordinal)
            && long.TryParse(action["playstation:".Length..], out var playId))
        {
            MusicModule?.Radio.PlayStationById(playId);
            return;
        }

        if (action.StartsWith("removesource:", StringComparison.Ordinal)
            && long.TryParse(action["removesource:".Length..], out var removeId))
        {
            MusicModule?.SourceList.Remove(removeId);
            return;
        }

        if (action.StartsWith("addsource:", StringComparison.Ordinal))
        {
            _ = MusicModule?.SourceList.AddOnlineSourceAsync(action["addsource:".Length..]);
        }
    }

    /// <summary>一级目的地(cat:*):进音乐模块并切到对应页面。</summary>
    private async Task OpenCategoryAsync(string key)
    {
        try
        {
            await NavigateToAsync("music");
            if (MusicModule is { } music)
            {
                music.Category = key;
            }
        }
        catch (Exception ex)
        {
            StatusLine = Tr.F(MusicLang.Status.SourceOpenFailedFormat, ex.Message);
        }
    }

    /// <summary>回「全部来源」:进电台页并清除源选中(显式落 radio 页,绕开本地曲库复位钩子)。</summary>
    private async Task OpenAllStationsAsync()
    {
        await NavigateToAsync("music");
        if (MusicModule is { } music)
        {
            music.Category = MusicPageState.Radio;
            await music.Radio.ClearSourceSelectionAsync();
        }
    }

    private async Task OpenMusicSourceAsync(long id)
    {
        try
        {
            await NavigateToAsync("music");
            MusicModule?.OpenSource(id);
        }
        catch (Exception ex)
        {
            // 侧栏点击绝不无声失败:任何异常落状态行可见。
            StatusLine = Tr.F(MusicLang.Status.SourceOpenFailedFormat, ex.Message);
        }
    }

    /// <summary>侧栏顶部库卡不显示(源导航走下方列表;换库走「添加本地音乐」)。</summary>
    public override bool ShowLibraryCard => false;

    /// <summary>侧栏顶部库卡:显示「本地曲库」而非完整路径(路径悬停可见)。</summary>
    public override string LibraryCardTitle => Tr.R(MusicLang.Sidebar.LocalMusic);

    public override string LibraryCardIcon => "LibraryBig";

    public override string ChooseLibraryLabel => Tr.R(MusicLang.Sidebar.SwitchFolder);

    /// <summary>模块随库重建:播放中心(宿主拥有)+ 音乐模块对象图(容器拥有)+ AI(工具面 = 音乐)。</summary>
    protected override void ConstructModules()
    {
        var session = _session!;
        // 上一棵对象图整体销毁:总线订阅随之解除(总线持强引用,不销毁会滞留旧库的模块)。
        _musicServices?.Dispose();
        // 播放缓存挂在产品数据目录(cache/music):边播边存的在线歌离线可播,重播不回源
        MusicPlaybackCache.Instance.ConfigureRoot(Path.Combine(_settings.Directory, "cache", "music"));
        NowPlaying = new NowPlayingViewModel(_playerFactory, _settings, session.Playback,
            eventBus: _subscriptions.Bus);
        NowPlaying.AskAiRequested += (_, prompt) => AskAiRequested?.Invoke(prompt);

        _musicServices = MusicModuleServices.Build(
            session.Music, session.PhotoRoot, NowPlaying, _subscriptions.Bus);
        MusicModule = _musicServices.GetRequiredService<MusicViewModel>();

        // 标题栏居中搜索(原型 .titlebar-search):音乐档回车走壳层搜索路由,电台档落电台页并把词填进筛选
        TitleBarSearch = new TitleSearchViewModel(
            MusicModule.Search, MusicModule.Radio, _subscriptions.Bus,
            keyword => RouteSearchAsync(keyword),
            keyword => NavigateToAsync("music").ContinueWith(t =>
            {
                if (MusicModule is { } module)
                {
                    module.Category = MusicPageState.Radio;
                }
            }, TaskScheduler.FromCurrentSynchronizationContext()),
            _musicServices.GetRequiredService<IRadioSearchHistory>());
        OnPropertyChanged(nameof(TitleBarSearch));

        // 当前曲目收藏(M92):收藏读写统一走应用服务(路径归一在服务里)。
        var favorites = _musicServices.GetRequiredService<IMusicFavorites>();
        NowPlaying.ConfigureTrackFavorites(favorites.IsFavorite, favorites.SetAtFullPath);

        var musicRoot = session.PhotoRoot;
        var aiTools = new CMusic.Infrastructure.Intelligence.AiTools(
            session.Store, session.PhotoRoot, progress: session.Playback,
            playFile: PlayFile, music: session.Music,
            playLocalQueue: async query =>
            {
                if (MusicModule is not { } module)
                {
                    return null;
                }

                var hits = session.Music.SearchTracks(query, 30).ToList();
                if (hits.Count == 0)
                {
                    return null; // 曲库没命中:回落旧行为(单曲 playFile/电台站点)。
                }

                var items = hits.Select(t => MusicQueueItems.FromTrack(musicRoot, t)).ToList();
                await NowPlaying!.PlayQueueAsync(items, 0);
                StartedPlaying(hits[0]);
                return $"本地命中 {hits.Count} 首,从「{hits[0].Title}」起播整列连播";
            },
            playExactQueue: async (files, startFile) =>
            {
                // 结果卡上的「播放」:同卡曲目整列入队,从点的那一首起播(与搜歌页点行播放同一套语义)。
                var tracks = files.Select(session.Music.FindTrack).OfType<MusicTrack>().ToList();
                var index = Math.Max(0, tracks.FindIndex(t => t.FilePath == startFile));
                await NowPlaying!.PlayQueueAsync(MusicQueueItems.FromTracks(musicRoot, tracks), index);
                StartedPlaying(tracks[index]);
            },
            searchAndPlayOnline: query => MusicModule is { } module
                ? module.Search.PlayKeywordAsync(query)
                : Task.FromResult("音乐模块未就绪。"),
            queueInfo: () => PlayerQueueTools.QueueInfo(NowPlaying),
            queueNext: () => PlayerQueueTools.SkipNextAsync(NowPlaying),
            queuePrevious: () => PlayerQueueTools.SkipPreviousAsync(NowPlaying));
        _aiTools = aiTools;
        // 助手的卡带化:音乐工具的调用说明(审批卡上的「播放《…」)、只读工具的返回讲成结果卡 + 原型开场白。
        AiModule = new AiViewModel(aiTools, _settings, ProductToolModules(), ProductWelcomeCases(), new AiAssistantOptions
        {
            Client = _aiClient,
            Presenters = [new MusicAiToolPresenter()],
            ResultPresenters = [new MusicAiResultPresenter()],
            ResultActionResolved = ResultActionFeedback,
            WelcomeText = () => Tr.R(MusicLang.Ai.Welcome),
        }, defaultApprovalMode: Product.DefaultAiApproval);
        OnPropertyChanged(nameof(MusicModule));
        OnPropertyChanged(nameof(AiModule));
        OnPropertyChanged(nameof(NowPlaying));
        _content.SetPlayer(NowPlaying);
        _content.SetMusicPage(MusicModule.Page);
    }

    /// <summary>收编 PlayerReady 旧路径(AI 工具播歌/电台直开)进常驻播放条,不再弹模态窗。</summary>
    public Task AdoptPlayerAsync(PlayerViewModel player) =>
        NowPlaying?.AdoptAsync(player) ?? Task.CompletedTask;

    /// <summary>播放页「问问 AI」转发器(M96):宿主(ProductShellView)挂接,模块重建随 NowPlaying 更新。</summary>
    public Action<string>? AskAiRequested { get; set; }

    /// <summary>起播反馈(原型 play():toast「正在播放:歌名」,并写状态行)。</summary>
    private void StartedPlaying(MusicTrack track) =>
        ShowToast(Tr.F(MusicLang.Status.PlayingFormat, track.Title, track.Artist));

    /// <summary>结果卡上的动作被拍板(原型 requestPlay:批准即播,播放自己会弹「正在播放」;拒绝弹「已拒绝播放请求」)。</summary>
    private void ResultActionFeedback(AiResultAction action, bool approved)
    {
        if (!approved)
        {
            ShowToast(Tr.R(MusicLang.Ai.PlayRejected));
        }
    }

    /// <summary>侧栏「本地曲库」:进音乐模块并复位默认歌曲 Tab(否则在其他页面点它无反应)。</summary>
    protected override Task OnNavigateModuleAsync(string module)
    {
        if (module == "music" && MusicModule is { } music)
        {
            music.Category = MusicPageState.Library;
            // 分类未变时上面的赋值不会触发门面的收起,这里兜底再收一次(播放中心是盖在内容区上的一页)
            if (NowPlaying is { } player)
            {
                player.IsExpanded = false;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>手机 / 平板平台(没有侧栏可用):版式恒按窄档。桌面窄窗同样落窄档,由 <see cref="Layout" /> 按宽度算。</summary>
    public bool IsMobileShell => CMusic.Shell.Views.AppDialogs.IsMobile;

    /// <summary>
    /// 宿主请求启动续播(<c>--resume</c> 命令行开关):开库装回队列快照后直接从游标起播,
    /// 验证/演示用;平时不带开关仍是「装回不自动播」(M110)。
    /// </summary>
    public bool RequestStartupResume { get; set; }

    /// <summary>标题栏齿轮 / 旧移动端 Tab 的入口(参数是模块键:settings / music …)。</summary>
    [RelayCommand]
    private Task SelectTab(string? module) => NavigateToAsync(module ?? "music");

    /// <summary>底部 Tab 的路由:设置进设置页;其余先回音乐模块再落对应分类(与侧栏同一套导航管线)。</summary>
    private async Task OpenMobileTabAsync(string key)
    {
        await NavigateToAsync(key == MusicMobileTabs.Settings ? "settings" : "music");
        if (MusicMobileTabs.CategoryOf(key) is { } category && MusicModule is { } music)
        {
            music.Category = category;
        }
    }

    /// <summary>顶栏搜索回车:落在线搜歌页并真搜(空词 = 清空搜索)。</summary>
    public override async Task RouteSearchAsync(string query)
    {
        await NavigateToAsync("music");
        if (MusicModule is { } music)
        {
            music.Category = MusicPageState.Search;
            await music.Search.RunSearchAsync(query);
        }
    }

    /// <summary>开库首扫:自动扫一遍曲库 + 出厂电台源逐条确保(按「新开」对待:缺了就补,清单升级随包触达存量安装)。</summary>
    protected override async Task OnLibraryOpenedAsync()
    {
        if (MusicModule is { } music)
        {
            await music.Library.RescanAsync();
            music.Reload(); // 根目录缺失时重扫会直接返回,当前页仍要装载一次。
            await SeedBuiltinRadioAsync(music.SourceList);
        }

        if (RequestStartupResume && NowPlaying is { } nowPlaying)
        {
            // --resume 启动开关:装回快照直接从游标起播。整队不可播(空快照 / 全是在线曲且源起播全失败,
            // 如 GD 上游宕机)时回落整库随机一首——验证/演示场景保证「启动即有声」。
            if (!await nowPlaying.ResumeSnapshotAsync() || !nowPlaying.HasSession)
            {
                if (MusicModule is { } module)
                {
                    await module.Home.ShuffleAllAsync();
                }
            }
        }
        else
        {
            NowPlaying?.RestoreQueueSnapshot(); // 退出队列恢复(M110;装回不自动播)
        }

        if (_session is { } session && !string.IsNullOrWhiteSpace(session.PhotoRoot))
        {
            _autoRescan.Start(session.PhotoRoot);
        }
    }

    /// <summary>内置电台源逐条确保在场;播种失败不阻塞开库,缺的源下次开库重试。</summary>
    private async Task SeedBuiltinRadioAsync(MusicSourceListViewModel sources)
    {
        try
        {
            // 语言感知清单:radio-browser 等条目按界面语言取 nameByLang/urlByLang(中文界面播中文台)。
            await BuiltinRadioSeeder.SeedAsync(sources, Product.DataRoot, IsChineseLanguage ? "zh" : "en");
        }
        catch (Exception)
        {
            // 播种失败不阻塞开库;缺的源下次开库逐条重试(判据是逐条在场)。
        }
    }

    /// <summary>侧栏「重新扫描」:扫完由重载事件带动当前页刷新。</summary>
    public override async Task RescanAsync()
    {
        if (MusicModule is { } music)
        {
            await music.Library.RescanAsync();
        }
        else
        {
            await base.RescanAsync();
        }
    }

    /// <summary>语言切换:重译模块内文案并重载当前页。</summary>
    protected override async Task OnLanguageChanged()
    {
        await base.OnLanguageChanged();
        AiModule?.WelcomeCasesApplyLanguage(IsChineseLanguage);
        MusicModule?.RefreshLocalized();
        TitleBarSearch?.RefreshLocalized();
        _content.RefreshLanguage();
        TabBar.RefreshNames();
    }
}
