using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.TestSupport;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Sources;

/// <summary>搜歌源检索适配器:不支持搜歌的源给出点名的原因;同一源同一词第二次不再打接口。</summary>
public sealed class OnlineSongSearchTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task SearchAsync_StationSource_ThrowsNamingTheSource()
    {
        var station = _lib.Database.AddSource("电台", "http://radio.example/list.m3u", MusicSourceKinds.M3u);

        var error = await Assert.ThrowsAsync<MusicSourceException>(
            () => new OnlineSongSearch().SearchAsync(station, "周杰伦"));

        Assert.Equal(Tr.F(Lang.Provider.SearchNotSupportedFormat, station.Name), error.Message);
    }

    [Fact]
    public async Task SearchAsync_UnknownKind_ThrowsNamingTheKind()
    {
        var odd = _lib.Database.AddSource("怪源", "http://odd.example", "nope");

        var error = await Assert.ThrowsAsync<MusicSourceException>(
            () => new OnlineSongSearch().SearchAsync(odd, "周杰伦"));

        Assert.Equal(Tr.F(Lang.Player.UnknownSourceKindFormat, "nope"), error.Message);
    }

    [Fact]
    public async Task SearchAsync_SameSourceAndKeywordAgain_IsServedFromCache()
    {
        using var stub = new GdStub();
        var source = stub.AddSource(_lib.Database);
        var search = new OnlineSongSearch();

        var first = await search.SearchAsync(source, "周杰伦");
        var requestsAfterFirst = stub.Requests;
        var second = await search.SearchAsync(source, "周杰伦");

        Assert.Equal(["晴天", "七里香"], first.Select(song => song.Name).ToList());
        Assert.Equal(first.Select(song => song.SongId).ToList(), second.Select(song => song.SongId).ToList());
        Assert.True(requestsAfterFirst >= 1); // 第一次确实打到了假服务
        Assert.Equal(requestsAfterFirst, stub.Requests); // 第二次走缓存
    }

    [Fact]
    public async Task SearchAsync_GdSourceOverride_FlowsIntoTheWireRequest()
    {
        using var stub = new GdStub();
        var source = stub.AddSource(_lib.Database); // 落库配置没存 SourceId:请求默认回落 netease

        await new OnlineSongSearch().SearchAsync(source, "周杰伦", gdSource: "kuwo");

        Assert.Equal("kuwo", QueryOf(Assert.Single(stub.Paths))["source"]); // 标题栏选的曲库源直达请求参数
    }

    [Fact]
    public async Task SearchAsync_CacheSeparatesKeyword_AndGdSource()
    {
        using var stub = new GdStub();
        var source = stub.AddSource(_lib.Database);
        var search = new OnlineSongSearch();

        await search.SearchAsync(source, "周杰伦"); // 缓存键 (kind,url,词,netease)
        await search.SearchAsync(source, "七里香"); // 换词:新键,发请求
        await search.SearchAsync(source, "周杰伦", gdSource: "kuwo"); // 换曲库源:新键,发请求
        await search.SearchAsync(source, "周杰伦"); // 回到首发键:走缓存

        Assert.Equal(3, stub.Requests);
        Assert.Equal(2, stub.Paths.Count(path => path.Contains("source=netease")));
        Assert.Equal(1, stub.Paths.Count(path => path.Contains("source=kuwo"))); // 原型:切换后带词即重搜的缓存前提
    }

    /// <summary>把请求路径的查询串解成键值(解码 %XX 转义)。</summary>
    private static Dictionary<string, string> QueryOf(string path)
    {
        var query = path[(path.IndexOf('?') + 1)..];
        return query.Split('&')
            .Select(kv => kv.Split('=', 2))
            .ToDictionary(kv => kv[0], kv => kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : string.Empty);
    }
}
