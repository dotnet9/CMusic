using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Shell.Views;
using TKCode.Arc;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 曲目行(原型 .track)的版式与交互:来源列已移除(原型定稿:6 列,列表只显示音乐内容)、行尾是 ⋯ 与 ▶(没有 ♡)、播放中的行标题落品牌色且缩略图铺淡底 ♫ 徽标;
/// ⋯ 键与右键弹的是 Arc 菜单(应用只挂 Arc 主题,原生 ContextMenu 没有模板画不出来),内容与原型 .ctxmenu 一致;
/// 首页的行也有 ⋯ 菜单;搜歌结果行播放时是同一套高亮。
/// </summary>
public sealed class TrackRowUiTests : MusicUiTests
{
    private static readonly Color Accent = Color.FromArgb(0xFF, 0xE8, 0x55, 0x70);
    private static readonly Color BadgeFill = Color.FromArgb(0x33, 0xE8, 0x55, 0x70); // 原型 .thumb .eq 的 #e8557033

    [Fact]
    public Task TheSourceColumn_IsGone_WhileTheAlbumStaysInTheSubline() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var rows = HeadlessUi.Visible<MusicTrackRow>(ui.Window).ToList();
        var texts = rows.SelectMany(Texts).ToList();

        Assert.DoesNotContain(Tr.R(Lang.Category.LocalLibrary), texts); // 来源列已移除:行内不再出现「本地曲库」
        Assert.Contains("歌手一 · 专辑一", texts); // 专辑在副行里
        Assert.DoesNotContain("专辑一", texts);   // 不再单占一列
    });

    [Fact]
    public Task TheRowTail_IsAMoreKeyAndAPlayKey_NoHeart() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);
        var keys = HeadlessUi.Visible<ArcButton>(ui.Window).Where(b => ReferenceEquals(b.DataContext, row)).ToList();

        Assert.Equal(2, keys.Count);
        Assert.Contains(keys, b => HeadlessUi.TextOf(b) == "⋯");
        Assert.Contains(keys, b => ReferenceEquals(b.Command, row.PlayCommand));
        Assert.DoesNotContain(keys, b => ReferenceEquals(b.Command, row.ToggleFavoriteCommand)); // 收藏在 ⋯ 菜单里
    });

    [Fact]
    public Task ThePlayKey_PlaysTheListFromThatRow() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var second = HeadlessUi.Visible<MusicTrackRow>(ui.Window).ToList()[1];
        var row = Assert.IsType<MusicTrackRowViewModel>(second.DataContext);
        var playKey = HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => ReferenceEquals(b.DataContext, row) && ReferenceEquals(b.Command, row.PlayCommand));

        await HeadlessUi.ClickAsync(ui.Window, playKey);
        await HeadlessUi.WaitUntilAsync(() => row.IsCurrent);

        Assert.Equal("歌B", ui.Library.NowPlaying.CurrentItem?.Title);
        Assert.Equal(3, ui.Library.NowPlaying.Queue.Count);
    });

    [Fact]
    public Task TheCurrentRow_TurnsItsTitleAccent_AndFillsTheThumbWithABadge() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var control = HeadlessUi.Visible<MusicTrackRow>(ui.Window).First();
        var row = Assert.IsType<MusicTrackRowViewModel>(control.DataContext);
        var shell = control.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("trackrow"));
        var thumb = control.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("thumb"));
        var badge = control.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("nowbadge"));
        var title = control.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("tracktitle"));

        Assert.DoesNotContain("trackcurrent", shell.Classes);
        Assert.False(badge.IsEffectivelyVisible);
        Assert.NotEqual(Accent, ColorOf(title.Foreground));

        row.IsCurrent = true; // 换歌事件点亮这一行
        ui.Window.UpdateLayout(); // 徽标刚显示,先量一遍版面

        Assert.Contains("trackcurrent", shell.Classes);
        Assert.Equal(Accent, ColorOf(title.Foreground));
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Equal(thumb.Bounds.Width, badge.Bounds.Width, 0.5); // 铺满缩略图(原型 .eq 的 inset:0),不是浮在中间的小圆片
        Assert.Equal(thumb.Bounds.Height, badge.Bounds.Height, 0.5);
        Assert.Equal(BadgeFill, ColorOf(badge.Background));
        Assert.Equal(Accent, ColorOf(badge.GetVisualDescendants().OfType<TextBlock>().First().Foreground));
    });

    [Fact]
    public Task TheMoreKey_OpensTheArcMenu_FromTheKey_WithoutStartingPlayback() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);
        var key = LibraryPageUiTests.RowMenuKey(ui, row);

        var menu = await LibraryPageUiTests.OpenRowMenuAsync(ui, row);

        Assert.True(menu.IsOpen);
        Assert.Empty(ui.Library.NowPlaying.Queue); // 点的是菜单键,不算「点行即播」
        Assert.Equal( // 原型 .ctxmenu:下一首播放 / 查看专辑 / 查看歌手 ─ 添加到歌单(小标题)…;收藏是产品比原型多的一手,置顶
        [
            Tr.R(Lang.View.Favorite), "─",
            Tr.R(Lang.View.PlayNext), Tr.R(Lang.View.ViewAlbum), Tr.R(Lang.View.ViewArtist), "─",
            Tr.R(Lang.View.AddToPlaylist), Tr.R(Lang.View.NewPlaylistItem),
        ], LibraryPageUiTests.MenuRows(menu));
        Assert.All(menu.GetVisualDescendants().OfType<MenuEntry>(), entry => Assert.True(entry.Bounds.Height >= 34)); // 真画出来了(原生菜单量出来是 0×0)

        var keyBox = BoundsInWindow(key, ui.Window);
        var menuBox = BoundsInWindow(menu, ui.Window);
        Assert.InRange(menuBox.Top, keyBox.Top, keyBox.Bottom);                 // 在点击处(原型在点击坐标弹)
        Assert.InRange(menuBox.Right, keyBox.Left, keyBox.Right + 2);          // 右边放不下时贴着键的右沿往左让
        Assert.True(menuBox.Left >= 0 && menuBox.Right <= ui.Window.Bounds.Width, $"菜单没有出窗口:{menuBox}");
    });

    [Fact]
    public Task RowMenu_RightClickOpensItAtThePointer_AndEscapeClosesIt() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var control = HeadlessUi.Visible<MusicTrackRow>(ui.Window).ToList()[1];
        var row = Assert.IsType<MusicTrackRowViewModel>(control.DataContext);
        var root = control.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("trackrow"));

        await HeadlessUi.RightClickAsync(ui.Window, root);

        Assert.True(control.Menu.IsOpen);
        Assert.Empty(ui.Library.NowPlaying.Queue); // 右键只弹菜单
        var pointer = BoundsInWindow(root, ui.Window).Center;
        var menuBox = BoundsInWindow(control.Menu, ui.Window);
        Assert.InRange(menuBox.Left, pointer.X - 2, pointer.X + 2); // 在指针处
        Assert.InRange(menuBox.Top, pointer.Y - 2, pointer.Y + 2);
        Assert.Contains(Tr.R(Lang.View.PlayNext), LibraryPageUiTests.MenuRows(control.Menu));

        PressEscape(ui.Window);
        await HeadlessUi.WaitUntilAsync(() => !control.Menu.IsOpen);

        Assert.False(control.Menu.IsOpen);
    });

    [Fact]
    public Task RowMenu_ClosesOnAnOutsideClick() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);
        var menu = await LibraryPageUiTests.OpenRowMenuAsync(ui, row);

        await HeadlessUi.ClickAtAsync(ui.Window, (Control)ui.Window.Content!, new Point(6, 6)); // 页面左上角的空白处

        Assert.False(menu.IsOpen);
    });

    [Fact]
    public Task RowMenu_NewPlaylist_AsksForAName_AndAddsTheTrackToTheNewPlaylist() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);
        var menu = await LibraryPageUiTests.OpenRowMenuAsync(ui, row);
        var entry = menu.GetVisualDescendants().OfType<MenuEntry>().Single(e => e.Header?.ToString() == Tr.R(Lang.View.NewPlaylistItem));

        await HeadlessUi.ClickAsync(ui.Window, entry);

        var prompt = await WaitForPromptAsync(ui);
        Assert.False(menu.IsOpen); // 先关菜单再问
        Assert.Equal(Tr.R(Lang.View.NewPlaylistPlaceholder), prompt.Title);
        await HeadlessUi.TypeIntoAsync(prompt, HeadlessUi.Visible<TextBox>(prompt).Single(), "夜听");
        var ok = HeadlessUi.Visible<ArcButton>(prompt).Single(b => HeadlessUi.TextOf(b) == Tr.R(Lang.View.CreatePlaylist));
        await HeadlessUi.ClickAsync(prompt, ok);
        await HeadlessUi.WaitUntilAsync(() => ui.Window.OwnedWindows.OfType<PromptWindow>().Any() is false);

        var created = Assert.Single(ui.Library.Database.GetPlaylists(), playlist => playlist.Name == "夜听");
        Assert.Equal("a.mp3", Assert.Single(ui.Library.Database.GetPlaylistTracks(created.Id)).FilePath);
    });

    [Fact]
    public Task RowsOnTheHomePage_HaveTheMoreKey_WithFavoriteAsItsFirstItem() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var row = Assert.IsType<MusicTrackRowViewModel>(HeadlessUi.Visible<MusicTrackRow>(ui.Window).First().DataContext);

        var menu = await LibraryPageUiTests.OpenRowMenuAsync(ui, row);

        var rows = LibraryPageUiTests.MenuRows(menu);
        Assert.Equal(Tr.R(Lang.View.Favorite), rows[0]);
        Assert.Contains(Tr.R(Lang.View.PlayNext), rows);
    });

    [Fact]
    public Task SearchResults_GetTheSameHighlightWhenPlaying() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Search);
        await ui.SearchAsync("歌");
        var row = ui.Module.Search.SearchResults[1];
        var rowBorder = HeadlessUi.Visible<Border>(ui.Window).First(b => b.Classes.Contains("trackrow") && ReferenceEquals(b.DataContext, row));
        var thumb = rowBorder.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("thumb"));
        var badge = rowBorder.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("nowbadge"));
        var title = rowBorder.GetVisualDescendants().OfType<TextBlock>().First(t => t.Classes.Contains("tracktitle"));
        Assert.DoesNotContain("trackcurrent", rowBorder.Classes);
        Assert.False(badge.IsEffectivelyVisible);

        row.IsCurrent = true;
        ui.Window.UpdateLayout(); // 徽标刚显示,先量一遍版面

        Assert.Contains("trackcurrent", rowBorder.Classes);
        Assert.Equal(Accent, ColorOf(title.Foreground));
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Equal(BadgeFill, ColorOf(badge.Background));
        Assert.Equal(thumb.Bounds.Width, badge.Bounds.Width, 0.5); // 与曲库行一样铺满缩略图
        Assert.Equal(thumb.Bounds.Height, badge.Bounds.Height, 0.5);
    });

    [Fact]
    public Task SearchRows_UseTheSameRowControl_AndLocalRowsGetThePrototypeMenu() => Ui(async () =>
    {
        using var stub = new GdStub();
        using var ui = new MusicUiWindow();
        stub.AddSource(ui.Library.Database);
        await ui.GoToAsync(MusicPageState.Search);
        await ui.SearchAsync("歌"); // 本地命中 3 首 + 假源回的 2 首
        var search = ui.Module.Search;

        Assert.Equal(5, search.SearchResults.Count);
        Assert.Equal(5, HeadlessUi.Visible<MusicTrackRow>(ui.Window).Count()); // 搜歌行就是曲目行控件:一份版式、一套样式、同一张菜单

        var local = search.SearchResults[0];
        var localMenu = await LibraryPageUiTests.OpenRowMenuAsync(ui, local);
        Assert.Equal( // 本地行照原型 .ctxmenu:下一首播放 · 查看专辑 · 查看歌手 ─ 添加到歌单(产品多一手「＋ 新歌单」)
            [Tr.R(Lang.View.PlayNext), Tr.R(Lang.View.ViewAlbum), Tr.R(Lang.View.ViewArtist), "─",
                Tr.R(Lang.View.AddToPlaylist), Tr.R(Lang.View.NewPlaylistItem)],
            LibraryPageUiTests.MenuRows(localMenu));
        await LibraryPageUiTests.ChooseFromRowMenuAsync(ui, local, Tr.R(Lang.View.ViewAlbum));

        Assert.Equal(MusicPageState.AlbumDetail, ui.Page.Category);
        Assert.Equal("专辑一", ui.Module.Detail.ContextTitle);
    });

    [Fact]
    public Task OnlineSearchRow_MenuOnlyOffersPlayNext_AndItStartsTheSongWhenNothingIsPlaying() => Ui(async () =>
    {
        using var stub = new GdStub();
        using var ui = new MusicUiWindow();
        stub.AddSource(ui.Library.Database);
        await ui.GoToAsync(MusicPageState.Search);
        await ui.SearchAsync("歌");
        var online = ui.Module.Search.SearchResults.First(row => !row.IsLocal);

        var menu = await LibraryPageUiTests.OpenRowMenuAsync(ui, online);

        Assert.Equal([Tr.R(Lang.View.PlayNext)], LibraryPageUiTests.MenuRows(menu)); // 在线行没有专辑页 / 歌手页可看,也进不了歌单
        await LibraryPageUiTests.ChooseFromRowMenuAsync(ui, online, Tr.R(Lang.View.PlayNext));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);

        Assert.Equal(online.Title, ui.Library.NowPlaying.CurrentItem?.Title); // 没在播时「下一首播放」即起播
        Assert.Single(ui.Library.NowPlaying.Queue);
    });

    private static IEnumerable<string> Texts(MusicTrackRow row) =>
        row.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).Where(t => !string.IsNullOrEmpty(t))!;

    private static Rect BoundsInWindow(Visual visual, Visual window) =>
        new(visual.TranslatePoint(default, window)!.Value, visual.TranslatePoint(new Point(visual.Bounds.Width, visual.Bounds.Height), window)!.Value);

    private static void PressEscape(TopLevel window)
    {
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, "Escape");
    }

    private static async Task<PromptWindow> WaitForPromptAsync(MusicUiWindow ui)
    {
        await HeadlessUi.WaitUntilAsync(() => ui.Window.OwnedWindows.OfType<PromptWindow>().Any());
        var prompt = ui.Window.OwnedWindows.OfType<PromptWindow>().Single();
        await HeadlessUi.SettleAsync(); // 弹窗模板落定
        return prompt;
    }

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
}
