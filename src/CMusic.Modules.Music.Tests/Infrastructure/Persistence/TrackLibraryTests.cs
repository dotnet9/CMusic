using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Infrastructure.Persistence;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Persistence;

/// <summary>曲库端口适配器:曲目检索、专辑/歌手概览、收藏、播放记录与统计的读写口径。</summary>
public sealed class TrackLibraryTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly ITrackLibrary _library;

    public TrackLibraryTests()
    {
        _library = new TrackLibrary(_lib.Database);
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void Search_MatchesTitleArtistAndAlbum()
    {
        _lib.SeedThreeTracks();

        Assert.Equal("歌B", Assert.Single(_library.Search("歌B", 10)).Title);
        Assert.Equal(2, _library.Search("歌手一", 10).Count);
        Assert.Equal("歌C", Assert.Single(_library.Search("专辑二", 10)).Title);
        Assert.Empty(_library.Search("没有这首歌", 10));
    }

    [Fact]
    public void AlbumAndArtistOverviews_SummarizeTracks()
    {
        _lib.SeedThreeTracks();
        var albumKey = _library.Find("a.mp3")!.AlbumKey;

        var album = _library.FindAlbum(albumKey);
        Assert.NotNull(album);
        Assert.Equal("专辑一", album!.Album);
        Assert.Equal(2, album.Tracks);
        Assert.Equal(380_000, album.DurationMs);

        var artist = _library.FindArtist("歌手一");
        Assert.NotNull(artist);
        Assert.Equal(2, artist!.Tracks);
        Assert.Equal(1, artist.Albums);

        Assert.Equal(2, _library.InAlbum(albumKey).Count);
        Assert.Equal(2, _library.ByArtist("歌手一").Count);
        Assert.Equal(2, _library.Albums().Count);
        Assert.Equal(2, _library.Artists().Count);
        Assert.Null(_library.FindAlbum("missing-key"));
        Assert.Null(_library.FindAlbum("missing-artist\nmissing-album"));
        Assert.Equal(2, _library.InAlbum("专辑一").Count); // 只有专辑名的旧键也能按专辑名查到
        Assert.Null(_library.FindArtist("nobody"));
        Assert.Null(_library.Find("missing.mp3"));
    }

    [Fact]
    public void SetFavorites_AndReadBack()
    {
        _lib.SeedThreeTracks();

        _library.SetFavorites(["a.mp3", "c.mp3"], true);
        Assert.Equal(["a.mp3", "c.mp3"], _library.Favorites().Select(t => t.FilePath).ToList());

        _library.SetFavorites(["a.mp3"], false);
        Assert.Equal("c.mp3", Assert.Single(_library.Favorites()).FilePath);
    }

    [Fact]
    public void RecordPlay_FeedsHistoryRecentMostPlayedAndStatistics()
    {
        _lib.SeedThreeTracks();

        _library.RecordPlay("b.mp3");
        _library.RecordPlay("b.mp3");

        Assert.Equal(2, _library.Find("b.mp3")!.PlayCount);
        Assert.Equal("b.mp3", _library.RecentlyPlayed(10)[0].FilePath);
        Assert.Equal("b.mp3", _library.MostPlayed()[0].FilePath);
        Assert.Equal(2, _library.PlayHistory(7, 10).Count(r => r.FilePath == "b.mp3")); // 逐次播放各记一条明细
        Assert.Equal(4, _library.CountPlays(7)); // a、c 各一次 + b 两次
    }

    [Fact]
    public void Statistics_CountTracksAlbumsArtistsAndBytes()
    {
        _lib.SeedThreeTracks();

        var stats = _library.Statistics();

        Assert.Equal(3, stats.Tracks);
        Assert.Equal(2, stats.Albums);
        Assert.Equal(2, stats.Artists);
        Assert.Equal(600, stats.TotalBytes);
        Assert.Equal(3, _library.Count());
        Assert.Equal(3, _library.All().Count);
    }
}
