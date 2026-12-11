using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using Xunit;

namespace CMusic.Modules.Music.UiTests.Controls;

/// <summary>
/// 曲目行的窄档版式照原型 .track 的窄屏规则:num 32→22、时长列收起(时长列宽归 0,⋯ 与 ▶ 顶上来)。
/// 来源列已移除(原型定稿:宽窄都是 6 列,列表只显示音乐内容)。
/// 档位经页面区上的可继承附加属性(MusicTiers)级联到行——行控件不用认识外壳。
/// </summary>
public sealed class TrackRowTierUiTests : MusicUiTests
{
    private static MusicTrackRow RowOf(Window window) =>
        HeadlessUi.Visible<MusicTrackRow>(window).First(); // 曲库页多行:版式断言取第一行即可

    private static Grid TrackGridOf(MusicTrackRow row) =>
        row.GetVisualDescendants().OfType<Grid>().Single(g => g.ColumnDefinitions.Count == 6);

    private static TextBlock DurationOf(MusicTrackRow row) =>
        row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("trackdur"));

    /// <summary>进曲库页(歌曲 Tab),两首种子曲目各一行。</summary>
    private static async Task<MusicUiWindow> OpenLibraryAsync()
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Library);
        await HeadlessUi.SettleAsync();
        Assert.True(RowOf(ui.Window).IsEffectivelyVisible);
        return ui;
    }

    [Fact]
    public Task WideTier_KeepsTheSixColumnLayout() => Ui(async () =>
    {
        using var ui = await OpenLibraryAsync();
        var row = RowOf(ui.Window);

        Assert.False(row.GetValue(MusicTiers.IsNarrowProperty));
        var grid = TrackGridOf(row);
        Assert.Equal(new GridLength(32), grid.ColumnDefinitions[0].Width); // num
        Assert.Equal(new GridLength(1, GridUnitType.Star), grid.ColumnDefinitions[2].Width); // 标题
        Assert.Equal(new GridLength(44), grid.ColumnDefinitions[3].Width); // 时长
        Assert.True(DurationOf(row).IsEffectivelyVisible);
        Assert.Equal(new GridLength(26), grid.ColumnDefinitions[4].Width); // ⋯
        Assert.Equal(new GridLength(26), grid.ColumnDefinitions[5].Width); // ▶
    });

    [Fact]
    public Task NarrowTier_HidesTheDuration_AndTightensTheColumns() => Ui(async () =>
    {
        using var ui = await OpenLibraryAsync();
        var row = RowOf(ui.Window);

        MusicTiers.SetIsNarrow(row, true);
        await HeadlessUi.SettleAsync();

        Assert.False(DurationOf(row).IsEffectivelyVisible); // .track-time{display:none}
        var grid = TrackGridOf(row);
        Assert.Equal(new GridLength(22), grid.ColumnDefinitions[0].Width); // num 22
        Assert.Equal(new GridLength(0), grid.ColumnDefinitions[3].Width); // 时长列宽归 0

        // ⋯ 与 ▶ 照旧是最后两列(等宽键位):列数不变,只换宽
        Assert.Equal(new GridLength(26), grid.ColumnDefinitions[4].Width);
        Assert.Equal(new GridLength(26), grid.ColumnDefinitions[5].Width);
    });

    [Fact]
    public Task BackToWide_RestoresTheColumns() => Ui(async () =>
    {
        using var ui = await OpenLibraryAsync();
        var row = RowOf(ui.Window);

        MusicTiers.SetIsNarrow(row, true);
        await HeadlessUi.SettleAsync();
        MusicTiers.SetIsNarrow(row, false);
        await HeadlessUi.SettleAsync();

        Assert.True(DurationOf(row).IsEffectivelyVisible);
        Assert.Equal(new GridLength(44), TrackGridOf(row).ColumnDefinitions[3].Width);
    });

    /// <summary>产品壳把版式档位挂在页面区上,窄窗里所有行(含后来实化的)自动收列。</summary>
    [Fact]
    public Task TheProductShell_CascadesTheNarrowTier_ToEveryRow() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();
        app.App.MusicModule!.Page.Category = MusicPageState.Library;
        await HeadlessUi.SettleAsync();

        var row = HeadlessUi.Visible<MusicTrackRow>(app.Window).First();
        Assert.True(row.IsEffectivelyVisible);
        Assert.True(DurationOf(row).IsEffectivelyVisible); // 1360 宽窗:还是宽档
        Assert.Equal(new GridLength(32), TrackGridOf(row).ColumnDefinitions[0].Width);

        app.Window.Width = 640;
        app.Window.Height = 860;
        await HeadlessUi.SettleAsync();

        Assert.True(row.GetValue(MusicTiers.IsNarrowProperty)); // 档位从页面区沿可视树继承到了行上
        Assert.False(DurationOf(row).IsEffectivelyVisible);
        Assert.Equal(new GridLength(22), TrackGridOf(row).ColumnDefinitions[0].Width);
        Assert.Equal(new GridLength(0), TrackGridOf(row).ColumnDefinitions[3].Width);
    });
}
