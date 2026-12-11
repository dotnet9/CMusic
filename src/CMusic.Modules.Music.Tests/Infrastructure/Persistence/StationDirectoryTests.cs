using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Infrastructure.Persistence;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Persistence;

/// <summary>电台目录端口适配器:源增删查重、站点入库与收藏。</summary>
public sealed class StationDirectoryTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly IStationDirectory _directory;

    public StationDirectoryTests()
    {
        _directory = new StationDirectory(_lib.Database);
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void HasSource_MatchesKindCaseInsensitivelyAndUrlExactly()
    {
        _directory.AddSource("GD", "http://gd.example/api.php", "gdmusic", string.Empty);

        Assert.True(_directory.HasSource("gdmusic", "http://gd.example/api.php"));
        Assert.True(_directory.HasSource("GDMUSIC", "http://gd.example/api.php"));
        Assert.False(_directory.HasSource("m3u", "http://gd.example/api.php"));
        Assert.False(_directory.HasSource("gdmusic", "http://other.example/api.php"));
        Assert.False(_directory.HasSource("gdmusic", "http://gd.example/api.php/"));
    }

    [Fact]
    public void SaveStations_UpsertsBySourceAndUrl()
    {
        var source = _directory.AddSource("电台", "http://radio.example/list.m3u", "m3u", string.Empty);

        Assert.Equal(2, _directory.SaveStations(
        [
            new StationLink("Jazz FM", "http://jazz/stream", "jazz", source.Id),
            new StationLink("Pop FM", "http://pop/stream", "pop", source.Id),
        ]));
        Assert.Equal(0, _directory.SaveStations(
            [new StationLink("Jazz FM 改名", "http://jazz/stream", "music", source.Id)]));
        Assert.Equal(2, _directory.Stations().Count);
        Assert.Equal("music", _directory.Stations().Single(s => s.Url == "http://jazz/stream").Group);
    }

    [Fact]
    public void SetFavorite_FeedsFavoriteStations()
    {
        var source = _directory.AddSource("电台", "http://radio.example/list.m3u", "m3u", string.Empty);
        _directory.SaveStations([new StationLink("Jazz FM", "http://jazz/stream", "jazz", source.Id)]);
        var station = _directory.Stations()[0];

        Assert.True(_directory.SetFavorite(station.Id, true));
        Assert.Equal("Jazz FM", Assert.Single(_directory.FavoriteStations()).Name);

        _directory.SetFavorite(station.Id, false);
        Assert.Empty(_directory.FavoriteStations());
    }

    [Fact]
    public void RemoveSource_DropsItFromDirectory()
    {
        var source = _directory.AddSource("电台", "http://radio.example/list.m3u", "m3u", string.Empty);

        _directory.RemoveSource(source.Id);

        Assert.Empty(_directory.Sources());
    }

    [Fact]
    public void RemoveDuplicates_MergesSameKindAndUrl()
    {
        _directory.AddSource("一号", "http://radio.example/list.m3u", "m3u", string.Empty);
        _directory.AddSource("二号", "http://radio.example/list.m3u", "m3u", string.Empty);

        Assert.Equal(1, _directory.RemoveDuplicates());
        Assert.Equal("一号", Assert.Single(_directory.Sources()).Name); // 保留最早一条
        Assert.Equal(0, _directory.RemoveDuplicates());
    }
}
