using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>库曲目 → 播放队列条目:本地条目带完整路径,封面缺失转 null,整批保持顺序。</summary>
public sealed class MusicQueueItemsTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cmusic-root-test");

    [Fact]
    public void FromTrack_MapsLocalTrackWithFullPath()
    {
        var root = new MusicLibraryRoot(Root);
        var track = TrackSeed.Create("a.mp3", "歌A", "歌手", "专辑", 180_000) with { CoverPath = "  " };

        var item = MusicQueueItems.FromTrack(root, track);

        Assert.Equal("歌A", item.Title);
        Assert.Equal(NowPlayingKinds.Local, item.Kind);
        Assert.Equal(Path.Combine(Root, "a.mp3"), item.PlayTarget);
        Assert.Null(item.CoverPath); // 空白封面路径按缺失处理
    }

    [Fact]
    public void FromTrack_KeepsAbsolutePathAndCover()
    {
        var root = new MusicLibraryRoot(Root);
        var absolute = Path.Combine(Path.GetTempPath(), "elsewhere.mp3");
        var track = TrackSeed.Create(absolute, "歌B", "歌手", "专辑", 180_000) with { CoverPath = "cover.jpg" };

        var item = MusicQueueItems.FromTrack(root, track);

        Assert.Equal(absolute, item.PlayTarget);
        Assert.Equal("cover.jpg", item.CoverPath);
    }

    [Fact]
    public void FromTracks_KeepsOrder_AndMatchesFromTrack()
    {
        var root = new MusicLibraryRoot(Root);
        var tracks = new[]
        {
            TrackSeed.Create("a.mp3", "歌A", "歌手", "专辑"),
            TrackSeed.Create("b.mp3", "歌B", "歌手", "专辑"),
        };

        var items = MusicQueueItems.FromTracks(root, tracks);

        Assert.Equal(["歌A", "歌B"], items.Select(i => i.Title).ToList());
        Assert.Equal(MusicQueueItems.FromTrack(Root, tracks[0]), items[0]);
    }
}
