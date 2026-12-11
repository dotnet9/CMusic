using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Player.Playback;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player.Playback;

/// <summary>队列快照存取:整列条目连同当前位次落盘再读回;坏数据 / 空快照返回 null;存快照不清别的设置。</summary>
public sealed class QueueSnapshotStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cmusic-queuesnapshot-{Guid.NewGuid():N}");
    private readonly SettingsStore _settings;

    public QueueSnapshotStoreTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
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

    [Fact]
    public void Save_ThenLoad_RoundTripsIndexAndItems()
    {
        var config = new MusicSourceConfig("GD", MusicSourceKinds.GdMusic, "http://gd.example/api.php", Br: 999);
        var store = new QueueSnapshotStore(_settings);

        store.Save(2,
        [
            new NowPlayingItem("本地歌", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
            new NowPlayingItem("在线歌", "歌手X", "专辑X", NowPlayingKinds.Online,
                OnlineRef: new OnlineSong("gd", "s1", "u1", "在线歌", "歌手X", Album: "专辑X"), OnlineSource: config),
            new NowPlayingItem("电台", Kind: NowPlayingKinds.Station, PlayTarget: "http://radio.example/stream"),
        ]);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Index);
        Assert.Equal(3, loaded.Items.Count);
        Assert.Equal(NowPlayingKinds.Online, loaded.Items[1].Kind);
        Assert.Equal("歌手X", loaded.Items[1].OnlineRef!.Artist);
        Assert.Equal(999, loaded.Items[1].OnlineSource!.Br);
        Assert.Equal(NowPlayingKinds.Station, loaded.Items[2].Kind);
    }

    [Fact]
    public void Load_WithoutSnapshot_ReturnsNull()
    {
        Assert.Null(new QueueSnapshotStore(_settings).Load());
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("{\"index\":0,\"items\":[]}")]
    [InlineData("{\"items\":[]}")]
    [InlineData("")]
    public void Load_BadSnapshot_ReturnsNull(string raw)
    {
        _settings.Save(_settings.Load() with { QueueSnapshot = raw });

        Assert.Null(new QueueSnapshotStore(_settings).Load());
    }

    [Fact]
    public void Save_KeepsTheOtherSettings()
    {
        _settings.Save(_settings.Load() with { Volume = 0.55, Language = "en-US" });

        new QueueSnapshotStore(_settings).Save(0, [new NowPlayingItem("歌", Kind: NowPlayingKinds.Local, PlayTarget: "a.mp3")]);

        var saved = _settings.Load();
        Assert.Equal(0.55, saved.Volume);
        Assert.Equal("en-US", saved.Language);
        Assert.NotNull(saved.QueueSnapshot);
    }
}
