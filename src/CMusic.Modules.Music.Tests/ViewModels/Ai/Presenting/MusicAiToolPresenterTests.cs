using CMusic.Modules.Music.ViewModels.Ai.Presenting;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Ai.Presenting;

/// <summary>
/// 音乐工具的解说员:写操作的调用讲成一句人话(审批卡用),只读工具也讲(执行途中的工具行用);
/// 参数里没名字、JSON 坏了、不是自家的工具都不认领(对话流回落到工具名 + 参数摘要)。
/// 文案走资源,这里没注册语言插件,断言看键名。
/// </summary>
public sealed class MusicAiToolPresenterTests
{
    private readonly MusicAiToolPresenter _presenter = new();

    [Theory]
    [InlineData("play_music", "{\"query\":\"Sunset Lover\"}", "CallPlay")]
    [InlineData("play_online_music", "{\"query\":\"周杰伦\"}", "CallPlayOnline")]
    [InlineData("toggle_favorite_music", "{\"query\":\"夜曲\"}", "CallToggleFavorite")]
    [InlineData("create_playlist", "{\"name\":\"通勤路上\",\"from\":\"favorites\"}", "CallCreatePlaylist")]
    [InlineData("add_radio_source", "{\"name\":\"社区台\",\"url\":\"https://x.example/a.m3u\"}", "CallAddRadioSource")]
    [InlineData("remove_radio_source", "{\"name\":\"社区台\"}", "CallRemoveRadioSource")]
    [InlineData("queue_next", "{}", "CallQueueNext")]
    [InlineData("queue_previous", "{}", "CallQueuePrevious")]
    public void WriteCalls_AreDescribedInPlainWords(string tool, string arguments, string key)
    {
        Assert.Equal("Localization.CMusic_Music.Ai." + key, _presenter.DescribeCall(tool, arguments));
    }

    [Theory]
    [InlineData("search_music", "{\"query\":\"Tycho\",\"limit\":5}", "CallSearch")]
    [InlineData("list_radio_stations", "{\"query\":\"jazz\"}", "CallSearchStations")]
    [InlineData("list_radio_stations", "{}", "CallListStations")]
    [InlineData("list_favorite_tracks", "{}", "CallListFavorites")]
    [InlineData("music_stats", "{}", "CallStats")]
    [InlineData("music_albums", "{}", "CallListAlbums")]
    [InlineData("music_artists", "{}", "CallListArtists")]
    [InlineData("list_music_playlists", "{}", "CallListPlaylists")]
    [InlineData("queue_info", "{}", "CallQueueInfo")]
    public void ReadCalls_AreDescribedToo_ForTheTransientToolRows(string tool, string arguments, string key)
    {
        Assert.Equal("Localization.CMusic_Music.Ai." + key, _presenter.DescribeCall(tool, arguments));
    }

    [Fact]
    public void AddToPlaylist_NamesBothTheSongsAndThePlaylist()
    {
        var note = _presenter.DescribeCall("add_track_to_playlist",
            "{\"query\":\"夜曲\",\"name\":\"通勤路上\",\"limit\":3}");

        Assert.Equal(Lang.Ai.CallAddToPlaylist, note);
    }

    [Theory]
    [InlineData("delete_photos", "{\"query\":\"x\"}")]
    [InlineData("play_music", "{}")]
    [InlineData("play_music", "{\"query\":\"\"}")]
    [InlineData("play_music", "{\"query\":7}")]
    [InlineData("play_music", "not json")]
    [InlineData("search_music", "{}")]
    [InlineData("search_music", "{\"query\":\"\"}")]
    [InlineData("add_track_to_playlist", "{\"query\":\"夜曲\"}")]
    [InlineData("create_playlist", "[]")]
    public void UnknownTools_NamelessCallsAndBrokenArguments_AreNotClaimed(string tool, string arguments)
    {
        Assert.Null(_presenter.DescribeCall(tool, arguments));
    }
}
