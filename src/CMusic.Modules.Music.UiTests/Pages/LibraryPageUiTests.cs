using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.Views.Controls;
using MenuEntry = TKCode.Arc.MenuEntry;
using MenuEntryLabel = TKCode.Arc.MenuEntryLabel;
using MenuEntrySeparator = TKCode.Arc.MenuEntrySeparator;
using MenuSurface = TKCode.Arc.MenuSurface;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>本地曲库页的真实交互:点 Tab 芯片换页、点行起播、经 ⋯ 菜单收藏、点专辑卡进详情再返回。</summary>
public sealed class LibraryPageUiTests : MusicUiTests
{
    [Fact]
    public Task TabChip_Click_SwitchesTab_AndHighlightsTheChip() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        Assert.Equal(3, HeadlessUi.Visible<MusicTrackRow>(ui.Window).Count());

        var albumsChip = ButtonWithText(ui, Tr.R(Lang.Category.Albums));
        await HeadlessUi.ClickAsync(ui.Window, albumsChip);

        Assert.Equal(MusicPageState.Albums, ui.Page.Category);
        Assert.True(albumsChip.Classes.Contains("tabcur"));
        Assert.Empty(HeadlessUi.Visible<MusicTrackRow>(ui.Window)); // 歌曲行让位给专辑墙
        Assert.NotEmpty(HeadlessUi.Visible<Button>(ui.Window).Where(b => b.CommandParameter is AlbumCardViewModel));
    });

    [Fact]
    public Task Row_Click_PlaysWholeListFromThatRow_AndMarksItCurrent() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var second = HeadlessUi.Visible<MusicTrackRow>(ui.Window).ToList()[1];
        var row = Assert.IsType<MusicTrackRowViewModel>(second.DataContext);

        await HeadlessUi.ClickAsync(ui.Window, second);
        await HeadlessUi.WaitUntilAsync(() => row.IsCurrent);

        Assert.Equal("歌B", row.Title);
        Assert.Equal(3, ui.Library.NowPlaying.Queue.Count);
        Assert.Equal("歌B", ui.Library.NowPlaying.CurrentItem?.Title);
        Assert.True(row.IsCurrent); // 起播后换歌事件点亮所点行
        Assert.Equal(1, ui.Library.Database.FindTrack("b.mp3")!.PlayCount);
        Assert.StartsWith(Tr.F(Lang.Status.PlayingFormat, "歌B", "歌手一"), ui.Module.StatusLine);
    });

    [Fact]
    public Task RowMenu_FavoriteItem_TogglesFavorite() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);
        Assert.False(row.IsFavorite);
        Assert.DoesNotContain(HeadlessUi.Visible<ArcButton>(ui.Window), b => ReferenceEquals(b.Command, row.ToggleFavoriteCommand)); // 行内没有 ♡:收藏在菜单里

        await ChooseFromRowMenuAsync(ui, row, Tr.R(Lang.View.Favorite));

        Assert.True(row.IsFavorite);
        Assert.True(ui.Library.Database.FindTrack("a.mp3")!.Favorite);

        await ChooseFromRowMenuAsync(ui, row, Tr.R(Lang.View.Unfavorite)); // 同一项,按当前状态改了文案

        Assert.False(row.IsFavorite);
        Assert.False(ui.Library.Database.FindTrack("a.mp3")!.Favorite);
    });

    [Fact]
    public Task AlbumCard_Click_OpensDetail_AndBackReturnsToTheWall() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Albums);
        var card = HeadlessUi.Visible<Button>(ui.Window).First(b => b.CommandParameter is AlbumCardViewModel);
        var album = Assert.IsType<AlbumCardViewModel>(card.CommandParameter);

        await HeadlessUi.ClickAsync(ui.Window, card);

        Assert.Equal(MusicPageState.AlbumDetail, ui.Page.Category);
        Assert.Equal(album.Album, ui.Module.Detail.ContextTitle);
        Assert.Equal(album.Tracks, HeadlessUi.Visible<MusicTrackRow>(ui.Window).Count());

        var back = HeadlessUi.Visible<ArcButton>(ui.Window)
            .Single(b => ReferenceEquals(b.Command, ui.Module.Detail.DetailBackCommand));
        await HeadlessUi.ClickAsync(ui.Window, back);

        Assert.Equal(MusicPageState.Albums, ui.Page.Category);
    });

    internal static ArcButton ButtonWithText(MusicUiWindow ui, string text) =>
        HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => HeadlessUi.TextOf(b) == text);

    internal static MusicTrackRow RowControl(MusicUiWindow ui, IMusicTrackRowModel row) =>
        HeadlessUi.Visible<MusicTrackRow>(ui.Window).Single(c => ReferenceEquals(c.DataContext, row));

    /// <summary>行尾的 ⋯ 键。</summary>
    internal static ArcButton RowMenuKey(MusicUiWindow ui, IMusicTrackRowModel row) =>
        HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => ReferenceEquals(b.DataContext, row) && HeadlessUi.TextOf(b) == "⋯");

    /// <summary>点行尾的 ⋯ 打开菜单(先滚进视口:合成点击点不到视口外的键)。</summary>
    internal static async Task<MenuSurface> OpenRowMenuAsync(MusicUiWindow ui, IMusicTrackRowModel row)
    {
        var control = RowControl(ui, row);

        await HeadlessUi.ClickIntoViewAsync(ui.Window, RowMenuKey(ui, row));

        return control.Menu.IsOpen
            ? control.Menu
            : throw new InvalidOperationException("行菜单没有打开");
    }

    /// <summary>经「⋯」菜单对一行执行一项操作(收藏 / 取消收藏 / 下一首播放 …)。</summary>
    internal static async Task ChooseFromRowMenuAsync(MusicUiWindow ui, IMusicTrackRowModel row, string header)
    {
        var menu = await OpenRowMenuAsync(ui, row);
        var entry = menu.GetVisualDescendants().OfType<MenuEntry>().Single(e => e.Header?.ToString() == header);
        await HeadlessUi.ClickAsync(ui.Window, entry);
    }

    /// <summary>开着的菜单自上而下长什么样:动作与小标题是文字,分隔线是 ─。</summary>
    internal static List<string> MenuRows(MenuSurface menu) =>
        menu.GetVisualDescendants()
            .Where(v => v is MenuEntry or MenuEntryLabel or MenuEntrySeparator)
            .Select(v => v switch
            {
                MenuEntry entry => entry.Header?.ToString() ?? string.Empty,
                MenuEntryLabel label => label.Text ?? string.Empty,
                _ => "─",
            })
            .ToList();
}
