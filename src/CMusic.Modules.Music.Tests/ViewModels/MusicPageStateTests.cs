using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Tests.ViewModels;

/// <summary>页面分类状态:稳定键决定可见性与面包屑,曲库 Tab 与详情来路(备忘录)的行为。</summary>
public sealed class MusicPageStateTests
{
    [Fact]
    public void Constructor_LandsOnHome_WithTabsRegistered()
    {
        var page = new MusicPageState();

        Assert.Equal(MusicPageState.Home, page.Category);
        Assert.True(page.ShowHome);
        Assert.Equal([MusicPageState.Library, MusicPageState.Albums, MusicPageState.Artists, MusicPageState.MostPlayed],
            page.LibraryTabs.Select(c => c.Key).ToList());
        Assert.Equal(page.NameOf(MusicPageState.Home), page.Crumb);
    }

    [Fact]
    public void SelectTab_SwitchesCategory_AndDerivedVisibilityFollows()
    {
        var page = new MusicPageState();

        page.SelectTabCommand.Execute(MusicPageState.Albums);

        Assert.Equal(MusicPageState.Albums, page.Category);
        Assert.True(page.ShowLibrary);
        Assert.True(page.ShowAlbums);
        Assert.False(page.ShowLibrarySongs);
        Assert.False(page.ShowHome);
        Assert.Equal(MusicPageState.Library, page.PrimaryCategory);
        Assert.Equal(page.NameOf(MusicPageState.Library), page.Crumb);
        Assert.Equal(MusicPageState.Albums, Assert.Single(page.LibraryTabs, t => t.IsCurrent).Key);
    }

    [Theory]
    [InlineData(MusicPageState.AlbumDetail, true, MusicPageState.Library)]
    [InlineData(MusicPageState.ArtistDetail, false, MusicPageState.Library)]
    [InlineData(MusicPageState.PlaylistDetailPrefix + "5", true, MusicPageState.Playlists)]
    public void DetailCategories_ResolveFavoriteVisibilityAndPrimaryCategory(string category, bool showFavorite, string primary)
    {
        var page = new MusicPageState { Category = category };

        Assert.True(page.IsDetailPage);
        Assert.Equal(showFavorite, page.ShowDetailFavorite);
        Assert.Equal(primary, page.PrimaryCategory); // 侧栏点亮仍归一级目的地
        Assert.Equal(Tr.R(Lang.View.Detail), page.Crumb); // 面包屑 = 「详情」(原型 viewNames.detail,M172)
        Assert.Equal(category == MusicPageState.PlaylistDetailPrefix + "5" ? 5 : (long?)null, page.PlaylistId);
    }

    [Fact]
    public void ReturnCategory_RemembersFirstListPage_AndFallsBack()
    {
        var page = new MusicPageState { Category = MusicPageState.Artists };

        page.RememberReturn();
        page.Category = MusicPageState.AlbumDetail;
        Assert.Equal(MusicPageState.Artists, page.ReturnCategory);

        page.RememberReturn(); // 从详情进另一张详情:最初的来路保留
        page.Category = MusicPageState.ArtistDetail;
        Assert.Equal(MusicPageState.Artists, page.ReturnCategory);

        page.Category = page.ReturnCategory;
        Assert.Equal(MusicPageState.Artists, page.Category);
    }

    [Theory]
    [InlineData(MusicPageState.AlbumDetail, MusicPageState.Library)]
    [InlineData(MusicPageState.PlaylistDetailPrefix + "1", MusicPageState.Playlists)]
    public void ReturnCategory_WithoutHistory_FallsBackToMatchingList(string category, string fallback)
    {
        var page = new MusicPageState { Category = category };

        Assert.Equal(fallback, page.ReturnCategory);
    }

    [Fact]
    public void RefreshNames_RebuildsRegistry_KeepingKeysAndSelection()
    {
        var page = new MusicPageState();
        page.SelectTabCommand.Execute(MusicPageState.Artists);

        page.RefreshNames();

        Assert.Equal(MusicPageState.Artists, page.Category);
        Assert.Equal(MusicPageState.Artists, Assert.Single(page.LibraryTabs, t => t.IsCurrent).Key);
        Assert.Equal(10, page.CategoryChips.Count);
        Assert.Equal(MusicPageState.Radio, page.CategoryChips[^1].Key);
    }

    [Fact]
    public void PlaylistIdOf_ParsesOnlyPlaylistDetailKeys()
    {
        Assert.Equal(7, MusicPageState.PlaylistIdOf(MusicPageState.PlaylistDetailPrefix + "7"));
        Assert.Null(MusicPageState.PlaylistIdOf(MusicPageState.PlaylistDetailPrefix + "abc"));
        Assert.Null(MusicPageState.PlaylistIdOf(MusicPageState.AlbumDetail));
    }
}
