using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Player.Playback;
using CMusic.Shell.ViewModels;
using Avalonia.Threading;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player.Playback;

/// <summary>桌面歌词两行文本:跟随当前会话的歌词推进;换会话退订旧的;无会话 / 无歌词清空。</summary>
public sealed class DeskLyricsFeedTests
{
    private const string Lyrics = "[00:01.00]第一行\n[00:05.00]第二行\n[00:09.00]第三行";

    private static PlayerViewModel NewPlayer(FakePlaybackSession session, string? lyrics) =>
        new(session, "歌", new Uri("http://test/song.mp3"), isLive: false) { ExternalLyricsText = lyrics };

    /// <summary>用例体整体跑在界面线程上:歌词行是投递到调度器装载的,泵队列必须在调度器的归属线程上。</summary>
    private static void OnUiThread(Action body) => TestUiThread.Run(body);

    /// <summary>把会话拨到指定位置并回填:歌词行是投递到界面线程装载的,装完再回填一次当前行才定得下来。</summary>
    private static void SeekTo(PlayerViewModel player, FakePlaybackSession session, long timeMs)
    {
        for (var round = 0; round < 2; round++)
        {
            session.TimeMs = timeMs;
            player.RefreshFromPlayer();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void FollowsTheCurrentLyricLine() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);

        SeekTo(player, session, 6_000);

        Assert.Equal("第二行", feed.Line);
        Assert.Equal("第三行", feed.NextLine);
    });

    [Fact]
    public void BeforeFirstTimestamp_AndSeekingBackBeforeIt_ClearsCurrentHighlight() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);

        SeekTo(player, session, 500);
        Assert.Equal(-1, player.LyricCurrentIndex);
        Assert.Equal(string.Empty, feed.Line);
        Assert.All(player.LyricLines, line => Assert.False(line.IsCurrent));

        SeekTo(player, session, 1_500);
        Assert.Equal(0, player.LyricCurrentIndex);
        Assert.Equal("第一行", feed.Line);

        SeekTo(player, session, 500);
        Assert.Equal(-1, player.LyricCurrentIndex);
        Assert.Equal(string.Empty, feed.Line);
        Assert.All(player.LyricLines, line => Assert.False(line.IsCurrent));
    });

    [Fact]
    public void LastLine_HasNoNextLine() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);

        SeekTo(player, session, 10_000);

        Assert.Equal("第三行", feed.Line);
        Assert.Equal(string.Empty, feed.NextLine);
    });

    [Fact]
    public void NoLyrics_KeepsBothLinesEmpty() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, lyrics: null);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);

        SeekTo(player, session, 6_000);

        Assert.Equal(string.Empty, feed.Line);
        Assert.Equal(string.Empty, feed.NextLine);
    });

    [Fact]
    public void Detach_ClearsBothLines() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);
        SeekTo(player, session, 6_000);

        feed.Attach(null);

        Assert.Equal(string.Empty, feed.Line);
        Assert.Equal(string.Empty, feed.NextLine);
    });

    [Fact]
    public void Reattach_FollowsTheNewSession_AndStopsListeningToTheOldOne() => OnUiThread(() =>
    {
        var first = new FakePlaybackSession(lengthMs: 60_000);
        var firstPlayer = NewPlayer(first, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(firstPlayer);
        SeekTo(firstPlayer, first, 6_000);
        Assert.Equal("第二行", feed.Line);

        var second = new FakePlaybackSession(lengthMs: 60_000);
        var secondPlayer = NewPlayer(second, "[00:01.00]新歌行一\n[00:05.00]新歌行二");
        feed.Attach(secondPlayer);
        SeekTo(secondPlayer, second, 6_000);
        Assert.Equal("新歌行二", feed.Line);

        SeekTo(firstPlayer, first, 10_000); // 旧会话再推进,不该再影响桌面歌词

        Assert.Equal("新歌行二", feed.Line);
    });

    [Fact]
    public void AttachSameSessionAgain_IsHarmless() => OnUiThread(() =>
    {
        var session = new FakePlaybackSession(lengthMs: 60_000);
        var player = NewPlayer(session, Lyrics);
        var feed = new DeskLyricsFeed();
        feed.Attach(player);

        feed.Attach(player);
        SeekTo(player, session, 1_500);

        Assert.Equal("第一行", feed.Line);
        Assert.Equal("第二行", feed.NextLine);
    });
}
