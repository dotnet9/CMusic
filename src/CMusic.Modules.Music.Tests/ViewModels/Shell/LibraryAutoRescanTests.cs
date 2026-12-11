using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Shell;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell;

/// <summary>曲库目录监听:目录有变化、静止后重扫一遍;曲目数变了才回调;库忙时跳过。</summary>
public sealed class LibraryAutoRescanTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cmusic-autorescan-{Guid.NewGuid():N}");

    public LibraryAutoRescanTests() => Directory.CreateDirectory(_dir);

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
    public async Task ChangeInFolder_RescansOnce_AndReportsOnlyWhenTrackCountChanged()
    {
        var rescans = 0;
        var changed = 0;
        var trackCountChanged = true;
        using var watcher = new LibraryAutoRescan(
            canRescan: () => true,
            rescanAsync: () =>
            {
                rescans++;
                return Task.FromResult(trackCountChanged);
            },
            changed: () => changed++);

        watcher.Start(_dir);
        Assert.True(watcher.IsWatching);
        File.WriteAllText(Path.Combine(_dir, "new-song.mp3"), "fake");
        await Polling.WaitUntilAsync(() => rescans == 1, timeoutMs: 10_000);
        Assert.Equal(1, rescans); // 首次变化应触发重扫

        trackCountChanged = false; // 第二次变化:曲目数没变,不回调
        File.WriteAllText(Path.Combine(_dir, "another-song.mp3"), "fake");
        await Polling.WaitUntilAsync(() => rescans == 2, timeoutMs: 10_000);
        Assert.Equal(2, rescans); // 第二次变化应再触发重扫
        await Task.Delay(400); // 回调与重扫同步发生,这里只确认没有多出来的回调
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task LibraryBusy_ChangesAreSkipped()
    {
        var rescans = 0;
        using var watcher = new LibraryAutoRescan(
            canRescan: () => false,
            rescanAsync: () =>
            {
                rescans++;
                return Task.FromResult(true);
            },
            changed: () => { });

        watcher.Start(_dir);
        File.WriteAllText(Path.Combine(_dir, "new-song.mp3"), "fake");
        await Task.Delay(2600); // 越过监听器 1.5s 去抖 + 300ms 静止期

        Assert.Equal(0, rescans);
    }

    [Fact]
    public void Stop_DetachesWatcher()
    {
        using var watcher = new LibraryAutoRescan(() => true, () => Task.FromResult(true), () => { });
        watcher.Start(_dir);

        watcher.Stop();

        Assert.False(watcher.IsWatching);
    }
}
