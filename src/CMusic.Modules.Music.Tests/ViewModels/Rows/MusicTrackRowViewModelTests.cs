using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Rows;

/// <summary>曲目行(原型 .track)的展示逻辑:相对时间桶、时长格式、副行,以及「⋯」菜单有哪些项。</summary>
public sealed class MusicTrackRowViewModelTests
{
    private static MusicTrackRowViewModel NewRow(MusicTrack track) =>
        new(track, static _ => { }, static (_, _) => { });

    private static MusicTrack Track(bool favorite = false) =>
        TrackSeed.Create("a.mp3", "歌A", "歌手", "专辑") with { Favorite = favorite };

    [Fact]
    public void FormatLastPlayed_RelativeBuckets()
    {
        var now = new DateTime(2026, 12, 3, 20, 0, 0);
        var offset = TimeZoneInfo.Local.GetUtcOffset(now.Date);
        static long Unix(DateTime local, TimeSpan offset) => new DateTimeOffset(local, offset).ToUnixTimeSeconds();

        Assert.StartsWith("Localization.CMusic_Music.Summary.LastToday",
            MusicTrackRowViewModel.FormatLastPlayed(Unix(now.Date.AddHours(14).AddMinutes(5), offset), now));
        Assert.StartsWith("Localization.CMusic_Music.Summary.LastYesterday",
            MusicTrackRowViewModel.FormatLastPlayed(Unix(now.Date.AddDays(-1).AddHours(23).AddMinutes(58), offset), now));
        Assert.StartsWith("Localization.CMusic_Music.Summary.LastDays",
            MusicTrackRowViewModel.FormatLastPlayed(Unix(now.Date.AddDays(-3).AddHours(9), offset), now));
        Assert.Equal(string.Empty, MusicTrackRowViewModel.FormatLastPlayed(0));
    }

    [Theory]
    [InlineData(0, "--:--")]
    [InlineData(-5, "--:--")]
    [InlineData(180_000, "03:00")]
    [InlineData(3_661_000, "61:01")]
    public void FormatDuration_CoversEmptyAndLongTracks(long ms, string expected)
    {
        Assert.Equal(expected, MusicTrackRowViewModel.FormatDuration(ms));
    }

    [Fact]
    public void Subline_JoinsArtistAndAlbum_HidingUnknownAlbum()
    {
        var known = NewRow(TrackSeed.Create("a.mp3", "歌A", "歌手", "专辑"));
        var unknown = NewRow(TrackSeed.Create("b.mp3", "歌B", "歌手", MusicTrackRowViewModel.UnknownAlbum));

        Assert.Equal("歌手 · 专辑", known.Subline);
        Assert.Equal("歌手", unknown.Subline);
        Assert.Equal(string.Empty, unknown.AlbumText);
        Assert.Equal("03:00", known.Duration);
        Assert.Equal("♡", known.FavoriteGlyph);
    }

    [Fact]
    public void Row_WithoutActions_HasNoLibraryMenu()
    {
        var row = NewRow(Track());

        Assert.False(row.HasActions);
        Assert.False(row.CanEditPlaylist);
        Assert.Empty(row.PlaylistChoices);
    }

    [Fact]
    public void FavoriteItem_ExistsOnlyWhenTheListSupportsFavorites_AndFlipsWithTheState()
    {
        var noFavorites = new MusicTrackRowViewModel(Track(), static _ => { }, null, new FakeRowActions());
        Assert.False(noFavorites.CanToggleFavorite);
        Assert.Equal(Lang.View.PlayNext, Describe(noFavorites.MenuItems[0])); // 不能收藏的列表:菜单直接从「下一首播放」开始

        MusicTrackRowViewModel row = null!;
        row = new MusicTrackRowViewModel(Track(), static _ => { }, (r, favorite) => r.Track = r.Track with { Favorite = favorite });
        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Assert.True(row.CanToggleFavorite);
        Assert.Equal(Lang.View.Favorite, Describe(row.MenuItems[0]));

        row.ToggleFavoriteCommand.Execute(null); // 列表落库并回写展示态

        Assert.True(row.IsFavorite);
        Assert.Equal(Lang.View.Unfavorite, Describe(row.MenuItems[0]));
        Assert.Contains(nameof(row.MenuItems), raised); // 菜单整体重装:开着的菜单文案跟着变
    }

    [Fact]
    public void Menu_FollowsThePrototype_PlayNextAlbumArtistThenPlaylistsUnderAHeading()
    {
        var row = new MusicTrackRowViewModel(Track(), static _ => { }, null, new FakeRowActions());

        Assert.Equal(
        [
            Lang.View.PlayNext,
            Lang.View.ViewAlbum,
            Lang.View.ViewArtist,
            "─",
            Lang.View.AddToPlaylist,
            Lang.View.NewPlaylistItem,
        ], row.MenuItems.Select(Describe).ToList());
        Assert.IsType<TrackMenuHeading>(row.MenuItems[4]); // 「添加到歌单」只是分组小标题
        Assert.Same(row.QueueNextCommand, Assert.IsType<TrackMenuAction>(row.MenuItems[0]).Command);
    }

    [Fact]
    public void Menu_PutsTheFavoriteItemOnTop_WhenTheListSupportsFavorites()
    {
        var row = new MusicTrackRowViewModel(Track(), static _ => { }, static (_, _) => { }, new FakeRowActions());

        var first = Assert.IsType<TrackMenuAction>(row.MenuItems[0]);

        Assert.Equal(Lang.View.Favorite, first.Header);
        Assert.Same(row.ToggleFavoriteCommand, first.Command);
        Assert.IsType<TrackMenuSeparator>(row.MenuItems[1]);
        Assert.Equal(Lang.View.PlayNext, Describe(row.MenuItems[2])); // 之后与不带收藏的菜单相同
    }

    [Fact]
    public void Menu_InAPlaylistDetail_AddsReorderingRightAfterTheNavigationItems()
    {
        var row = new MusicTrackRowViewModel(Track(), static _ => { }, null, new FakeRowActions { InPlaylistDetail = true });

        Assert.Equal(
            [Lang.View.PlayNext, Lang.View.ViewAlbum, Lang.View.ViewArtist, "─", Lang.View.MoveUp, Lang.View.MoveDown,
                Lang.View.RemoveFromPlaylistRow, "─", Lang.View.AddToPlaylist],
            row.MenuItems.Take(9).Select(Describe).ToList());
    }

    [Fact]
    public void Menu_ListsEveryPlaylistUnderTheHeading_AsACommandWithThatPlaylist()
    {
        var night = new PlaylistCardViewModel(7, "夜听", 3, null);
        var commute = new PlaylistCardViewModel(8, "通勤", 5, null);
        var row = new MusicTrackRowViewModel(Track(), static _ => { }, null,
            new FakeRowActions { PlaylistList = [night, commute] });

        var playlistEntries = row.MenuItems.OfType<TrackMenuAction>().Where(entry => entry.Parameter is PlaylistCardViewModel).ToList();

        Assert.Equal(["夜听", "通勤"], playlistEntries.Select(entry => entry.Header).ToList());
        Assert.All(playlistEntries, entry => Assert.Same(row.AddToPlaylistCommand, entry.Command));
        Assert.Equal([night, commute], playlistEntries.Select(entry => entry.Parameter).ToList());
    }

    [Fact]
    public void NewPlaylistItem_AsksForANameFirst_SoTheRowIsNotBoundStraightToTheCommand()
    {
        var row = new MusicTrackRowViewModel(Track(), static _ => { }, null, new FakeRowActions());
        var entry = Assert.IsType<TrackMenuAction>(row.MenuItems[^1]);

        Assert.Equal(new TrackMenuPrompt(Lang.View.NewPlaylistPlaceholder, Lang.View.CreatePlaylist), entry.Prompt);
        Assert.Same(row.CreatePlaylistAndAddCommand, entry.Command);
        Assert.Null(entry.DirectCommand); // 行视图先弹输入框,问到的名字再交给命令
        Assert.Same(row.QueueNextCommand, Assert.IsType<TrackMenuAction>(row.MenuItems[0]).DirectCommand); // 普通项直接绑命令
    }

    /// <summary>菜单条目的可读形态:动作 / 小标题 = 文字,分隔线 = ─。</summary>
    private static string Describe(TrackMenuEntry entry) => entry switch
    {
        TrackMenuSeparator => "─",
        TrackMenuHeading heading => heading.Header,
        TrackMenuAction action => action.Header,
        _ => string.Empty,
    };

    /// <summary>菜单动作的假实现:只记状态,不做实事(行 VM 只认它的属性)。</summary>
    private sealed class FakeRowActions : IMusicTrackRowActions
    {
        public bool InPlaylistDetail { get; init; }

        public List<PlaylistCardViewModel> PlaylistList { get; init; } = [];

        public IReadOnlyList<PlaylistCardViewModel> Playlists => PlaylistList;

        public bool CanEditPlaylist => InPlaylistDetail;

        public void QueueNext(MusicTrackRowViewModel row)
        {
        }

        public void ViewAlbum(MusicTrackRowViewModel row)
        {
        }

        public void ViewArtist(MusicTrackRowViewModel row)
        {
        }

        public Task AddToPlaylistAsync(MusicTrackRowViewModel row, long playlistId) => Task.CompletedTask;

        public Task RemoveFromPlaylistAsync(MusicTrackRowViewModel row) => Task.CompletedTask;

        public Task MoveInPlaylistAsync(MusicTrackRowViewModel row, int direction) => Task.CompletedTask;

        public Task CreatePlaylistAndAddAsync(MusicTrackRowViewModel row, string name) => Task.CompletedTask;
    }
}
