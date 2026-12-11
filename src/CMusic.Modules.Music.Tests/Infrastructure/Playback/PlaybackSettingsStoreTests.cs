using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.Domain.Playback;
using CMusic.Modules.Music.Infrastructure.Playback;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Playback;

/// <summary>播放中心设置的适配器:读时归一越界值,写在已落盘记录上改字段(不清别的设置)。</summary>
public sealed class PlaybackSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cmusic-playsettings-{Guid.NewGuid():N}");
    private readonly SettingsStore _settings;

    public PlaybackSettingsStoreTests()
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
    public void Save_ThenLoad_RoundTripsEveryField()
    {
        IPlaybackSettingsStore store = new PlaybackSettingsStore(_settings);

        store.Save(new PlaybackSettings(MusicPlayMode.Shuffle, 0.37, true, 22, true, 3));
        var loaded = store.Load();

        Assert.Equal(new PlaybackSettings(MusicPlayMode.Shuffle, 0.37, true, 22, true, 3), loaded);
    }

    [Theory]
    [InlineData(2.0, 1.0)]
    [InlineData(-0.5, 0.0)]
    [InlineData(0.42, 0.42)]
    public void Load_ClampsVolumeIntoUnitRange(double saved, double expected)
    {
        _settings.Save(_settings.Load() with { Volume = saved });

        Assert.Equal(expected, new PlaybackSettingsStore(_settings).Load().Volume);
    }

    [Theory]
    [InlineData(200.0, 17.0)] // 越界回落缺省字号
    [InlineData(5.0, 17.0)]
    [InlineData(22.0, 22.0)]
    [InlineData(14.0, 14.0)]
    public void Load_NormalizesDeskLyricsFontSize(double saved, double expected)
    {
        _settings.Save(_settings.Load() with { DeskLyricsFontSize = saved });

        Assert.Equal(expected, new PlaybackSettingsStore(_settings).Load().DeskLyricsFontSize);
    }

    [Fact]
    public void Load_UnknownModeKey_FallsBackToLoop()
    {
        _settings.Save(_settings.Load() with { MusicPlayMode = "mystery" });

        Assert.Equal(MusicPlayMode.Loop, new PlaybackSettingsStore(_settings).Load().Mode);
    }

    [Fact]
    public void Save_KeepsTheOtherSettings()
    {
        // 以前整条记录重建会把界面语言 / 队列快照清掉;适配器必须在已落盘记录上改。
        _settings.Save(_settings.Load() with { Language = "en-US", QueueSnapshot = "{\"index\":0,\"items\":[]}" });
        IPlaybackSettingsStore store = new PlaybackSettingsStore(_settings);

        store.Save(new PlaybackSettings(MusicPlayMode.Loop, 0.8, false, 17, false, -1));

        var saved = _settings.Load();
        Assert.Equal("en-US", saved.Language);
        Assert.Equal("{\"index\":0,\"items\":[]}", saved.QueueSnapshot);
        Assert.Equal(0.8, saved.Volume);
        Assert.Equal("loop", saved.MusicPlayMode);
    }
}
