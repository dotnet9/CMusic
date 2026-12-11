using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>桌面歌词锁定(M112/M113):默认不锁,切换即持久化,重开装回。</summary>
public sealed class DeskLyricsLockTests : IDisposable
{
    private readonly string _dir;
    private readonly SettingsStore _settings;
    private readonly PlaybackProgressStore _playback;

    public DeskLyricsLockTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"cmusic-dllock-{Guid.NewGuid():N}");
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
            opener: (_, _, _) => throw new InvalidOperationException("not played in this test"));

    [Fact]
    public void Lock_DefaultsOff_PersistsAndReloads()
    {
        var vm = CreateVm();
        Assert.False(vm.DeskLyricsLocked);

        vm.DeskLyricsLocked = true;
        Assert.True(_settings.Load().DeskLyricsLocked);

        Assert.True(CreateVm().DeskLyricsLocked); // 重开装回

        vm.DeskLyricsLocked = false;
        Assert.False(CreateVm().DeskLyricsLocked);
    }
}
