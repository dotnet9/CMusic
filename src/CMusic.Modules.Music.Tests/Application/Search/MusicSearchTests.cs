using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;
using Xunit;

namespace CMusic.Modules.Music.Tests.Application.Search;

/// <summary>搜歌用例:范围决定问哪些源、本地命中何时参与;失败 / 超时按源带着原因返回,不向外抛。</summary>
public sealed class MusicSearchTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicSearchTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    /// <summary>假搜歌端口:记下问过的源与传下去的曲库源覆盖,按源给应答(缺省回两首)。</summary>
    private sealed class FakeOnlineSearch(Func<MusicSource, Task<IReadOnlyList<OnlineSong>>>? answer = null)
        : IOnlineSongSearch
    {
        private readonly Func<MusicSource, Task<IReadOnlyList<OnlineSong>>> _answer =
            answer ?? (_ => Task.FromResult<IReadOnlyList<OnlineSong>>(TwoSongs));

        public List<long> Asked { get; } = [];

        public List<string?> AskedGdSources { get; } = [];

        public Task<IReadOnlyList<OnlineSong>> SearchAsync(MusicSource source, string keyword, string? gdSource = null)
        {
            Asked.Add(source.Id);
            AskedGdSources.Add(gdSource);
            return _answer(source);
        }
    }

    private static readonly OnlineSong[] TwoSongs =
    [
        new("netease", "1", "1u", "晴天", "周杰伦", "叶惠美"),
        new("netease", "2", "2u", "七里香", "周杰伦", "七里香"),
    ];

    private MusicSearch MakeSearch(FakeOnlineSearch online, TimeSpan? cap = null) =>
        new(_lib.Service<ITrackLibrary>(), _lib.Service<IStationDirectory>(), online, cap);

    [Fact]
    public void SearchSources_ListsOnlySearchKindSources()
    {
        var gd = _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var api = _lib.Database.AddSource("API", "http://api.example", MusicSourceKinds.MusicApi);
        _lib.Database.AddSource("电台", "http://radio.example/list.m3u", MusicSourceKinds.M3u);

        Assert.Equal([gd.Id, api.Id], MakeSearch(new FakeOnlineSearch()).SearchSources().Select(s => s.Id).ToList());
    }

    [Fact]
    public async Task SearchAsync_AllScope_MergesLocalHitsAndEverySearchSource()
    {
        var gd = _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var api = _lib.Database.AddSource("API", "http://api.example", MusicSourceKinds.MusicApi);
        _lib.Database.AddSource("电台", "http://radio.example/list.m3u", MusicSourceKinds.M3u);
        var online = new FakeOnlineSearch();

        var outcome = await MakeSearch(online).SearchAsync("歌", scope: null);

        Assert.Equal(3, outcome.Local.Count);
        Assert.Equal([gd.Id, api.Id], online.Asked);
        Assert.Equal([gd.Id, api.Id], outcome.Online.Select(answer => answer.Source.Id).ToList());
        Assert.All(outcome.Online, answer => Assert.Equal(["1", "2"], answer.Songs!.Select(song => song.SongId).ToList()));
        Assert.Equal(2, outcome.RespondedSources);
        Assert.Equal(0, outcome.FailedSources);
        Assert.False(outcome.AllSourcesFailed);
    }

    [Fact]
    public async Task SearchAsync_LocalScope_ReturnsLocalHitsWithoutAskingSources()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var online = new FakeOnlineSearch();

        var outcome = await MakeSearch(online).SearchAsync("歌", MusicSearch.LocalScope);

        Assert.Equal(3, outcome.Local.Count);
        Assert.Empty(online.Asked);
        Assert.Empty(outcome.Online);
        Assert.False(outcome.AllSourcesFailed);
    }

    [Fact]
    public async Task SearchAsync_SourceScope_AsksOnlyThatSource_AndSkipsLocalHits()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var api = _lib.Database.AddSource("API", "http://api.example", MusicSourceKinds.MusicApi);
        var online = new FakeOnlineSearch();

        var outcome = await MakeSearch(online).SearchAsync("歌", api.Id.ToString());

        Assert.Equal([api.Id], online.Asked);
        Assert.Empty(outcome.Local);
        Assert.Equal(api.Id, Assert.Single(outcome.Online).Source.Id);
    }

    [Fact]
    public async Task SearchAsync_PassesSelectedGdSource_DownToTheOnlineAdapter()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var online = new FakeOnlineSearch();

        await MakeSearch(online).SearchAsync("周杰伦", scope: null, gdSource: "netease");

        Assert.Equal(["netease"], online.AskedGdSources); // 标题栏选的曲库源一路带到适配器(gdmusic 源按它检索)
    }

    [Fact]
    public async Task SearchAsync_FailingSource_ComesBackWithReason_NotThrown()
    {
        var gd = _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        _lib.Database.AddSource("API", "http://api.example", MusicSourceKinds.MusicApi);
        var online = new FakeOnlineSearch(source => source.Id == gd.Id
            ? throw new HttpRequestException("connection refused")
            : Task.FromResult<IReadOnlyList<OnlineSong>>(TwoSongs));

        var outcome = await MakeSearch(online).SearchAsync("周杰伦", scope: null);

        Assert.Equal(1, outcome.RespondedSources);
        Assert.Equal(1, outcome.FailedSources);
        Assert.False(outcome.AllSourcesFailed);
        Assert.Equal("connection refused", outcome.FirstError);
        Assert.Null(outcome.Online.Single(answer => answer.Source.Id == gd.Id).Songs);
    }

    [Fact]
    public async Task SearchAsync_SlowSource_CountsAsTimeoutWhenCapElapses()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        var never = new TaskCompletionSource<IReadOnlyList<OnlineSong>>();
        var search = MakeSearch(new FakeOnlineSearch(_ => never.Task), cap: TimeSpan.FromMilliseconds(200));

        var outcome = await search.SearchAsync("周杰伦", scope: null);

        Assert.True(outcome.AllSourcesFailed);
        Assert.Equal(1, outcome.FailedSources);
        Assert.Equal(Tr.R(Lang.Search.Timeout), outcome.FirstError);
    }

    [Fact]
    public async Task SearchAsync_AllSourcesFailed_SetsAllSourcesFailedWithFirstReason()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", MusicSourceKinds.GdMusic);
        _lib.Database.AddSource("API", "http://api.example", MusicSourceKinds.MusicApi);
        var online = new FakeOnlineSearch(source =>
            Task.FromException<IReadOnlyList<OnlineSong>>(new MusicSourceException($"源 {source.Name} 挂了")));

        var outcome = await MakeSearch(online).SearchAsync("周杰伦", scope: null);

        Assert.True(outcome.AllSourcesFailed);
        Assert.Equal(2, outcome.FailedSources);
        Assert.Equal(0, outcome.RespondedSources);
        Assert.Equal("源 GD 挂了", outcome.FirstError);
    }

    [Fact]
    public async Task SearchAsync_NoSearchSources_IsNotAFailure()
    {
        var outcome = await MakeSearch(new FakeOnlineSearch()).SearchAsync("没有这首歌", scope: null);

        Assert.Empty(outcome.Local);
        Assert.Empty(outcome.Online);
        Assert.False(outcome.AllSourcesFailed); // 没有源不算失败:页面落空态而非错误态
        Assert.Equal(string.Empty, outcome.FirstError);
    }
}
