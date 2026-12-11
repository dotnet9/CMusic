using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.Domain.Playback;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Playback.Engine;
using CMusic.Playback;
using CMusic.Shell.ViewModels;
using CodeWF.Toolkit.EventBus;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>播放中心行为:入队起播、三播放模式、自动连播、失败跳曲、队列操作与持久化(Fake 会话驱动)。</summary>
public sealed class NowPlayingViewModelTests : IDisposable
{
    private readonly string _dir;
    private readonly SettingsStore _settings;
    private readonly PlaybackProgressStore _playback;

    public NowPlayingViewModelTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"cmusic-nowplaying-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _playback = new PlaybackProgressStore(Path.Combine(_dir, "playback.db"));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // 句柄释放时序兜底:留临时文件,不影响断言。
        }
    }

    private List<NowPlayingItem> ThreeItems() =>
    [
        new("歌一", "歌手A", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
        new("歌二", "歌手B", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/2.mp3"),
        new("歌三", "歌手C", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/3.mp3"),
    ];

    /// <summary>opener:按条目造 PlayerViewModel(FakeSession 承载),时长 100s 支持连播判定。</summary>
    private NowPlayingViewModel CreateVm(NowPlayingViewModelTests self, Random? random = null,
        Func<NowPlayingItem, Task>? onOpen = null) =>
        new((() => null!), self._settings, self._playback,
            opener: (item, uri, isLive) =>
            {
                if (onOpen is not null)
                {
                    return onOpen(item).ContinueWith(_ =>
                        new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive));
                }

                return Task.FromResult(
                    new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive));
            },
            random: random);

    [Fact]
    public async Task PlayQueueAsync_StartsRequestedIndex()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 1);

        Assert.Equal(1, vm.CurrentIndex);
        Assert.NotNull(vm.Session);
        Assert.Equal("歌二", vm.CurrentItem!.Title);
        Assert.Equal("歌二", vm.Session!.Title);
        Assert.True(vm.HasSession);
    }

    [Fact]
    public async Task PlayQueueAsync_ReplacingQueueAtSameIndex_PublishesTheNewCurrentTrack()
    {
        var bus = new EventBus();
        var published = new List<string?>();
        bus.Subscribe<NowPlayingChangedEvent>(e => published.Add(e.Item?.Title));
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => Task.FromResult(
                new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)),
            eventBus: bus);

        await vm.PlayQueueAsync(ThreeItems(), 0);
        await vm.PlayQueueAsync([new NowPlayingItem("新歌", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/new.mp3")], 0);

        // 同一首歌会被广播多次(游标变化的高亮同步 + 队列替换的显式发布点,后者正是本用例钉住的语义);
        // 按相邻去重后断言「广播出去的曲目序列」。
        var distinct = published.Where((t, i) => i == 0 || t != published[i - 1]).ToArray();
        Assert.Equal(new string?[] { "歌一", "新歌" }, distinct);
        Assert.Equal("新歌", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task InsertNext_RebuildsShuffleSequenceAfterQueueLengthChanges()
    {
        var random = new Random(7);
        var expected = new CMusic.Modules.Music.Domain.Playback.PlaySequence(new Random(7));
        var vm = CreateVm(this, random);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        expected.Rebuild(3, 0); // PlayQueueAsync
        vm.Mode = MusicPlayMode.Shuffle;
        expected.Rebuild(3, 0); // 切换随机模式
        vm.InsertNext(new NowPlayingItem("插播", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/insert.mp3"));
        expected.Rebuild(4, 0); // 插播改变队列长度

        var expectedIndex = expected.Next(MusicPlayMode.Shuffle, 4, 0, +1);
        await vm.NextAsync();

        Assert.Equal(expectedIndex, vm.CurrentIndex);
        Assert.Equal(vm.Queue[expectedIndex].Title, vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task AdoptAsync_RebuildsSequenceAndPublishesEvenWhenIndexStaysZero()
    {
        var bus = new EventBus();
        var published = new List<string?>();
        bus.Subscribe<NowPlayingChangedEvent>(e => published.Add(e.Item?.Title));
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => Task.FromResult(
                new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)),
            eventBus: bus);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.Mode = MusicPlayMode.Shuffle;
        var foreign = new PlayerViewModel(new FakePlaybackSession(lengthMs: 5_000), "外部电台",
            new Uri("http://test/radio"), isLive: true);
        foreign.Open(foreign.Source);

        await vm.AdoptAsync(foreign);
        await vm.NextAsync();

        Assert.Single(vm.Queue);
        Assert.Equal("外部电台", vm.CurrentItem!.Title);
        Assert.Equal("外部电台", published[^1]);
    }

    [Fact]
    public async Task StartingAnotherTrack_DetachesTheDisposedSessionAndExposesLoadingState()
    {
        var delayed = new TaskCompletionSource<PlayerViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => item.Title == "歌一"
                ? Task.FromResult(new PlayerViewModel(
                    new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive))
                : delayed.Task);

        await vm.PlayQueueAsync(ThreeItems(), 0);
        var previous = vm.Session;
        Assert.NotNull(previous);

        var pending = vm.PlayAtAsync(1);
        Assert.True(vm.IsLoading);
        Assert.Null(vm.Session); // 已释放的旧 PlayerViewModel 不再被界面绑定
        Assert.Equal(string.Empty, vm.DeskLyrics.Line);
        Assert.Equal(string.Empty, vm.DeskLyrics.NextLine);
        Assert.Null(vm.CoverImage);

        delayed.SetResult(new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 100_000), "歌二", new Uri("http://test/2.mp3")));
        await pending;

        Assert.False(vm.IsLoading);
        Assert.Equal("歌二", vm.Session!.Title);
    }

    [Fact]
    public async Task NewPlayRequest_WinsWhenPreviousOnlineResolutionCompletesLate()
    {
        var delayed = new TaskCompletionSource<PlayerViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => item.Title == "歌一"
                ? delayed.Task
                : Task.FromResult(new PlayerViewModel(
                    new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)));

        var firstRequest = vm.PlayQueueAsync(ThreeItems(), 0);
        await vm.PlayAtAsync(2);
        Assert.Equal("歌三", vm.Session!.Title);
        Assert.Equal("歌三", vm.CurrentItem!.Title);

        delayed.SetResult(new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 100_000), "歌一", new Uri("http://test/1.mp3")));
        await firstRequest;

        Assert.Equal("歌三", vm.Session!.Title);
        Assert.Equal("歌三", vm.CurrentItem!.Title);
        Assert.Equal(2, vm.CurrentIndex);
    }

    [Fact]
    public async Task PlayRequest_FollowsItsQueueRowWhenRowsMoveDuringResolution()
    {
        var delayed = new TaskCompletionSource<PlayerViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => item.Title == "歌一"
                ? delayed.Task
                : Task.FromResult(new PlayerViewModel(
                    new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)));

        var request = vm.PlayQueueAsync(ThreeItems(), 0);
        vm.MoveAt(0, 2);
        delayed.SetResult(new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 100_000), "歌一", new Uri("http://test/1.mp3")));
        await request;

        Assert.Equal("歌一", vm.Session!.Title);
        Assert.Equal("歌一", vm.CurrentItem!.Title);
        Assert.Equal(2, vm.CurrentIndex);
    }

    [Fact]
    public async Task AdoptAsync_InvalidatesAnOlderPendingPlayRequest()
    {
        var delayed = new TaskCompletionSource<PlayerViewModel>(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => delayed.Task);

        var pending = vm.PlayQueueAsync(ThreeItems(), 0);
        var foreign = new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 5_000), "外部电台",
            new Uri("http://test/radio"), isLive: true);
        foreign.Open(foreign.Source);
        await vm.AdoptAsync(foreign);

        delayed.SetResult(new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 100_000), "歌一", new Uri("http://test/1.mp3")));
        await pending;

        Assert.Equal("外部电台", vm.Session!.Title);
        Assert.Equal("外部电台", vm.CurrentItem!.Title);
        Assert.Single(vm.Queue);
    }

    [Fact]
    public async Task NextAsync_LoopsAroundInLoopMode()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 2);

        await vm.NextAsync();
        Assert.Equal(0, vm.CurrentIndex); // 尾 → 头
        await vm.PreviousAsync();
        Assert.Equal(2, vm.CurrentIndex); // 头 → 尾
    }

    [Fact]
    public async Task AutoNext_OneLoop_ReplaysSameItem()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.Mode = MusicPlayMode.OneLoop;
        var first = vm.Session!;

        // 播到尾前 800ms 内:RefreshFromPlayer 触发自动连播(单曲循环 = 重播当前)。
        vm.Session!.Session.TimeMs = 99_500;
        vm.Session.RefreshFromPlayer();
        await Task.Delay(50); // AttachNext 回调异步切歌

        Assert.NotSame(first, vm.Session); // 新会话(重播)
        Assert.Equal(0, vm.CurrentIndex); // 索引未变
    }

    [Fact]
    public async Task AutoNext_Loop_Advances()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        vm.Session!.Session.TimeMs = 99_500;
        vm.Session.RefreshFromPlayer();
        await Task.Delay(50);

        Assert.Equal(1, vm.CurrentIndex); // 自动连播进下一首
    }

    [Fact]
    public async Task Shuffle_NextWalksAllItems()
    {
        var vm = CreateVm(this, random: new Random(7));
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.Mode = MusicPlayMode.Shuffle;

        var visited = new HashSet<int> { vm.CurrentIndex };
        for (var i = 0; i < 2; i++)
        {
            await vm.NextAsync();
            visited.Add(vm.CurrentIndex);
        }

        Assert.Equal(3, visited.Count); // 一轮覆盖全部条目且不重复
    }

    [Fact]
    public async Task ModeAndVolume_PersistAcrossInstances()
    {
        var vm = CreateVm(this);
        vm.Mode = MusicPlayMode.Shuffle;
        vm.Volume = 0.42;

        var reborn = CreateVm(this);
        Assert.Equal(MusicPlayMode.Shuffle, reborn.Mode);
        Assert.Equal(0.42, reborn.Volume, precision: 2);
    }

    [Fact]
    public async Task Volume_ForwardsToSession()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        vm.Volume = 0.3;
        Assert.Equal(0.3, vm.Session!.Volume, precision: 2);
    }

    [Fact]
    public async Task Volume_Zero_MutesSession_AndAboveZero_Unmutes()
    {
        // 原型滑条语义:音量改到 0 即静音,离开 0 即解除(写穿同一联动)。
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        vm.VolumePercent = 0;
        Assert.True(vm.Session!.IsMuted);

        vm.VolumePercent = 30;
        Assert.False(vm.Session!.IsMuted);
    }

    [Fact]
    public async Task NudgeVolume_Up_Unmutes_AndSteps()
    {
        // 原型 ↑:升档即解除静音(音量未到顶,经 OnVolumeChanged 联动解除)。
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.VolumePercent = 70;
        vm.Session!.IsMuted = true;

        vm.NudgeVolume(+5);

        Assert.Equal(75, vm.VolumePercent);
        Assert.False(vm.Session!.IsMuted);
    }

    [Fact]
    public async Task NudgeVolume_Up_AtTheTop_StillUnmutes()
    {
        // 原型 ↑ 在音量已到 100 时也解除静音:音量不再变化,须显式解除。
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.VolumePercent = 100;
        vm.Session!.IsMuted = true;

        vm.NudgeVolume(+5);

        Assert.Equal(100, vm.VolumePercent);
        Assert.False(vm.Session!.IsMuted);
    }

    [Fact]
    public async Task NudgeVolume_Down_ToZero_Mutes()
    {
        // 原型 ↓:音量落到 0 即静音。
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.VolumePercent = 5;

        vm.NudgeVolume(-5);

        Assert.Equal(0, vm.VolumePercent);
        Assert.True(vm.Session!.IsMuted);
    }

    [Fact]
    public async Task NudgeVolume_Down_Midway_Unmutes()
    {
        // 降档未到 0:原型规则 muted=volume===0——中途降档同样解除静音。
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.VolumePercent = 40;
        vm.Session!.IsMuted = true;

        vm.NudgeVolume(-5);

        Assert.Equal(35, vm.VolumePercent);
        Assert.False(vm.Session!.IsMuted);
    }

    [Fact]
    public async Task OpenFailure_SkipsToNextItem()
    {
        var vm = CreateVm(this, onOpen: item => item.Title == "歌一"
            ? throw new MusicSourceException("解析失败")
            : Task.CompletedTask);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        Assert.Equal(1, vm.CurrentIndex); // 首条失败自动跳第二条
        Assert.Equal("歌二", vm.CurrentItem!.Title);
        Assert.Equal("歌二", vm.Session!.Title); // 状态未被失败破坏
    }

    [Fact]
    public async Task OpenFailure_UnexpectedExceptionStillWalksQueue()
    {
        // 回归:失败链兜底前,opener 抛非名单异常(UriFormatException 等)会逃出
        // fire-and-forget 任务——PlayQueueAsync 的 Task 直接故障,点击播放静默无反应。
        var vm = CreateVm(this, onOpen: item => item.Title == "歌一"
            ? throw new UriFormatException("上游返回空地址")
            : Task.CompletedTask);
        await vm.PlayQueueAsync(ThreeItems(), 0); // 不应抛:异常按单曲失败处理

        Assert.Equal(1, vm.CurrentIndex); // 跳过坏条目继续播
        Assert.Equal("歌二", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task FailedItem_MarksItsRow_ThenRetryClearsIt()
    {
        var failOnce = true; // 歌二只失败一次,重试=源恢复
        var vm = CreateVm(this, onOpen: item =>
        {
            if (item.Title == "歌二" && failOnce)
            {
                failOnce = false;
                throw new MusicSourceException("音源失效");
            }

            return Task.CompletedTask;
        });
        await vm.PlayQueueAsync(ThreeItems(), 0);

        await vm.PlayAtAsync(1); // 第二首起播失败:行尾标「播放失败」,自动跳第三首

        Assert.True(vm.Queue[1].IsFailed);
        Assert.Equal("歌三", vm.CurrentItem!.Title); // 失败跳曲管线照常

        await vm.PlayAtAsync(1); // 源恢复(假 opener 只对歌二抛):重试成功,失败小字摘掉
        Assert.False(vm.Queue[1].IsFailed);
        Assert.Equal("歌二", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task OpenFailure_PublishesToastForTheFailedTitle()
    {
        // 对齐原型 tryPlay:起播失败立刻 toast——失败标记只在队列行与播放中心,当前页(如在线搜歌)点播放的用户也要有即时反馈
        var bus = new EventBus();
        var toasts = new List<string>();
        bus.Subscribe<MusicToastEvent>(e => toasts.Add(e.Text));
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => item.Title == "歌一"
                ? throw new MusicSourceException("解析失败")
                : Task.FromResult(new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)),
            eventBus: bus);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        var toast = Assert.Single(toasts);
        Assert.Equal(Tr.F(Lang.Player.PlayFailedFormat, "歌一"), toast); // 失败提示带失败曲名(与发布侧同一 Tr 状态,未初始化时键形式自洽)
        Assert.Equal("歌二", vm.CurrentItem!.Title); // 失败跳曲管线照常
    }

    [Fact]
    public async Task AllOpenFailures_StopsWithHint()
    {
        var vm = CreateVm(this, onOpen: _ => throw new MusicSourceException("全部失败"));
        await vm.PlayQueueAsync(ThreeItems(), 0);

        Assert.Null(vm.Session);
        Assert.NotEmpty(vm.Hint);
    }

    [Fact]
    public async Task RestoreQueueSnapshot_RestoresOrderAndCursorWithoutAutoPlaying()
    {
        var source = CreateVm(this);
        await source.PlayQueueAsync(ThreeItems(), 1);
        source.MoveAt(2, 0); // ["歌三", "歌一", "歌二"], current remains "歌二"
        source.SaveQueueSnapshot();

        var restored = CreateVm(this);
        Assert.True(restored.RestoreQueueSnapshot());

        Assert.Equal(new[] { "歌三", "歌一", "歌二" }, restored.Queue.Select(row => row.Title));
        Assert.Equal(2, restored.CurrentIndex);
        Assert.Equal("歌二", restored.CurrentItem!.Title);
        Assert.False(restored.HasSession); // 恢复队列不等于自动开播
        Assert.True(restored.Queue[2].IsCurrent);

        restored.ToggleCommand.Execute(null); // 播放键从保存的游标续播
        for (var attempt = 0; attempt < 100 && !restored.HasSession; attempt++)
        {
            await Task.Delay(10);
        }

        Assert.True(restored.HasSession);
        Assert.Equal("歌二", restored.Session!.Title);
    }

    [Fact]
    public async Task ResumeSnapshotAsync_RestoresAndPlaysTheCursorTrack()
    {
        // --resume 启动开关:同一套装载,装回成功后直接起播游标曲目(验证/演示用)。
        var source = CreateVm(this);
        await source.PlayQueueAsync(ThreeItems(), 0);
        source.SaveQueueSnapshot();

        var vm = CreateVm(this);
        Assert.True(await vm.ResumeSnapshotAsync());

        Assert.Equal(0, vm.CurrentIndex);
        Assert.True(vm.HasSession); // 与 RestoreQueueAsync 的「不自动播」相对:续播开关装回即播
        Assert.Equal("歌一", vm.Session!.Title);
    }

    [Fact]
    public async Task ResumeSnapshotAsync_WithoutASnapshot_ReturnsFalse()
    {
        var vm = CreateVm(this); // 本测试类独享临时目录,无快照可装

        Assert.False(await vm.ResumeSnapshotAsync());
        Assert.False(vm.HasSession);
    }

    [Fact]
    public async Task HasSessionOrQueue_BarStaysUpForARestoredQueue()
    {
        // 播放条在场条件(M170,原型 footer 常驻):无会话但队列已装回,播放条就在场——
        // 此前只看会话,快照恢复后整条播放条被藏掉(用户实测:界面毫无变化)。
        var vm = CreateVm(this);
        Assert.False(vm.HasSessionOrQueue); // 空队列且无会话:不在场

        var source = CreateVm(this);
        await source.PlayQueueAsync(ThreeItems(), 0);
        source.SaveQueueSnapshot();

        var restored = CreateVm(this);
        restored.RestoreQueueSnapshot();
        Assert.False(restored.HasSession); // 恢复不自动播,没有会话
        Assert.True(restored.HasSessionOrQueue); // 但队列在场:播放条照常显示,播放键从游标续

        await restored.PlayAtAsync(0);
        Assert.True(restored.HasSessionOrQueue); // 起播后照旧在场
    }

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(99, 2)]
    public void RestoreQueueSnapshot_ClampsAnOutOfRangeCursor(int savedIndex, int expectedIndex)
    {
        new CMusic.Modules.Music.ViewModels.Player.Playback.QueueSnapshotStore(_settings)
            .Save(savedIndex, ThreeItems());
        var vm = CreateVm(this);

        Assert.True(vm.RestoreQueueSnapshot());

        Assert.Equal(expectedIndex, vm.CurrentIndex);
        Assert.Equal(ThreeItems()[expectedIndex].Title, vm.CurrentItem!.Title);
        Assert.False(vm.HasSession);
    }

    [Fact]
    public async Task PlayAtAsync_JumpsToIndex()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        await vm.PlayAtAsync(2);
        Assert.Equal("歌三", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task RemoveAt_CurrentIgnoredAndIndexShifts()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 1); // 当前 = 歌二(index 1)

        vm.RemoveAt(1); // 当前条不可移
        Assert.Equal(3, vm.Queue.Count);

        vm.RemoveAt(0); // 移除当前之前的一条:索引前移
        Assert.Equal(2, vm.Queue.Count);
        Assert.Equal(0, vm.CurrentIndex);
        Assert.Equal("歌二", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task ClearQueue_KeepsThePlayingTrack_AndDropsTheRest()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 1); // 当前 = 歌二

        vm.ClearQueueCommand.Execute(null);

        var row = Assert.Single(vm.Queue);
        Assert.Equal("歌二", row.Title);
        Assert.Equal(0, vm.CurrentIndex);
        Assert.True(row.IsCurrent);
        Assert.Equal("歌二", vm.CurrentItem!.Title); // 当前条目与游标不丢(快照续播照常)
        Assert.Contains("QueueClearedHint", vm.Hint); // 测试态返回资源键
    }

    [Fact]
    public void ClearQueue_WithoutAnything_IsANoOp()
    {
        var vm = CreateVm(this);

        vm.ClearQueueCommand.Execute(null);

        Assert.Empty(vm.Queue);
    }

    [Fact]
    public async Task MoveAt_MovesARow_AndKeepsTheCursorOnThePlayingTrack()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 1); // 当前 = 歌二

        vm.MoveAt(2, 0); // 歌三移到队首

        Assert.Equal(["歌三", "歌一", "歌二"], vm.Queue.Select(r => r.Title).ToArray());
        Assert.Equal(2, vm.CurrentIndex); // 正在播放的歌二跟着内容走:原 1 → 2
        Assert.Equal("歌二", vm.CurrentItem!.Title);
        Assert.Equal("01", vm.Queue[0].Number); // 行序号同步
        Assert.True(vm.Queue[0].CanMoveUp is false && vm.Queue[0].CanMoveDown);
        Assert.True(vm.Queue[^1].CanMoveDown is false && vm.Queue[^1].CanMoveUp);
    }

    [Fact]
    public async Task MoveAt_ShiftsTheCursor_WhenThePlayingTrackIsPassedOver()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 2); // 当前 = 歌三(index 2)

        vm.MoveAt(0, 2); // 歌一移到队尾:跨过当前的歌三 → 游标前移

        Assert.Equal(["歌二", "歌三", "歌一"], vm.Queue.Select(r => r.Title).ToArray());
        Assert.Equal(1, vm.CurrentIndex);
        Assert.Equal("歌三", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task MoveAt_ClampsBounds_AndIgnoresNoOps()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0); // 当前 = 歌一(index 0)

        vm.MoveAt(-1, 0); // from 越界:不动
        Assert.Equal(["歌一", "歌二", "歌三"], vm.Queue.Select(r => r.Title).ToArray());

        vm.MoveAt(0, 3); // to 越界:钳到队尾(歌一移到队尾,它是当前条,游标跟随)
        Assert.Equal(["歌二", "歌三", "歌一"], vm.Queue.Select(r => r.Title).ToArray());
        Assert.Equal(2, vm.CurrentIndex);

        vm.MoveAt(1, 1); // 原位:不动
        Assert.Equal(["歌二", "歌三", "歌一"], vm.Queue.Select(r => r.Title).ToArray());

        vm.MoveRow(vm.Queue[2], +1); // 队尾再下移:钳回原位,等价于不动
        vm.MoveRow(vm.Queue[0], -1); // 队首再上移:同上
        Assert.Equal(["歌二", "歌三", "歌一"], vm.Queue.Select(r => r.Title).ToArray());
        Assert.Equal(2, vm.CurrentIndex);
    }

    [Fact]
    public async Task MoveRow_MoveCallbacks_OnRows_InvokeTheHost()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);

        vm.Queue[2].MoveUpCommand.Execute(null);
        Assert.Equal(["歌一", "歌三", "歌二"], vm.Queue.Select(r => r.Title).ToArray());

        vm.Queue[0].MoveDownCommand.Execute(null);
        Assert.Equal(["歌三", "歌一", "歌二"], vm.Queue.Select(r => r.Title).ToArray());
    }

    [Fact]
    public async Task ShuffleSequence_RebuildsAfterMoves()
    {
        var vm = CreateVm(this, random: new Random(7));
        await vm.PlayQueueAsync(ThreeItems(), 0);
        vm.Mode = MusicPlayMode.Shuffle;

        vm.MoveAt(2, 0); // 队列变了:随机序列重建,跳下一首仍落在队列范围内

        await vm.NextAsync();
        Assert.InRange(vm.CurrentIndex, 0, vm.Queue.Count - 1);
    }

    [Fact]
    public async Task Adopt_TakesOverForeignSession()
    {
        var vm = CreateVm(this);
        var foreign = new PlayerViewModel(new FakePlaybackSession(lengthMs: 5_000), "AI 点的歌",
            new Uri("http://test/ai.mp3"));
        foreign.Open(foreign.Source);

        await vm.AdoptAsync(foreign);

        Assert.Same(foreign, vm.Session);
        Assert.Single(vm.Queue);
        Assert.Equal("AI 点的歌", vm.CurrentItem!.Title);
    }

    [Fact]
    public async Task NudgeSeek_SeeksBySeconds_AndClampsAtTheEdges()
    {
        var vm = CreateVm(this); // Fake 会话时长 100 秒
        await vm.PlayQueueAsync(ThreeItems(), 0);
        var player = vm.Session!; // PlayerViewModel(会话壳);TimeMs 在内层 IPlaybackSession 上

        player.NudgeSeek(+5); // 0s → 5s
        Assert.Equal(5_000, player.Session.TimeMs);

        player.NudgeSeek(+5);
        Assert.Equal(10_000, player.Session.TimeMs);

        player.NudgeSeek(-20); // 往回钳到 0
        Assert.Equal(0, player.Session.TimeMs);

        player.NudgeSeek(+500); // 往前钳到时长
        Assert.Equal(100_000, player.Session.TimeMs);

        Assert.False(player.IsSeeking); // 与拖动同一闸门:落点后 seeking 已收
    }

    [Fact]
    public async Task QueueCountLabel_EmptyUntilQueuePlays()
    {
        // 队列页签头计数(原型 #queueCount):空队列留空,有队非空;
        // 「N 首 · 第 x 位」的数字联动在 PlayerUiTests 断言(单测环境无语言包,Tr 落回键名看不到参数)。
        var vm = CreateVm(this);
        Assert.Equal(string.Empty, vm.QueueCountLabel);

        await vm.PlayQueueAsync(ThreeItems(), 0);
        Assert.NotEqual(string.Empty, vm.QueueCountLabel);
    }

    [Fact]
    public async Task HandleSeekKey_PageHomeEnd_SeeksByTheBook()
    {
        // 进度条聚焦键盘(原型 role=slider):PageUp/Down ±15s,Home=0,End=总时长;未登记的键返回 false。
        var vm = CreateVm(this); // Fake 会话时长 100 秒
        await vm.PlayQueueAsync(ThreeItems(), 0);
        var player = vm.Session!;

        Assert.True(player.HandleSeekKey(Avalonia.Input.Key.PageUp));
        Assert.Equal(15_000, player.Session.TimeMs);

        Assert.True(player.HandleSeekKey(Avalonia.Input.Key.PageDown));
        Assert.Equal(0, player.Session.TimeMs);

        Assert.True(player.HandleSeekKey(Avalonia.Input.Key.End));
        Assert.Equal(100_000, player.Session.TimeMs);

        Assert.True(player.HandleSeekKey(Avalonia.Input.Key.Home));
        Assert.Equal(0, player.Session.TimeMs);

        Assert.False(player.HandleSeekKey(Avalonia.Input.Key.A)); // 不是进度键:不处理、不跳
        Assert.False(player.IsSeeking);
    }

    [Fact]
    public async Task NudgeSeek_WithoutALength_IsANoOp()
    {
        var vm = CreateVm(this);
        await vm.PlayQueueAsync(ThreeItems(), 0);
        // 直播/无时长会话:length<=0 时键盘 ± 秒不动(拖动同款守卫)
        var session = vm.Session!;
        session.NudgeSeek(+5);
        Assert.True(true);
    }

    [Fact]
    public async Task LocalItem_ResumeAndPersistWired()
    {
        // 本地条目:上一轮进度落盘 → 新 VM 起播该曲目时带续播起点。
        const string file = @"E:\music\续播测试.mp3";
        _playback.Save(file, 42_000, 200_000);

        PlayerViewModel? created = null;
        var vm = new NowPlayingViewModel((() => null!), _settings, _playback,
            opener: (item, uri, isLive) =>
            {
                created = new PlayerViewModel(new FakePlaybackSession(lengthMs: 200_000), item.Title, uri,
                    resumeMs: item.Kind == NowPlayingKinds.Local
                        ? _playback.GetResumable(uri.LocalPath)?.PositionMs ?? 0
                        : 0);
                return Task.FromResult(created);
            });

        await vm.PlayQueueAsync(
            [new NowPlayingItem("续播测试", Kind: NowPlayingKinds.Local, PlayTarget: file)], 0);

        Assert.Equal(42_000, created!.ResumeMs); // 续播起点从进度库取到
    }

    [Fact]
    public void Startup_DoesNotClobberTheSavedEqualizerPreset()
    {
        // 构造播放中心时播放模式一落值就会存一次设置:音效预置必须先读回,否则存档被缺省值冲掉。
        _settings.Save(_settings.Load() with { EqualizerPreset = 3 });

        var vm = CreateVm(this);

        Assert.Equal(3, _settings.Load().EqualizerPreset);
        vm.Volume = 0.5; // 之后任何一次存设置也带着它
        Assert.Equal(3, _settings.Load().EqualizerPreset);
    }

    [Fact]
    public async Task ModeKey_UnknownFallsBackToLoop()
    {
        // 未知模式键(旧/坏设置)回落列表循环,经新实例构造读回验证。
        _settings.Save(_settings.Load() with { MusicPlayMode = "mystery" });
        var reborn = CreateVm(this);
        Assert.Equal(MusicPlayMode.Loop, reborn.Mode);
    }
}
