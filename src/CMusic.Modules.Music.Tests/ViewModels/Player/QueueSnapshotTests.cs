using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>队列快照(M110):退出保存/重开恢复,本地+在线条目含 OnlineRef 全量往返。</summary>
public sealed class QueueSnapshotTests : IDisposable
{
    private readonly string _dir;
    private readonly SettingsStore _settings;
    private readonly PlaybackProgressStore _playback;

    public QueueSnapshotTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"cmusic-qsnap-{Guid.NewGuid():N}");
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
        }
    }

    private NowPlayingViewModel CreateVm() =>
        new((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => Task.FromResult(
                new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)));

    [Fact]
    public async Task RoundTrip_PreservesItemsIndexAndOnlineRef()
    {
        var vm1 = CreateVm();
        var config = new MusicSourceConfig("GD", MusicSourceKinds.GdMusic, "http://gd.example/api.php", Br: 999);
        var online = new OnlineSong("gd", "s1", "u1", "在线歌", "歌手X", Album: "专辑X");
        await vm1.PlayQueueAsync(
        [
            new("本地歌", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
            new("在线歌", "歌手X", "专辑X", NowPlayingKinds.Online, OnlineRef: online, OnlineSource: config),
            new("电台", Kind: NowPlayingKinds.Station, PlayTarget: "http://radio.example/stream"),
        ], 1);

        vm1.SaveQueueSnapshot();

        var vm2 = CreateVm();
        Assert.True(vm2.RestoreQueueSnapshot());
        Assert.Equal(3, vm2.Queue.Count);
        // 在线条目解析失败触发产品语义的「失败自动跳曲」→ 存档时已停在电台(2)
        Assert.Equal(2, vm2.CurrentIndex);
        Assert.Equal("电台", vm2.CurrentItem!.Title);

        var restored = vm2.Queue[1].Item;
        Assert.Equal(NowPlayingKinds.Online, restored.Kind);
        Assert.NotNull(restored.OnlineRef);
        Assert.Equal("歌手X", restored.OnlineRef!.Artist);
        Assert.NotNull(restored.OnlineSource);
        Assert.Equal(999, restored.OnlineSource!.Br);

        Assert.Equal(NowPlayingKinds.Station, vm2.Queue[2].Item.Kind);
        Assert.Null(vm2.Session); // 装回不自动播
    }

    [Fact]
    public void Restore_EmptySnapshot_ReturnsFalse()
    {
        var vm = CreateVm();
        Assert.False(vm.RestoreQueueSnapshot());
    }
}
