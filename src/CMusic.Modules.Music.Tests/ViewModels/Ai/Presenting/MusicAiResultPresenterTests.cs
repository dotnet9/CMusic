using System.Text.Json;
using CMusic.Modules.Music.ViewModels.Ai.Presenting;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Ai.Presenting;

/// <summary>
/// 音乐工具的结果讲解员:搜索 / 收藏的曲目讲成「一行一首 + 播放键」,统计讲成一行概览,专辑 / 歌手 / 歌单 / 电台站点一行一条;
/// 失败回执、坏 JSON、空结果、别家的工具都不出卡。文案走资源,这里没注册语言插件,断言看键名。
/// </summary>
public sealed class MusicAiResultPresenterTests
{
    private readonly MusicAiResultPresenter _presenter = new();

    private const string ThreeTracks =
        """
        {"total":3,"tracks":[
          {"file":"a.mp3","title":"歌A","artist":"歌手一","album":"专辑一","duration_ms":180000,"favorite":false},
          {"file":"b.mp3","title":"歌B","artist":"歌手一","album":"专辑一","duration_ms":200000,"favorite":false},
          {"file":"c.mp3","title":"歌C","artist":"歌手二","album":"专辑二","duration_ms":190000,"favorite":false}
        ]}
        """;

    /// <summary>成功的工具回执:{ok:true, payload:…}。</summary>
    private static string Ok(string payload) => "{\"ok\":true,\"payload\":" + payload + "}";

    private JsonElement Args(CMusic.Shell.ViewModels.Ai.Cards.AiResultAction? action) =>
        JsonDocument.Parse(action!.ArgumentsJson).RootElement;

    [Fact]
    public void SearchResults_BecomeOneRowPerTrack_WithAPlayKeyThatCarriesTheWholeColumn()
    {
        var card = _presenter.PresentResult("search_music", Ok(ThreeTracks));

        Assert.NotNull(card);
        Assert.Equal(["歌A", "歌B", "歌C"], card.Rows.Select(r => r.Title).ToArray());
        Assert.All(card.Rows, row => Assert.Equal("♫", row.Glyph));
        var first = card.Rows[0];
        Assert.Equal("歌手一 · 专辑一", first.Subline);
        Assert.Equal(Lang.Ai.PlayKey, first.Action!.Label);
        Assert.Equal("play_music", first.Action.ToolName);
        Assert.Equal(Lang.Ai.CallPlay, first.Action.Note);

        // 播放键是一次精确到这一首的 play_music 调用:file 是自己,queue 是这一列的全部曲目(按返回顺序)
        var args = Args(first.Action);
        Assert.Equal("a.mp3", args.GetProperty("file").GetString());
        Assert.Equal(["a.mp3", "b.mp3", "c.mp3"], args.GetProperty("queue").EnumerateArray().Select(e => e.GetString()).ToArray());
        Assert.Equal("b.mp3", Args(card.Rows[1].Action).GetProperty("file").GetString());
    }

    [Fact]
    public void SearchRows_KeepOnlyTheSublinePartsThatAreThere()
    {
        var card = _presenter.PresentResult("search_music", Ok(
            """{"tracks":[{"file":"a.mp3","title":"歌A","artist":"","album":""},{"file":"b.mp3","title":"歌B","artist":"歌手一","album":""},{"file":"c.mp3","title":"歌C","artist":"","album":"专辑一"}]}"""));

        Assert.NotNull(card);
        Assert.Null(card.Rows[0].Subline);
        Assert.Equal("歌手一", card.Rows[1].Subline);
        Assert.Equal("专辑一", card.Rows[2].Subline);
    }

    [Fact]
    public void Rows_AreCappedAtSix_WhileTheQueueKeepsEveryHit()
    {
        var tracks = string.Join(",", Enumerable.Range(1, 8).Select(i =>
            $"{{\"file\":\"{i}.mp3\",\"title\":\"歌{i}\",\"artist\":\"\",\"album\":\"\"}}"));
        var card = _presenter.PresentResult("search_music", Ok($"{{\"total\":8,\"tracks\":[{tracks}]}}"));

        Assert.NotNull(card);
        Assert.Equal(MusicAiResultPresenter.MaxRows, card.Rows.Count);
        Assert.Equal(["1.mp3", "2.mp3", "3.mp3", "4.mp3", "5.mp3", "6.mp3", "7.mp3", "8.mp3"],
            Args(card.Rows[0].Action).GetProperty("queue").EnumerateArray().Select(e => e.GetString()).ToArray());
    }

    [Fact]
    public void Rows_WithoutAFile_GetNoPlayKey_AndACardNeedsAtLeastOne()
    {
        var withStray = _presenter.PresentResult("list_favorite_tracks",
            Ok("""{"tracks":[{"file":"","title":"野生的行"},{"file":"a.mp3","title":"歌A"}]}"""));
        Assert.NotNull(withStray);
        Assert.Null(withStray.Rows[0].Action);
        Assert.NotNull(withStray.Rows[1].Action);

        Assert.Null(_presenter.PresentResult("list_favorite_tracks", Ok("""{"tracks":[{"file":"","title":"野生的行"}]}""")));
    }

    [Fact]
    public void Favorites_WearAHeart_AndOnlyTheArtistUnderTheTitle()
    {
        var card = _presenter.PresentResult("list_favorite_tracks",
            Ok("""{"total":2,"tracks":[{"file":"a.mp3","title":"歌A","artist":"歌手一","album":"专辑一"},{"file":"c.mp3","title":"歌C","artist":"歌手二","album":"专辑二"}]}"""));

        Assert.NotNull(card);
        Assert.All(card.Rows, row => Assert.Equal("♡", row.Glyph));
        Assert.Equal(["歌手一", "歌手二"], card.Rows.Select(r => r.Subline).ToArray());
    }

    [Fact]
    public void Stats_BecomeASingleOverviewRow_WithoutArtOrAction()
    {
        var card = _presenter.PresentResult("music_stats",
            Ok("""{"tracks":1286,"albums":96,"artists":214,"favorites":12,"radio_sources":2,"radio_stations":40}"""));

        Assert.NotNull(card);
        var row = Assert.Single(card.Rows);
        Assert.Equal(Lang.Ai.ResultSongsFormat, row.Title);
        Assert.Equal(Lang.Ai.ResultAlbumsArtistsFormat, row.Subline);
        Assert.Null(row.Glyph);
        Assert.Null(row.Action);

        Assert.Null(_presenter.PresentResult("music_stats", Ok("""{"albums":96}"""))); // 没有曲目数就不成概览
    }

    [Theory]
    [InlineData("music_albums", """{"albums":[{"album":"专辑一","artist":"歌手一","tracks":2,"duration_ms":380000}]}""",
        "专辑一", "歌手一 · " + Lang.Ai.ResultTracksFormat, "▤")]
    [InlineData("music_artists", """{"artists":[{"name":"歌手一","tracks":2,"albums":1}]}""",
        "歌手一", Lang.Ai.ResultArtistDetailFormat, "♪")]
    [InlineData("list_music_playlists", """{"total":1,"playlists":[{"id":1,"name":"通勤","tracks":5}]}""",
        "通勤", Lang.Ai.ResultTracksFormat, "☰")]
    [InlineData("list_radio_stations", """{"total":1,"stations":[{"id":1,"name":"Jazz FM","url":"http://x/a","group":"Jazz","favorite":false}]}""",
        "Jazz FM", "Jazz", "◉")]
    public void NamedLists_BecomePlainRows_WithoutActions(string tool, string payload, string title, string subline, string glyph)
    {
        var card = _presenter.PresentResult(tool, Ok(payload));
        Assert.NotNull(card);
        var row = Assert.Single(card.Rows);

        Assert.Equal(title, row.Title);
        Assert.Equal(subline, row.Subline);
        Assert.Equal(glyph, row.Glyph);
        Assert.Null(row.Action);
    }

    [Theory]
    [InlineData("search_music", "{\"ok\":false,\"error\":\"音乐模块未就绪。\"}")]
    [InlineData("search_music", "not json")]
    [InlineData("search_music", "")]
    [InlineData("search_music", "[]")]
    [InlineData("search_music", "{\"ok\":true}")]
    [InlineData("search_music", "{\"ok\":true,\"payload\":{\"tracks\":[]}}")]
    [InlineData("music_stats", "{\"ok\":true,\"payload\":{}}")]
    [InlineData("music_albums", "{\"ok\":true,\"payload\":{\"albums\":[]}}")]
    public void FailedBrokenOrEmptyResults_MakeNoCard(string tool, string result)
    {
        Assert.Null(_presenter.PresentResult(tool, result));
    }

    [Theory]
    [InlineData("queue_info")]
    [InlineData("play_music")]
    [InlineData("search_photos")]
    [InlineData("list_albums")]
    public void OtherTools_AreNotClaimed(string tool)
    {
        Assert.Null(_presenter.PresentResult(tool, Ok("""{"tracks":[{"file":"a.mp3","title":"歌A"}]}""")));
    }
}
