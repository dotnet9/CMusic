using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.Views.Controls;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 详情页(原型 #detailView)的动作行:每颗键是「字形 + 文字」,按详情类型出哪些键——
/// 专辑 = ▶ 播放全部 + ♡ 收藏;歌手 = 只有播放全部;歌单 = 再加 ✎ 重命名歌单 + ⬇ 导出 M3U + 🗑 删除歌单。
/// </summary>
public sealed class DetailPageUiTests : MusicUiTests
{
    [Fact]
    public Task AlbumDetail_OffersPlayAllAndFavorite_WithThePrototypeGlyphs() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Albums);
        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.Visible<Button>(ui.Window).First(b => b.CommandParameter is AlbumCardViewModel));

        Assert.Equal(MusicPageState.AlbumDetail, ui.Page.Category);
        Assert.Equal(["▶ " + Tr.R(Lang.View.PlayAll), "♡ " + Tr.R(Lang.Detail.Favorite)], ActionLabels(ui));
    });

    [Fact]
    public Task ArtistDetail_OffersPlayAllOnly() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Artists);
        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.Visible<Button>(ui.Window).First(b => b.CommandParameter is ArtistCardViewModel));

        Assert.Equal(MusicPageState.ArtistDetail, ui.Page.Category);
        Assert.Equal(["▶ " + Tr.R(Lang.View.PlayAll)], ActionLabels(ui));
    });

    [Fact]
    public Task PlaylistDetail_OffersRenameExportAndDelete_BesidesPlayAllAndFavorite() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        var playlist = ui.Library.Database.CreatePlaylist("夜听");
        ui.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{playlist.Id}";
        await HeadlessUi.SettleAsync();

        Assert.Equal(
        [
            "▶ " + Tr.R(Lang.View.PlayAll),
            "♡ " + Tr.R(Lang.Detail.Favorite),
            "✎ " + Tr.R(Lang.View.RenamePlaylist),
            "⬇ " + Tr.R(Lang.View.ExportPlaylist),
            "🗑 " + Tr.R(Lang.View.DeletePlaylist),
        ], ActionLabels(ui));
    });

    /// <summary>动作行每颗键的键面(键里的文字自左至右拼起来:「字形 文字」)。</summary>
    private static List<string> ActionLabels(MusicUiWindow ui) =>
        HeadlessUi.Visible<ArcButton>(ui.Window)
            .Where(b => b.Content is MusicGlyphLabel)
            .Select(b => string.Join(" ", b.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text)))
            .ToList();
    [Fact]
    public Task PlaylistDetail_Empty_ShowsDashedEmptyState_Tracks_HidesIt() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        var playlist = ui.Library.Database.CreatePlaylist("空空如也");
        ui.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{playlist.Id}";
        await HeadlessUi.SettleAsync();

        // 空歌单:虚线空态框在场(提示文案),曲目列表不在
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window),
            t => t.Text == Tr.R(Lang.Detail.EmptyHint));

        // 加歌后:空态框退场,曲目行在场
        var track = ui.Library.SeedThreeTracks().First();
        ui.Library.Database.AddTracksToPlaylist(playlist.Id, [track.FilePath]);
        ui.Page.Category = MusicPageState.Playlists;
        ui.Page.Category = $"{MusicPageState.PlaylistDetailPrefix}{playlist.Id}";
        await HeadlessUi.SettleAsync();

        Assert.DoesNotContain(HeadlessUi.Visible<TextBlock>(ui.Window),
            t => t.Text == Tr.R(Lang.Detail.EmptyHint));
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == track.Title);
    });

}
