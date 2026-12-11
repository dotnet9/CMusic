using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using Lang = CMusic.Modules.Music.Localization.Language;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>
/// 搜歌结果 → 结果行:本地行在前(带时长、带曲目),其后按源顺序接在线行;失败 / 超时的源没有行;
/// 行带 ⋯ 菜单——本地行照原型(下一首播放 / 查看专辑 / 查看歌手 / 添加到歌单),在线行只有「下一首播放」。
/// </summary>
public sealed class SearchResultRowsTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public SearchResultRowsTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    private static readonly MusicSource Unreachable =
        new(7, "GD", "http://127.0.0.1:9/api.php", 0, "gdmusic");

    [Fact]
    public void Build_PutsLocalRowsFirst_ThenOnlineRowsPerSource_SkippingFailedSources()
    {
        var local = _lib.Service<ITrackLibrary>().Search("歌", 50);
        var failed = new MusicSource(8, "API", "http://127.0.0.1:9", 0, "musicapi");
        var outcome = new SongSearchResult(local,
        [
            new SourceAnswer(Unreachable, [new OnlineSong("netease", "1", "1u", "晴天", "周杰伦", "叶惠美")], string.Empty),
            new SourceAnswer(failed, null, "连接超时"),
        ]);

        var rows = SearchResultRows.Build(outcome, _lib.Service<MusicLibraryRoot>(), _ => { }, _ => { }, NoLibrary).ToList();

        Assert.Equal(4, rows.Count);
        Assert.Equal(["01", "02", "03", "04"], rows.Select(r => r.Number).ToList());
        Assert.All(rows.Take(3), row =>
        {
            Assert.True(row.IsLocal);
            Assert.NotNull(row.Track);
            Assert.Null(row.Online);
            Assert.NotEqual(string.Empty, row.Duration);
        });

        var online = rows[3];
        Assert.False(online.IsLocal);
        Assert.Null(online.Track);
        Assert.Equal("晴天", online.Title);
        Assert.Equal("周杰伦 · 叶惠美", online.Subline);
        Assert.Equal(NowPlayingKinds.Online, online.Item.Kind);
        Assert.Equal("http://127.0.0.1:9/api.php", online.Online!.Value.Config.Url);
        Assert.Equal("1", online.Online.Value.Song.SongId);
    }

    [Fact]
    public void Build_WiresPlayAndQueueNextBackToTheRow()
    {
        var played = new List<SearchResultRowViewModel>();
        var queued = new List<SearchResultRowViewModel>();
        var outcome = new SongSearchResult([], [new SourceAnswer(Unreachable,
            [new OnlineSong("netease", "1", "1u", "晴天", "周杰伦", "叶惠美")], string.Empty)]);

        var row = Assert.Single(SearchResultRows.Build(outcome, _lib.Service<MusicLibraryRoot>(), played.Add, queued.Add, NoLibrary));

        row.PlayCommand.Execute(null);
        row.QueueNextCommand.Execute(null);

        Assert.Equal([row], played);
        Assert.Equal([row], queued);
    }

    [Fact]
    public async Task LocalRowMenu_FollowsThePrototype_AndRoutesThroughTheLibraryActions()
    {
        var library = new RecordingLibraryActions();
        var outcome = new SongSearchResult(_lib.Service<ITrackLibrary>().Search("歌A", 50), []);

        var row = Assert.Single(SearchResultRows.Build(outcome, _lib.Service<MusicLibraryRoot>(), _ => { }, _ => { }, library));

        Assert.Equal( // 原型 .ctxmenu:下一首播放 · 查看专辑 · 查看歌手 ─ 添加到歌单:各歌单(产品多一手「＋ 新歌单」)
        [
            Lang.View.PlayNext, Lang.View.ViewAlbum, Lang.View.ViewArtist, "─",
            Lang.View.AddToPlaylist, "夜听", Lang.View.NewPlaylistItem,
        ], row.MenuItems.Select(Describe).ToList());

        row.ViewAlbumCommand.Execute(null);
        row.ViewArtistCommand.Execute(null);
        await row.AddToPlaylistCommand.ExecuteAsync(new PlaylistCardViewModel(7, "夜听", 0, null));
        await row.CreatePlaylistAndAddCommand.ExecuteAsync("通勤");

        Assert.Equal(["专辑:a.mp3", "歌手:歌手一", "加进歌单:7 a.mp3", "新建歌单:通勤 a.mp3"], library.Calls);
    }

    [Fact]
    public void OnlineRowMenu_OnlyOffersPlayNext()
    {
        var outcome = new SongSearchResult([], [new SourceAnswer(Unreachable,
            [new OnlineSong("netease", "1", "1u", "晴天", "周杰伦", "叶惠美")], string.Empty)]);

        var row = Assert.Single(SearchResultRows.Build(outcome, _lib.Service<MusicLibraryRoot>(), _ => { }, _ => { }, NoLibrary));

        Assert.True(row.HasActions); // 在线行也有 ⋯ 键
        Assert.Equal([Lang.View.PlayNext], row.MenuItems.Select(Describe).ToList());
    }

    private static IMusicLibraryActions NoLibrary => new RecordingLibraryActions();

    /// <summary>菜单条目的可读形态:动作 / 小标题 = 文字,分隔线 = ─。</summary>
    private static string Describe(TrackMenuEntry entry) => entry switch
    {
        TrackMenuSeparator => "─",
        TrackMenuHeading heading => heading.Header,
        TrackMenuAction action => action.Header,
        _ => string.Empty,
    };
}
