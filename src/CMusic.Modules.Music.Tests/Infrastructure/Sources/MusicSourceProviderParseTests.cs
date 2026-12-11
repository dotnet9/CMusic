using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Sources;

/// <summary>音乐源 Provider 解析纯逻辑:RadioBrowser/GD/Music-Api 三形态 JSON。</summary>
public sealed class MusicSourceProviderParseTests
{
    [Fact]
    public void RadioBrowser_Parse_MapsNameUrlAndFirstTag()
    {
        const string json = """
            [
              { "name": "Jazz FM", "url_resolved": "http://jazz.example/stream", "tags": "jazz,smooth", "country": "UK" },
              { "name": "Broken", "url": "" }
            ]
            """;
        var stations = RadioBrowserProvider.ParseStations(json);

        Assert.Single(stations);
        Assert.Equal("Jazz FM", stations[0].Name);
        Assert.Equal("http://jazz.example/stream", stations[0].Url);
        Assert.Equal("jazz", stations[0].Group);
    }

    [Fact]
    public void GdMusic_ParseSongs_MapsIdUrlIdNameArtist()
    {
        const string json = """
            [
              { "id": "1", "url_id": "1u", "name": "晴天", "artist": ["周杰伦"], "source": "netease" },
              { "id": "2", "name": "七里香", "artist": ["周杰伦"], "source": "kuwo" }
            ]
            """;
        var songs = GdMusicProvider.ParseSongs(json, "kuwo");

        Assert.Equal(2, songs.Count);
        Assert.Equal("晴天", songs[0].Name);
        Assert.Equal("1u", songs[0].UrlId);
        Assert.Equal("netease", songs[0].SourceId);
        Assert.Equal("周杰伦", songs[0].Artist);
        // 无 url_id 回落 id。
        Assert.Equal("2", songs[1].UrlId);
    }

    [Fact]
    public void GdMusic_ParseSongs_RowWithoutSource_FallsBackToTheSelectedCatalogSource()
    {
        // 曲库源贯通(原型定稿):选中家进请求;上游没标 source 的歌归入所选家,起播解析跟着同一 id 走。
        var songs = GdMusicProvider.ParseSongs("""[{"id":"1","url_id":"1u","name":"晴天","artist":["周杰伦"]}]""", "tencent");

        Assert.Equal("tencent", Assert.Single(songs).SourceId);
    }

    [Fact]
    public void GdMusic_ParseUrl_ExtractsUrlField()
    {
        Assert.Equal("http://s/a.m3u8", GdMusicProvider.ParseUrl("""{"url":"http://s/a.m3u8"}"""));
        Assert.Null(GdMusicProvider.ParseUrl("{}"));
        Assert.Null(GdMusicProvider.ParseUrl("not-json"));
    }

    [Fact]
    public void GdMusic_EnsurePlayableUrl_EmptyAddressThrows()
    {
        // 回归:上游偶发 {"url":""},空地址必须转 MusicSourceException(失败链按单曲跳过),
        // 原样放出去会让 new Uri("") 抛 UriFormatException 逃出失败链,点击播放静默无反应。
        Assert.Equal("http://s/a.flac", GdMusicProvider.EnsurePlayableUrl("http://s/a.flac"));
        var empty = Assert.Throws<MusicSourceException>(() => GdMusicProvider.EnsurePlayableUrl(""));
        Assert.NotNull(empty);
        Assert.Throws<MusicSourceException>(() => GdMusicProvider.EnsurePlayableUrl(null));
        Assert.Throws<MusicSourceException>(() => GdMusicProvider.EnsurePlayableUrl("   "));
    }

    [Fact]
    public void MusicApi_ParseSearch_LenientFields()
    {
        const string json = """
            { "code": 0, "data": [
              { "id": "9", "title": "七里香", "singer": "周杰伦", "platform": "kuwo" }
            ] }
            """;
        var songs = MusicApiProvider.ParseSearch(json);

        Assert.Single(songs);
        Assert.Equal("七里香", songs[0].Name);
        Assert.Equal("9", songs[0].SongId);
        Assert.Equal("周杰伦", songs[0].Artist);
        Assert.Equal("kuwo", songs[0].SourceId);
    }

    [Fact]
    public void GdMusic_ParseSongs_ArtistStringAndEmptyForms()
    {
        const string json = """
            [
              { "id": "1", "url_id": "1u", "name": "晴天", "artist": "周杰伦", "source": "kuwo" },
              { "id": "2", "url_id": "2u", "name": "夜曲", "artist": [], "source": "kuwo" },
              { "id": "3", "url_id": "3u", "name": "以父之名", "artist": ["周杰伦", "Marc"], "source": "netease" },
              { "name": "无 id 行" }
            ]
            """;
        var songs = GdMusicProvider.ParseSongs(json, "kuwo");

        Assert.Equal(3, songs.Count);
        Assert.Equal("周杰伦", songs[0].Artist); // 字符串形态直取
        Assert.Equal(string.Empty, songs[1].Artist); // 空数组回落空串
        Assert.Equal("周杰伦 / Marc", songs[2].Artist); // 多歌手拼接
        // 无 id 且无 url_id 的坏行跳过。
    }

    [Fact]
    public void GdMusic_ParseSongs_MapsAlbumPicLyricIds()
    {
        const string json = """
            [
              { "id": "1", "url_id": "1u", "name": "晴天", "artist": ["周杰伦"], "source": "netease",
                "album": "叶惠美", "pic_id": "p1", "lyric_id": "l1" }
            ]
            """;
        var songs = GdMusicProvider.ParseSongs(json, "netease");

        Assert.Single(songs);
        Assert.Equal("叶惠美", songs[0].Album);
        Assert.Equal("p1", songs[0].PicId);
        Assert.Equal("l1", songs[0].LyricId);
        Assert.Equal(string.Empty, GdMusicProvider.ParseSongs("""[{"id":"2","name":"无附加字段"}]""", "netease")[0].Album);
    }

    [Fact]
    public void GdMusic_ParseLyric_ExtractsLrcText()
    {
        Assert.Equal("[00:01.00]晴天", GdMusicProvider.ParseLyric("""{"lyric":"[00:01.00]晴天"}"""));
        Assert.Null(GdMusicProvider.ParseLyric("""{"lyric":""}"""));
        Assert.Null(GdMusicProvider.ParseLyric("{}"));
        Assert.Null(GdMusicProvider.ParseLyric("not-json"));
    }

    [Fact]
    public void GdMusic_ParseUrl_DoublesAsCoverUrl()
    {
        // 封面接口与播放地址同形态({url}),ParseUrl 复用。
        Assert.Equal("https://p.example/cover.jpg",
            GdMusicProvider.ParseUrl("""{"url":"https://p.example/cover.jpg","from":"x"}"""));
    }

    [Fact]
    public void GdMusic_ParseSongs_BadJsonReturnsEmpty()
    {
        Assert.Empty(GdMusicProvider.ParseSongs("not-json", "kuwo"));
        Assert.Empty(GdMusicProvider.ParseSongs("""{"a":1}""", "kuwo"));
        Assert.Empty(GdMusicProvider.ParseSongs("[]", "kuwo"));
    }

    [Fact]
    public void GdMusic_ParseSongs_FallbackSourceWhenMissing()
    {
        var songs = GdMusicProvider.ParseSongs("""[{"id":"7","url_id":"7u","name":"稻香"}]""", "tidal");
        Assert.Single(songs);
        Assert.Equal("tidal", songs[0].SourceId);
    }

    [Fact]
    public void MusicApi_ParseSearch_NestedDataShapes()
    {
        // data.songs 嵌套(Music-Api 形态)
        var songs = MusicApiProvider.ParseSearch(
            """{"code":0,"data":{"songs":[{"id":101,"name":"花海","artists":"周杰伦"}]}}""");
        Assert.Single(songs);
        Assert.Equal("花海", songs[0].Name);
        Assert.Equal("101", songs[0].SongId); // 数字 id 取原始文本
        Assert.Equal("周杰伦", songs[0].Artist);

        // data.list 嵌套
        songs = MusicApiProvider.ParseSearch(
            """{"data":{"list":[{"songId":"x1","title":"退后","singer":"周杰伦"}]}}""");
        Assert.Single(songs);
        Assert.Equal("x1", songs[0].SongId);
        Assert.Equal("退后", songs[0].Name);
    }

    [Fact]
    public void MusicApi_ParseSearch_BadJsonReturnsEmpty()
    {
        Assert.Empty(MusicApiProvider.ParseSearch("<html>502</html>"));
        Assert.Empty(MusicApiProvider.ParseSearch(""));
    }

    [Fact]
    public void RadioBrowser_BuildM3U_StripsQuotes()
    {
        var m3u = RadioBrowserProvider.BuildM3U(
            [new RadioBrowserStation("Jazz \"FM\"", "http://jazz.example/stream", "ja\"zz")]);

        Assert.Contains("tvg-group=\"jazz\"", m3u);
        Assert.Contains("Jazz FM", m3u);
        Assert.DoesNotContain("\"FM\"", m3u);
        Assert.EndsWith("http://jazz.example/stream\n", m3u);
    }

    [Fact]
    public void RadioBrowser_ParseStations_FallsBackToCountryAndRadio()
    {
        const string json = """
            [
              { "name": "No Tags", "url_resolved": "http://a/stream", "country": "Germany" },
              { "name": "Nothing At All", "url_resolved": "http://b/stream" },
              { "url_resolved": "http://c/stream" },
              "not-an-object"
            ]
            """;
        var stations = RadioBrowserProvider.ParseStations(json);

        Assert.Equal(2, stations.Count);
        Assert.Equal("Germany", stations[0].Group);
        Assert.Equal("radio", stations[1].Group); // 无标签无国家回落 radio
    }

    [Fact]
    public void RadioBrowser_ParseStations_PrefersResolvedUrl()
    {
        const string json = """[{"name":"Dual","url":"http://raw","url_resolved":"http://resolved"}]""";
        var stations = RadioBrowserProvider.ParseStations(json);
        Assert.Equal("http://resolved", stations[0].Url);
    }

    [Fact]
    public void Kinds_IsSearchKind_MatchesCaseInsensitive()
    {
        Assert.True(MusicSourceKinds.IsSearchKind("gdmusic"));
        Assert.True(MusicSourceKinds.IsSearchKind("GDmusic"));
        Assert.True(MusicSourceKinds.IsSearchKind("musicapi"));
        Assert.False(MusicSourceKinds.IsSearchKind("m3u"));
        Assert.False(MusicSourceKinds.IsSearchKind("radio-browser"));
        Assert.False(MusicSourceKinds.IsSearchKind(null));
    }

    [Fact]
    public void Providers_Resolve_MapsKindsCaseInsensitive()
    {
        Assert.IsType<M3uSourceProvider>(MusicSourceProviders.Resolve("m3u"));
        Assert.IsType<M3uSourceProvider>(MusicSourceProviders.Resolve("M3U"));
        Assert.IsType<RadioBrowserProvider>(MusicSourceProviders.Resolve("radio-browser"));
        Assert.IsType<GdMusicProvider>(MusicSourceProviders.Resolve("gdmusic"));
        Assert.IsType<MusicApiProvider>(MusicSourceProviders.Resolve("MusicApi"));
        Assert.Null(MusicSourceProviders.Resolve("unknown-kind"));
        Assert.Null(MusicSourceProviders.Resolve(null));
    }

    [Fact]
    public void Providers_CapabilitiesPerKind()
    {
        // 站点拉取源:只拉清单不能搜歌;搜歌源反之(默认实现经接口分发)。
        IMusicSourceProvider m3u = M3uSourceProvider.Instance;
        IMusicSourceProvider rb = RadioBrowserProvider.Instance;
        IMusicSourceProvider gd = GdMusicProvider.Instance;
        IMusicSourceProvider api = MusicApiProvider.Instance;
        Assert.True(m3u.SupportsStationPull);
        Assert.False(m3u.SupportsSearch);
        Assert.True(rb.SupportsStationPull);
        Assert.False(rb.SupportsSearch);
        Assert.False(gd.SupportsStationPull);
        Assert.True(gd.SupportsSearch);
        Assert.False(api.SupportsStationPull);
        Assert.True(api.SupportsSearch);
    }

    [Fact]
    public void Config_ParamsRoundTripAndBadJsonFallback()
    {
        // 完整参数往返:kind 专属参数进库(params_json)→ 出库还原。
        var config = new MusicSourceConfig("GD音乐台", "gdmusic",
            "https://music-api.gdstudio.xyz/api.php", SourceId: "netease", Br: 320);
        var restored = MusicSourceConfig.FromSource(
            new CMusic.Infrastructure.Music.MusicSource(1, config.Name, config.Url, 0, config.Kind, config.EncodeParams()));

        Assert.Equal("netease", restored.SourceId);
        Assert.Equal(320, restored.Br);
        Assert.Equal("gdmusic", restored.Kind);

        // 空参数包(旧行):走配置默认值(而非参数包零值)。
        var legacy = MusicSourceConfig.FromSource(
            new CMusic.Infrastructure.Music.MusicSource(2, "gd", "http://x", 0, "gdmusic", ""));
        Assert.Equal(320, legacy.Br);
        Assert.Equal("standard", legacy.Quality);
        Assert.Equal("cmusic", legacy.Origin);

        // 坏 JSON 兜底同上。
        var broken = MusicSourceConfig.FromSource(
            new CMusic.Infrastructure.Music.MusicSource(3, "gd", "http://x", 0, "gdmusic", "{broken"));
        Assert.Equal("standard", broken.Quality);
    }
}
