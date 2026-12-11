using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.Views.Controls;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>我的收藏页的真实交互:曲库里经行的 ⋯ 菜单收藏 → 收藏页列出该行;在收藏页经同一菜单取消收藏即时出列。</summary>
public sealed class FavoritesPageUiTests : MusicUiTests
{
    [Fact]
    public Task Favorite_OnLibraryPage_ShowsUpOnFavoritesPage_AndUnfavoriteDropsIt() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).ToList()[2].DataContext);
        await LibraryPageUiTests.ChooseFromRowMenuAsync(ui, row, Tr.R(Lang.View.Favorite));

        await ui.GoToAsync(MusicPageState.Favorites);
        var listed = Assert.Single(HeadlessUi.Visible<MusicTrackRow>(ui.Window));
        var listedRow = Assert.IsType<MusicTrackRowViewModel>(listed.DataContext);
        Assert.Equal("歌C", listedRow.Title);

        await LibraryPageUiTests.ChooseFromRowMenuAsync(ui, listedRow, Tr.R(Lang.View.Unfavorite));

        Assert.Empty(HeadlessUi.Visible<MusicTrackRow>(ui.Window)); // 取消收藏:行即时出列
        Assert.True(ui.Module.Favorites.IsEmpty);
        Assert.False(ui.Library.Database.FindTrack("c.mp3")!.Favorite);
    });
}
