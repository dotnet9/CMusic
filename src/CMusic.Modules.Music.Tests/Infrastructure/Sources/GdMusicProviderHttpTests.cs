using System.Net.Http;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.TestSupport;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Sources;

/// <summary>
/// GD 音乐台四个 HTTP 接口(types=search/url/lyric/pic)的接口层用例:URL 构造(source/br/id/size/转义)、
/// 歌曲与源的回退(song.SourceId 优先、LyricId→SongId、空 PicId 不发请求)、503/429 短退避重试与
/// 其他状态码不重试、空播放地址转 MusicSourceException。全程走本地假 GD 服务,无外网依赖。
/// </summary>
public sealed class GdMusicProviderHttpTests
{
    private static readonly OnlineSong Song = new(
        SourceId: "netease", SongId: "1", UrlId: "1u", Name: "晴天", Artist: "周杰伦",
        Album: "叶惠美", PicId: "p1", LyricId: "l1");

    /// <summary>把请求路径的查询串解成键值(解码 %XX 转义)。</summary>
    private static Dictionary<string, string> QueryOf(string path)
    {
        var query = path[(path.IndexOf('?') + 1)..];
        return query.Split('&')
            .Select(kv => kv.Split('=', 2))
            .ToDictionary(kv => kv[0], kv => kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : string.Empty);
    }

    // ---------- types=search ----------

    [Fact]
    public async Task Search_RequestsCatalogSource_WithEscapedKeyword_AndTrimmedBaseUrl()
    {
        using var stub = new GdStub(); // Config 的基址自带尾斜杠:正好验证拼接时被剥掉

        var songs = await GdMusicProvider.Instance.SearchAsync(stub.Config(sourceId: "tencent"), "周杰伦 晴天&Live");

        Assert.Equal(["晴天", "七里香"], songs.Select(song => song.Name).ToList()); // 实例路径接住了响应解析
        var path = Assert.Single(stub.Paths);
        Assert.StartsWith("/?types=search", path); // 基址尾斜杠剥掉后不出现 //?types=
        var query = QueryOf(path);
        Assert.Equal("search", query["types"]);
        Assert.Equal("tencent", query["source"]); // 落库配置的曲库源进请求
        Assert.Equal("20", query["count"]);
        Assert.Equal("1", query["pages"]);
        Assert.Equal("周杰伦 晴天&Live", query["name"]); // 关键词转义往返无损(& 不截断查询串)
    }

    [Fact]
    public async Task Search_EmptyConfigSourceId_FallsBackToNetease()
    {
        using var stub = new GdStub();

        await GdMusicProvider.Instance.SearchAsync(stub.Config(sourceId: ""), "周杰伦");

        Assert.Equal("netease", QueryOf(Assert.Single(stub.Paths))["source"]); // 上游清单空回落 netease
    }

    [Fact]
    public async Task Search_RecoversFromTransient503_AfterTwoRetries()
    {
        using var stub = new GdStub { FailFirst = 2 }; // 前两个请求 503,第三个恢复

        var songs = await GdMusicProvider.Instance.SearchAsync(stub.Config(), "周杰伦");

        Assert.Equal(2, songs.Count);
        Assert.Equal(3, stub.Requests); // 首发加两次重试
    }

    [Fact]
    public async Task Search_GivesUpAfterThreeTries_WhenUpstreamKeepsFailing503()
    {
        using var stub = new GdStub { FailFirst = 3 }; // 三个请求全 503:重试预算用尽

        var error = await Assert.ThrowsAsync<MusicSourceException>(
            () => GdMusicProvider.Instance.SearchAsync(stub.Config(), "周杰伦"));
        Assert.Equal(Tr.F(Lang.Provider.FetchFailedFormat, 503, "Service Unavailable"), error.Message); // 本地化原因,不漏框架英文
        Assert.Equal(3, stub.Requests); // 不会无限重试
    }

    [Fact]
    public async Task Search_RecoversFrom429_WithOneRetry()
    {
        using var stub = new GdStub { FailFirst = 1, FailStatusCode = 429 };

        var songs = await GdMusicProvider.Instance.SearchAsync(stub.Config(), "周杰伦");

        Assert.Equal(2, songs.Count); // 429 与 503 同样进短退避重试
        Assert.Equal(2, stub.Requests);
    }

    [Fact]
    public async Task Search_DoesNotRetryOtherStatusCodes()
    {
        using var stub = new GdStub { FailFirst = 1, FailStatusCode = 404 };

        var error = await Assert.ThrowsAsync<MusicSourceException>(
            () => GdMusicProvider.Instance.SearchAsync(stub.Config(), "周杰伦"));
        Assert.Equal(Tr.F(Lang.Provider.FetchFailedFormat, 404, "Not Found"), error.Message);
        Assert.Equal(1, stub.Requests); // 404 一发即败:不是坏节点抖动,重试无意义
    }

    [Fact]
    public async Task Search_UnsupportedCatalogSource_FallsBackToNetease()
    {
        using var stub = new GdStub { RejectSource = "tencent" }; // 上游已下架腾讯(2026-12 实测)

        var songs = await GdMusicProvider.Instance.SearchAsync(stub.Config(sourceId: "tencent"), "黄龄");

        Assert.Equal(["晴天", "七里香"], songs.Select(song => song.Name).ToList()); // 回退把结果带回来
        Assert.All(songs, song => Assert.Equal("netease", song.SourceId)); // 歌曲行标真实来源
        Assert.Equal(2, stub.Paths.Count); // 先打所选源,再回退
        Assert.Contains("source=tencent", stub.Paths[0], StringComparison.Ordinal);
        Assert.Contains("source=netease", stub.Paths[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Search_UnsupportedNetease_ThrowsLocalized_NotFallingBackToItself()
    {
        using var stub = new GdStub { RejectSource = "netease" }; // 连回退源都被拒:如实失败

        var error = await Assert.ThrowsAnyAsync<MusicSourceException>(
            () => GdMusicProvider.Instance.SearchAsync(stub.Config(sourceId: "netease"), "黄龄"));

        Assert.Equal(Tr.R(Lang.Provider.GdSourceUnsupported), error.Message);
        Assert.Single(stub.Paths); // 不再对 netease 自我回退
    }

    [Fact]
    public async Task Search_SupportedSource_IsNotRejectedByUpstream()
    {
        using var stub = new GdStub { RejectSource = "tencent" };

        var songs = await GdMusicProvider.Instance.SearchAsync(stub.Config(sourceId: "netease"), "黄龄");

        Assert.Equal(2, songs.Count); // 所选源可用:单发,不回退
        Assert.Single(stub.Paths);
    }

    // ---------- types=url ----------

    [Fact]
    public async Task ResolvePlayUrl_PrefersSongSource_UsesBrAndUrlId()
    {
        using var stub = new GdStub { BodyOverride = """{"url":"http://s/a.flac"}""" };

        var url = await GdMusicProvider.Instance.ResolvePlayUrlAsync(stub.Config(sourceId: "tencent"), Song);

        Assert.Equal("http://s/a.flac", url);
        var query = QueryOf(Assert.Single(stub.Paths));
        Assert.Equal("url", query["types"]);
        Assert.Equal("netease", query["source"]); // 歌曲落库的 source 优先:选了哪家就播哪家
        Assert.Equal("320", query["br"]); // 配置默认码率档
        Assert.Equal("1u", query["id"]); // 播放地址跟 url_id 走
    }

    [Fact]
    public async Task ResolvePlayUrl_SongWithoutSource_FallsBackToConfiguredSource()
    {
        using var stub = new GdStub { BodyOverride = """{"url":"http://s/a.m3u8"}""" };
        var bare = Song with { SourceId = "" };

        await GdMusicProvider.Instance.ResolvePlayUrlAsync(stub.Config(sourceId: "kuwo"), bare);

        Assert.Equal("kuwo", QueryOf(Assert.Single(stub.Paths))["source"]);
    }

    [Fact]
    public async Task ResolvePlayUrl_ConfiguredBr_FlowsIntoRequest()
    {
        using var stub = new GdStub { BodyOverride = """{"url":"http://s/a.flac"}""" };
        var lossless = stub.Config(sourceId: "netease") with { Br = 999 };

        await GdMusicProvider.Instance.ResolvePlayUrlAsync(lossless, Song);

        Assert.Equal("999", QueryOf(Assert.Single(stub.Paths))["br"]);
    }

    [Fact]
    public async Task ResolvePlayUrl_EmptyUpstreamUrl_ThrowsMusicSourceException()
    {
        using var stub = new GdStub(); // 默认响应 {"url":null}

        var error = await Assert.ThrowsAsync<MusicSourceException>(
            () => GdMusicProvider.Instance.ResolvePlayUrlAsync(stub.Config(), Song));

        Assert.NotEmpty(error.Message); // 空地址转可展示的失败,不让 UriFormatException 逃出失败链
    }

    // ---------- types=lyric ----------

    [Fact]
    public async Task Lyric_RequestsByLyricId_AndParsesLrcText()
    {
        using var stub = new GdStub { BodyOverride = """{"lyric":"[00:01.00]晴天"}""" };

        var lyric = await GdMusicProvider.Instance.FetchLyricAsync(stub.Config(sourceId: "netease"), Song);

        Assert.Equal("[00:01.00]晴天", lyric);
        var query = QueryOf(Assert.Single(stub.Paths));
        Assert.Equal("lyric", query["types"]);
        Assert.Equal("l1", query["id"]); // 歌词接口用 lyric_id
    }

    [Fact]
    public async Task Lyric_EmptyLyricId_FallsBackToSongId()
    {
        using var stub = new GdStub { BodyOverride = """{"lyric":"[00:01.00]晴天"}""" };
        var bare = Song with { LyricId = "" };

        await GdMusicProvider.Instance.FetchLyricAsync(stub.Config(sourceId: "netease"), bare);

        Assert.Equal("1", QueryOf(Assert.Single(stub.Paths))["id"]); // 没有 lyric_id 回落歌曲 id
    }

    [Fact]
    public async Task Lyric_UpstreamWithoutLyric_ReturnsNullInsteadOfThrowing()
    {
        using var stub = new GdStub(); // 默认 {"url":null}:没有 lyric 字段

        Assert.Null(await GdMusicProvider.Instance.FetchLyricAsync(stub.Config(), Song));
    }

    // ---------- types=pic ----------

    [Fact]
    public async Task Cover_EmptyPicId_ReturnsWithoutAnyRequest()
    {
        using var stub = new GdStub();
        var bare = Song with { PicId = "" };

        Assert.Null(await GdMusicProvider.Instance.FetchCoverUrlAsync(stub.Config(), bare));
        Assert.Equal(0, stub.Requests); // 没图就不打接口
    }

    [Fact]
    public async Task Cover_RequestsPicAtSize300_AndReturnsUrl()
    {
        using var stub = new GdStub { BodyOverride = """{"url":"http://s/p1.jpg"}""" };

        var cover = await GdMusicProvider.Instance.FetchCoverUrlAsync(stub.Config(sourceId: "netease"), Song);

        Assert.Equal("http://s/p1.jpg", cover);
        var query = QueryOf(Assert.Single(stub.Paths));
        Assert.Equal("pic", query["types"]);
        Assert.Equal("300", query["size"]); // 原型缩略图档
        Assert.Equal("p1", query["id"]);
    }
}
