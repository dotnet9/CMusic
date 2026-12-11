using System.Collections.ObjectModel;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.Domain.Playback;
using CMusic.Modules.Music.Infrastructure.Playback;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player.Favorites;
using CMusic.Modules.Music.ViewModels.Player.Playback;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Player;

/// <summary>
/// 音乐播放中心(常驻播放形态):队列 + 三播放模式 + 自动连播。本类只做编排——
/// 顺序算法在 <see cref="PlaySequence" />(领域),设置 / 队列快照各有存取,会话生命周期在 <see cref="PlaybackSessionHost" />,
/// 打开条目 / 在线补全 / 封面 / 桌面歌词 / 当前曲目收藏各自成类;给 AI 工具用的数据面在 <see cref="Ai.PlayerQueueTools" />。
/// 每条目一个 <see cref="PlayerViewModel" /> 会话;本地曲目带续播与进度落盘,在线歌走点播,电台保持直播态。
/// </summary>
public partial class NowPlayingViewModel : ObservableObject
{
    private readonly SettingsStore _settingsStore;
    private readonly IPlaybackSettingsStore _settings;
    private readonly QueueSnapshotStore _snapshots;
    private readonly NowPlayingItemOpener _opener;
    private readonly PlaySequence _sequence;
    private readonly CoverLoader _covers;
    private readonly PlaybackSessionHost _host;
    private readonly IEventBus _eventBus;

    private int _consecutiveFailures;
    private int _playRequestId;
    private int _coverRequest;
    private int _eqPreset; // 音效预置(M104;随设置持久化,换歌恢复)

    /// <param name="opener">测试 / 自定义打开器:会话由外部构造,尾部(歌词 / 音量 / 连播挂接 / 起播)照常生效。</param>
    /// <param name="eventBus">换歌事件发到哪条总线(缺省全局进程内总线;宿主与测试传入自己那条)。</param>
    public NowPlayingViewModel(Func<VideoPlayerSession> playerFactory, SettingsStore settings,
        PlaybackProgressStore playback,
        Func<NowPlayingItem, Uri, bool, Task<PlayerViewModel>>? opener = null, Random? random = null,
        IEventBus? eventBus = null)
    {
        _settingsStore = settings;
        _settings = new PlaybackSettingsStore(settings);
        _snapshots = new QueueSnapshotStore(settings);
        _opener = new NowPlayingItemOpener(playerFactory, playback, opener);
        _sequence = new PlaySequence(random);
        _covers = new CoverLoader();
        _host = new PlaybackSessionHost(Tick, preset => SaveSettings(preset));
        _eventBus = eventBus ?? InProcessEventBus.Instance;

        // 先读回音效预置再碰播放模式:模式一落值就会存一次设置,别拿缺省值把存档冲掉。
        var saved = _settings.Load();
        _eqPreset = saved.EqualizerPreset;
        Mode = saved.Mode;
        Volume = saved.Volume;
        ShowDeskLyrics = saved.DeskLyricsEnabled;
        DeskLyricsFontSize = saved.DeskLyricsFontSize;
        DeskLyricsLocked = saved.DeskLyricsLocked;
    }

    /// <summary>播放队列(顺序 = 播放顺序;随机模式下由洗牌序列决定游标)。</summary>
    public ObservableCollection<QueueRowViewModel> Queue { get; } = [];

    /// <summary>队列页签头计数(原型 #queueCount):「N 首 · 第 x 位」;空队列留空。</summary>
    public string QueueCountLabel =>
        Queue.Count == 0 ? string.Empty
        : Tr.F(Lang.Player.QueueCountFormat, Queue.Count, CurrentIndex + 1);

    /// <summary>当前会话(进度/歌词/暂停等全部能力面;UI 直接绑定,换歌时整体替换)。</summary>
    [ObservableProperty]
    public partial PlayerViewModel? Session { get; private set; }

    /// <summary>当前曲目正在解析/打开音源;旧会话已解绑,界面可展示准备状态。</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>播放页展开态(点底部条「播放中心」向上展开;任何页面导航自动收起)。</summary>
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    /// <summary>播放页当前 Tab:lyrics 歌词 / queue 播放队列(原型 player-tabs 二选一,不同屏)。</summary>
    public const string TabLyrics = "lyrics";
    public const string TabQueue = "queue";

    [ObservableProperty]
    public partial string PlayerTab { get; set; } = TabLyrics;

    public bool IsLyricsTab => PlayerTab == TabLyrics;
    public bool IsQueueTab => PlayerTab == TabQueue;

    partial void OnPlayerTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsLyricsTab));
        OnPropertyChanged(nameof(IsQueueTab));
    }

    /// <summary>当前条目的专辑名(副行「歌手 · 专辑」;没有专辑只显歌手)。</summary>
    public string CurrentAlbum => CurrentItem?.Album is { Length: > 0 } album && album != "未知专辑"
        ? album
        : string.Empty;

    /// <summary>副行文案:「歌手 · 专辑」。</summary>
    public string CurrentSubline =>
        CurrentAlbum.Length > 0 ? $"{CurrentItem?.Artist} · {CurrentAlbum}" : CurrentItem?.Artist ?? string.Empty;

    /// <summary>桌面歌词开关(持久化;悬浮窗由产品宿主按此开关挂/摘)。</summary>
    [ObservableProperty]
    public partial bool ShowDeskLyrics { get; set; }

    /// <summary>桌面歌词主行字号(持久化;设置页三档 14/17/22,M99)。</summary>
    [ObservableProperty]
    public partial double DeskLyricsFontSize { get; set; }

    /// <summary>桌面歌词锁定(M112:悬浮窗点击穿透,防误拖;持久化;悬浮窗按此挂/摘)。</summary>
    [ObservableProperty]
    public partial bool DeskLyricsLocked { get; set; }

    /// <summary>桌面歌词两行文本(跟随当前会话的歌词推进)。</summary>
    public DeskLyricsFeed DeskLyrics { get; } = new();

    /// <summary>当前曲目收藏(播放条与播放页两处收藏键共用的状态)。</summary>
    public CurrentTrackFavorite Favorite { get; } = new();

    /// <summary>队列当前位置(无 -1)。</summary>
    [ObservableProperty]
    public partial int CurrentIndex { get; private set; } = -1;

    /// <summary>播放模式(持久化)。</summary>
    [ObservableProperty]
    public partial MusicPlayMode Mode { get; set; }

    /// <summary>音量 0~1(写穿当前会话并持久化;会话替换时自动带过去)。</summary>
    [ObservableProperty]
    public partial double Volume { get; set; } = 1.0;

    /// <summary>音量百分比 0~100(滑条展示形态;读写都换算到 0~1 的 Volume)。</summary>
    public double VolumePercent
    {
        get => Math.Round(Volume * 100);
        set => Volume = Math.Clamp(value / 100.0, 0.0, 1.0);
    }

    /// <summary>播放中心状态提示(连播失败等;播放页展示)。</summary>
    [ObservableProperty]
    public partial string Hint { get; set; } = string.Empty;

    /// <summary>宿主接线当前曲目收藏读写。</summary>
    public void ConfigureTrackFavorites(Func<string, bool> getter, Action<string, bool> setter) =>
        Favorite.Configure(getter, setter);

    /// <summary>切换当前曲目收藏;结果落状态提示。</summary>
    [RelayCommand]
    private void ToggleCurrentFavorite() => Hint = Favorite.Toggle();

    /// <summary>播放页「问问 AI」:模块抛当前曲目上下文,宿主接壳层浮窗(模块不经 Shell 引用,M96)。</summary>
    public event EventHandler<string>? AskAiRequested;

    /// <summary>预填草稿并请求打开 AI 浮窗(草稿模式不自动发送,用户可改)。</summary>
    [RelayCommand]
    private void AskAi()
    {
        var prompt = CurrentItem is { } item
            ? $"正在播放《{item.Title}》 - {item.Artist},"
            : string.Empty;
        AskAiRequested?.Invoke(this, prompt);
    }

    // —— 队列快照(M110):退出保存,重开装回不自动播 ——

    /// <summary>存队列快照(关窗时调用;当前曲目位置一并记)。</summary>
    public void SaveQueueSnapshot() => _snapshots.Save(CurrentIndex, Queue.Select(r => r.Item));

    /// <summary>恢复队列快照(开库调用;装队列不自动播,点队列条目/播放键即续)。失败返回 false 不扰启动。</summary>
    public bool RestoreQueueSnapshot()
    {
        var snapshot = _snapshots.Load();
        if (snapshot is null)
        {
            return false;
        }

        Queue.Clear();
        foreach (var item in snapshot.Items)
        {
            Queue.Add(new QueueRowViewModel(item, RemoveRow, MoveRow));
        }

        CurrentIndex = Math.Clamp(snapshot.Index, 0, Queue.Count - 1);
        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
        Hint = Tr.R(Lang.Player.QueueRestoredHint);
        // 没有会话也让播放条有封面可显(恢复的是「上次听到哪」,不是在播)。
        if (CurrentItem is { } restored)
        {
            _ = LoadCoverAsync(restored, CurrentIndex);
        }

        return true;
    }

    /// <summary>
    /// 恢复队列快照并从游标起播(<c>--resume</c> 启动开关用):装载与 <see cref="RestoreQueueSnapshot"/> 同一套,
    /// 装回成功后直接播游标曲目;无快照或空队列返回 false 不扰启动。
    /// </summary>
    public async Task<bool> ResumeSnapshotAsync()
    {
        if (!RestoreQueueSnapshot() || Queue.Count == 0)
        {
            return false;
        }

        await PlayAtAsync(CurrentIndex);
        return true;
    }

    /// <summary>当前条目封面位图(本地文件/在线 URL;null 回落图标)。</summary>
    [ObservableProperty]
    public partial Avalonia.Media.Imaging.Bitmap? CoverImage { get; private set; }

    public bool HasSession => Session is not null;

    /// <summary>
    /// 播放条在场条件(原型 footer 常驻,M170):有会话在播,或队列已装回(快照恢复后播放条就在场,
    /// 播放键从保存的游标续播——此前只看会话,恢复快照后整条播放条被藏掉,界面毫无变化)。
    /// </summary>
    public bool HasSessionOrQueue => Session is not null || Queue.Count > 0;

    /// <summary>设置存取(悬浮窗位置记忆等旁路读写)。</summary>
    public SettingsStore Settings => _settingsStore;

    /// <summary>当前播放条目(封面/歌名/歌手显示用;无则 null)。</summary>
    public NowPlayingItem? CurrentItem =>
        CurrentIndex >= 0 && CurrentIndex < Queue.Count ? Queue[CurrentIndex].Item : null;

    /// <summary>来源/音质徽标:直播/无损/HQ/标准/本地,取真实参数不硬标。</summary>
    public string QualityBadge => CurrentItem?.Kind switch
    {
        NowPlayingKinds.Station => Tr.R(Lang.Player.QualityLive),
        NowPlayingKinds.Online => QualityFromBr(CurrentItem.OnlineSource?.Br ?? 320),
        _ => Tr.R(Lang.Player.QualityLocal),
    };

    private static string QualityFromBr(int br) => br switch
    {
        >= 999 => Tr.R(Lang.Player.QualityLossless),
        >= 320 => Tr.R(Lang.Player.QualityHq),
        _ => Tr.R(Lang.Player.QualityStandard),
    };

    /// <summary>模式徽标(🔁 列表循环 / 🔂 单曲循环 / 🔀 随机)。</summary>
    public string ModeGlyph => Mode switch
    {
        MusicPlayMode.OneLoop => "🔂",
        MusicPlayMode.Shuffle => "🔀",
        _ => "🔁",
    };

    /// <summary>播放模式三态(Lucide 图标可见性绑定)。</summary>
    public bool IsLoopMode => Mode == MusicPlayMode.Loop;
    public bool IsOneLoopMode => Mode == MusicPlayMode.OneLoop;
    public bool IsShuffleMode => Mode == MusicPlayMode.Shuffle;

    public string ModeTip => Mode switch
    {
        MusicPlayMode.OneLoop => Tr.R(Lang.Player.ModeOneLoop),
        MusicPlayMode.Shuffle => Tr.R(Lang.Player.ModeShuffle),
        _ => Tr.R(Lang.Player.ModeLoop),
    };

    /// <summary>条目数与当前位次同步到队列行(序号 / 「正在播放」标记 / 当前曲目收藏)。</summary>
    private void SyncQueueRows()
    {
        for (var i = 0; i < Queue.Count; i++)
        {
            Queue[i].Number = (i + 1).ToString("00");
            Queue[i].IsCurrent = i == CurrentIndex;
            Queue[i].SetMoveFlags(canMoveUp: i > 0, canMoveDown: i < Queue.Count - 1);
        }

        Favorite.Track = CurrentItem;
        OnPropertyChanged(nameof(CurrentSubline));
        OnPropertyChanged(nameof(QueueCountLabel)); // 页签头计数(原型 #queueCount)随队/游标刷新
        OnPropertyChanged(nameof(HasSessionOrQueue)); // 播放条在场条件随队列装回/清空刷新(M170)
    }

    partial void OnSessionChanged(PlayerViewModel? value)
    {
        OnPropertyChanged(nameof(HasSession));
        OnPropertyChanged(nameof(HasSessionOrQueue));
    }

    partial void OnCurrentIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentItem));
        OnPropertyChanged(nameof(QualityBadge)); // 换歌联动来源/音质徽标。
        OnPropertyChanged(nameof(CurrentAlbum));
        SyncQueueRows();
        PublishNowPlayingChanged();
    }

    /// <summary>经进程内事件总线广播当前播放变化:曲库行高亮、宿主窗口标题跟播各自订阅,互不引用。</summary>
    private void PublishNowPlayingChanged()
    {
        var item = CurrentItem;
        _eventBus.Publish(new NowPlayingChangedEvent(
            item?.Title, item?.Artist, item?.Kind ?? NowPlayingKinds.Local, item));
    }

    partial void OnModeChanged(MusicPlayMode value)
    {
        OnPropertyChanged(nameof(ModeGlyph));
        OnPropertyChanged(nameof(ModeTip));
        OnPropertyChanged(nameof(IsLoopMode));
        OnPropertyChanged(nameof(IsOneLoopMode));
        OnPropertyChanged(nameof(IsShuffleMode));
        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SaveSettings(_eqPreset);
    }

    partial void OnVolumeChanged(double value)
    {
        OnPropertyChanged(nameof(VolumePercent));
        if (Session is { } session)
        {
            session.Volume = value;
            session.IsMuted = value <= 0; // 原型语义:音量改到 0 即静音,离开 0 即解除(滑条与键盘同一规则)
        }

        SaveSettings(_eqPreset);
    }

    partial void OnShowDeskLyricsChanged(bool value) => SaveSettings(_eqPreset);

    partial void OnDeskLyricsFontSizeChanged(double value) => SaveSettings(_eqPreset); // 悬浮窗绑定此属性,字号即时生效

    partial void OnDeskLyricsLockedChanged(bool value) => SaveSettings(_eqPreset); // 悬浮窗订阅此属性切换点击穿透

    private void SaveSettings(int equalizerPreset)
    {
        _eqPreset = equalizerPreset;
        try
        {
            _settings.Save(new PlaybackSettings(
                Mode, Volume, ShowDeskLyrics, DeskLyricsFontSize, DeskLyricsLocked, equalizerPreset));
        }
        catch (Exception)
        {
            // 设置落盘失败不影响播放。
        }
    }

    /// <summary>入队并起播(曲库/在线搜索/电台统一入口;items 由调用方构造)。</summary>
    public async Task PlayQueueAsync(IReadOnlyList<NowPlayingItem> items, int startIndex)
    {
        if (items.Count == 0)
        {
            return;
        }

        Queue.Clear();
        foreach (var item in items)
        {
            Queue.Add(new QueueRowViewModel(item, RemoveRow, MoveRow));
        }

        CurrentIndex = Math.Clamp(startIndex, 0, items.Count - 1);
        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
        PublishNowPlayingChanged(); // 索引可能仍为 0;队列替换后仍需广播新的当前曲目。
        await StartAtAsync(CurrentIndex, resetFailures: true);
    }

    /// <summary>收编 PlayerReady 旧路径(AI 工具/Shell 直播)的会话进常驻条;单条占位,无连播语义。</summary>
    public Task AdoptAsync(PlayerViewModel player)
    {
        Interlocked.Increment(ref _playRequestId); // 外部会话接管后,此前尚未完成的切歌结果必须失效。
        _host.Stop();
        IsLoading = false;
        Queue.Clear();
        Queue.Add(new QueueRowViewModel(
            new NowPlayingItem(player.Title, Kind: NowPlayingKinds.Station,
                PlayTarget: player.Source.ToString()), RemoveRow, MoveRow));
        CurrentIndex = 0;
        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
        _consecutiveFailures = 0;
        Hint = string.Empty;
        PublishNowPlayingChanged(); // 收编时索引可能没变化,显式同步任务栏/曲库高亮。
        SetSession(player);
        return Task.CompletedTask;
    }

    /// <summary>手动下一首(单曲循环也切下一首,它只影响播完自动连播;随机按洗牌序列)。</summary>
    [RelayCommand]
    public Task NextAsync() => StartAtAsync(NextIndex(+1), resetFailures: true);

    /// <summary>手动上一首(队列头循环;随机按洗牌序列回退)。</summary>
    [RelayCommand]
    public Task PreviousAsync() => StartAtAsync(NextIndex(-1), resetFailures: true);

    /// <summary>跳队列指定条目起播(播放页队列点选)。</summary>
    public async Task PlayAtAsync(int index)
    {
        if (index < 0 || index >= Queue.Count)
        {
            return;
        }

        CurrentIndex = index;
        _sequence.SyncTo(index);
        await StartAtAsync(index, resetFailures: true);
    }

    /// <summary>队列行移除回调(按即时索引删;删除当前之前的条目时游标前移)。</summary>
    public void RemoveRow(QueueRowViewModel row) => RemoveAt(Queue.IndexOf(row));

    /// <summary>
    /// 下一首播放(行右键动作):无会话时直接起播;有会话则插到当前曲目之后。
    /// </summary>
    public void InsertNext(NowPlayingItem item)
    {
        if (CurrentIndex < 0 || CurrentIndex >= Queue.Count)
        {
            _ = PlayQueueAsync([item], 0);
            return;
        }

        Queue.Insert(CurrentIndex + 1, new QueueRowViewModel(item, RemoveRow, MoveRow));
        _sequence.Rebuild(Queue.Count, CurrentIndex); // 队列长度变化后随机袋必须重建,否则会退化为顺序循环。
        SyncQueueRows();
    }

    /// <summary>移除队列条目(当前播放条不可移)。</summary>
    public void RemoveAt(int index)
    {
        if (index < 0 || index >= Queue.Count || index == CurrentIndex)
        {
            return;
        }

        Queue.RemoveAt(index);
        if (index < CurrentIndex)
        {
            CurrentIndex--;
        }

        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
    }

    /// <summary>清空队列(原型 queue-head 的「清空」):保留正在播放的条目(队列快照照常可续播),其余全移。</summary>
    [RelayCommand]
    private void ClearQueue()
    {
        if (Queue.Count == 0)
        {
            return;
        }

        var keep = CurrentIndex >= 0 && CurrentIndex < Queue.Count ? Queue[CurrentIndex] : null;
        Queue.Clear();
        if (keep is not null)
        {
            Queue.Add(keep);
            CurrentIndex = 0;
        }

        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
        Hint = Tr.R(Lang.Player.QueueClearedHint);
    }

    /// <summary>队列行上下移动(原型 queue-item 拖动排序的按钮等价):正在播放的行移到哪,游标跟到哪。</summary>
    public void MoveRow(QueueRowViewModel row, int delta) => MoveAt(Queue.IndexOf(row), Queue.IndexOf(row) + delta);

    /// <summary>把 from 位的行移到 to 位(to/from 越界按队列首尾钳制——与原型拖到边缘的落点一致;游标与随机序列随之整理)。</summary>
    public void MoveAt(int from, int to)
    {
        if (Queue.Count == 0)
        {
            return;
        }

        from = Math.Clamp(from, 0, Queue.Count - 1);
        to = Math.Clamp(to, 0, Queue.Count - 1);
        if (from == to)
        {
            return;
        }

        var row = Queue[from];
        Queue.RemoveAt(from);
        Queue.Insert(to, row);
        CurrentIndex = from == CurrentIndex
            ? to
            : from < CurrentIndex && to >= CurrentIndex ? CurrentIndex - 1
            : from > CurrentIndex && to <= CurrentIndex ? CurrentIndex + 1
            : CurrentIndex;
        _sequence.Rebuild(Queue.Count, CurrentIndex);
        SyncQueueRows();
    }

    /// <summary>播放模式循环切换(列表循环 → 单曲循环 → 随机)。</summary>
    [RelayCommand]
    private void CycleMode() => Mode = (MusicPlayMode)(((int)Mode + 1) % 3);

    /// <summary>暂停/继续(转发当前会话);没有会话但队列里有曲目(退出恢复的队列)时,播放键从当前位次续播。</summary>
    [RelayCommand]
    private void Toggle()
    {
        if (Session is { } session)
        {
            session.ToggleCommand.Execute(null);
        }
        else if (CurrentIndex >= 0)
        {
            _ = PlayAtAsync(CurrentIndex);
        }
    }

    /// <summary>播放条「播放中心」键:展开则收起,收起则展开到歌词 Tab。</summary>
    [RelayCommand]
    private void ToggleExpand()
    {
        if (IsExpanded)
        {
            IsExpanded = false;
            return;
        }

        PlayerTab = TabLyrics;
        IsExpanded = true;
    }

    /// <summary>播放条「队列」键:展开播放页并落「播放队列」Tab(原型 #queueButton)。</summary>
    [RelayCommand]
    private void OpenQueue()
    {
        PlayerTab = TabQueue;
        IsExpanded = true;
    }

    [RelayCommand]
    private void ShowLyricsTab() => PlayerTab = TabLyrics;

    [RelayCommand]
    private void ShowQueueTab() => PlayerTab = TabQueue;

    [RelayCommand]
    private void Collapse() => IsExpanded = false;

    /// <summary>静音切换(转发当前会话;静音态随会话,音量值单独持久化)。</summary>
    [RelayCommand]
    private void ToggleMute() => Session?.ToggleMuteCommand.Execute(null);

    /// <summary>
    /// 键盘音量步进(原型 ↑/↓ 全局键,M139 的接法 + 静音联动):
    /// 升档解除静音——音量已到 100 时不再触发 OnVolumeChanged,这里补一次显式解除;
    /// 降档走 Volume 写穿——落到 0 即静音(与滑条同一联动)。
    /// </summary>
    public void NudgeVolume(int deltaPercent)
    {
        if (deltaPercent > 0)
        {
            VolumePercent = Math.Min(100, VolumePercent + deltaPercent);
            if (Session is { } session && session.IsMuted)
            {
                session.IsMuted = false;
            }

            return;
        }

        VolumePercent = Math.Max(0, VolumePercent + deltaPercent);
    }

    /// <summary>桌面歌词开关。</summary>
    [RelayCommand]
    private void ToggleDeskLyrics() => ShowDeskLyrics = !ShowDeskLyrics;

    // —— 起播与会话切换 ——

    /// <summary>按模式算下一个索引(委托给播放顺序;队列空返回 -1)。</summary>
    private int NextIndex(int direction) => _sequence.Next(Mode, Queue.Count, CurrentIndex, direction);

    /// <summary>预览下一首标题(AttachNext 展示用;不推进游标)。</summary>
    private string PeekNextTitle(int direction)
    {
        var index = _sequence.Peek(Mode, Queue.Count, CurrentIndex, direction);
        return index < 0 ? string.Empty : Queue[index].Title;
    }

    /// <summary>起播指定条目:停旧 → 打开 → 挂连播;失败自动跳下一首。</summary>
    private async Task StartAtAsync(int index, bool resetFailures)
    {
        if (index < 0 || index >= Queue.Count) return;

        // 最新切歌请求优先;在线解析慢时不再丢弃用户后续选择。
        var requestId = Interlocked.Increment(ref _playRequestId);
        var row = Queue[index];
        if (resetFailures) _consecutiveFailures = 0;

        CurrentIndex = index;
        OnPropertyChanged(nameof(CurrentItem));
        var item = row.Item;
        _host.Stop();
        Session = null; // 旧会话已停止并释放,不能在解析新曲目期间继续暴露给 UI。
        DeskLyrics.Attach(null);
        CoverImage = null;
        IsLoading = true;

        try
        {
            if (item.OnlineRef is { } song && item.OnlineSource is { } config
                && (item.CoverUrl is null || item.LyricsText is null))
            {
                var enriched = await OnlineItemEnricher.EnrichAsync(item, config, song);
                if (!IsCurrentPlayRequest(requestId, row)) return;
                item = enriched;
                row.Enrich(item);
            }

            var currentIndex = Queue.IndexOf(row);
            if (currentIndex < 0 || requestId != Volatile.Read(ref _playRequestId)) return;
            CurrentIndex = currentIndex;

            var player = await _opener.OpenAsync(
                item, Volume,
                Mode == MusicPlayMode.OneLoop ? item.Title : PeekNextTitle(+1),
                () => Mode == MusicPlayMode.OneLoop
                    ? StartAtAsync(Queue.IndexOf(row), resetFailures: true)
                    : NextAsync());

            if (!IsCurrentPlayRequest(requestId, row))
            {
                player.Session.Stop();
                player.Session.Dispose();
                return;
            }

            currentIndex = Queue.IndexOf(row);
            if (currentIndex < 0)
            {
                player.Session.Stop();
                player.Session.Dispose();
                return;
            }

            CurrentIndex = currentIndex;
            Hint = string.Empty;
            row.IsFailed = false;
            SetSession(player);
            _ = LoadCoverAsync(item, currentIndex);
        }
        catch (Exception ex)
        {
            // 过期请求的失败不污染当前曲目的失败提示、失败计数或自动跳曲。
            if (!IsCurrentPlayRequest(requestId, row)) return;
            HandleFailure(item, ex);
            if (_consecutiveFailures < Queue.Count && Queue.Count > 0)
                await StartAtAsync(NextIndex(+1), resetFailures: false);
        }
        finally
        {
            // 旧请求的 finally 不能提前关闭新请求的加载态。
            if (requestId == Volatile.Read(ref _playRequestId))
            {
                IsLoading = false;
            }
        }
    }

    private bool IsCurrentPlayRequest(int requestId, QueueRowViewModel row) =>
        requestId == Volatile.Read(ref _playRequestId) && Queue.Contains(row);

    /// <summary>单条起播失败:计数与提示(递进由调用方 await 链继续)。</summary>
    private void HandleFailure(NowPlayingItem item, Exception ex)
    {
        _consecutiveFailures++;
        System.Diagnostics.Trace.WriteLine($"[CMusic] 播放失败({item.Title}):{ex.Message}");
        var row = Queue.FirstOrDefault(r => ReferenceEquals(r.Item, item));
        if (row is not null)
        {
            row.IsFailed = true; // 行尾「播放失败」小字(原型 queue-item 的错误态),重试成功即清
        }

        // 失败立刻 toast(对齐原型 tryPlay):失败标记只在队列行与播放中心,当前页(如在线搜歌)点播放的用户也要有即时反馈
        _eventBus.Publish(new MusicToastEvent(Tr.F(Lang.Player.PlayFailedFormat, item.Title)));

        if (_consecutiveFailures >= Queue.Count)
        {
            Hint = Tr.F(Lang.Player.PlayFailedFormat, item.Title);
            Session = null;
        }
    }

    /// <summary>加载当前条目封面;仅当仍是当前条目时生效(防切歌竞态)。</summary>
    private async Task LoadCoverAsync(NowPlayingItem item, int index)
    {
        var request = ++_coverRequest;
        var image = await _covers.LoadAsync(item);
        if (request == _coverRequest && CurrentIndex == index && CurrentIndex >= 0)
        {
            CoverImage = image;
        }
        else
        {
            image?.Dispose();
        }
    }

    /// <summary>接管一路已打开的会话作为当前会话(宿主挂接、桌面歌词跟随、进度首刷)。</summary>
    private void SetSession(PlayerViewModel player)
    {
        _host.SwitchTo(player, _eqPreset);
        Session = player;
        DeskLyrics.Attach(player);
        player.RefreshFromPlayer();
    }

    /// <summary>节拍:进度回填(含续播时机/歌词推进/自动连播)+ 本地曲目进度落盘。</summary>
    private void Tick()
    {
        if (_host.Current is not { } player)
        {
            return;
        }

        player.RefreshFromPlayer();
        if (player.IsPlaying && player.Session.LengthMs > 0)
        {
            player.Persist?.Invoke(player.Session.TimeMs, player.Session.LengthMs);
        }
    }
}
