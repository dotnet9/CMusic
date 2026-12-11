using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Radio;
using TKCode.Arc.Icons.Lucide;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;
using Xunit;

namespace CMusic.Modules.Music.UiTests.Layout;

/// <summary>
/// 卡片版式对照原型(真实渲染后的几何断言):卡片是撑满格子的块级按钮,内容左对齐撑满;
/// 电台卡的 ♡ 悬在右上角、▶ 居右;音源行的名字紧跟状态点、状态靠右;电台过滤条与页头左对齐。
/// (Arc Button 的内容永远按自身尺寸居中,这类版式以前全被居中了。)
/// </summary>
public sealed class CardLayoutUiTests : MusicUiTests
{
    private const double Tolerance = 0.6;

    [Fact]
    public Task QuickCard_ContentStartsAtPadding_AndFillsTheCard() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var card = CardOf(ui, "quick", b => b.CommandParameter as string == MusicPageState.Recent);

        var icon = Descendant<Border>(card, "quickicon");
        var title = card.GetVisualDescendants().OfType<TextBlock>().Single(t => t.FontSize == 13);
        var layout = card.GetVisualDescendants().OfType<Grid>().First();

        Assert.Equal(16, LeftOf(icon, card), Tolerance); // 原型 refinement .quick{padding:14px 15px} + 1px 描边
        Assert.Equal((42.0, 42.0), (icon.Bounds.Width, icon.Bounds.Height)); // .quick-icon 42×42(refinement)
        Assert.Equal(70, LeftOf(title, card), Tolerance); // 16 + 42 + 12(列间距)
        Assert.Equal(card.Bounds.Width - 32, layout.Bounds.Width, Tolerance); // 两侧 15 内边距 + 1 描边:内容撑满
    });

    [Fact]
    public Task AlbumCard_CoverFillsTheCard() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Albums);
        var card = FirstCard(ui, "card", b => b.DataContext is CMusic.Modules.Music.ViewModels.Rows.Cards.AlbumCardViewModel);
        var cover = Descendant<Border>(card, "cardcover");

        Assert.Equal(card.Bounds.Width - 10, cover.Bounds.Width, Tolerance); // refinement .album{padding:5px 5px 5px 8px}:封面宽 = 格子 - 两侧 5
        Assert.Equal(cover.Bounds.Width, cover.Bounds.Height, Tolerance);
        Assert.Equal(5, LeftOf(cover, card), Tolerance);
    });

    [Fact]
    public Task StationCard_ArtLeft_HeartTopRight_PlayRight() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        ui.Library.SeedTwoStationSources();
        await ui.GoToAsync(MusicPageState.Radio);
        await HeadlessUi.WaitUntilAsync(() => HeadlessUi.Visible<Button>(ui.Window).Any(b => b.Classes.Contains("stationcard")));
        var card = FirstCard(ui, "stationcard", _ => true);
        var row = Assert.IsType<MusicStationRowViewModel>(card.DataContext);
        var art = Descendant<Border>(card, "radioart");
        var heart = card.GetVisualDescendants().OfType<TKCode.Arc.Button>().Single(b => b.Classes.Contains("stationfav"));
        var play = card.GetVisualDescendants().OfType<LucideIcon>().Single(i => i.Classes.Contains("stationplay"));

        Assert.Equal(14, LeftOf(art, card), Tolerance); // 原型 .radio-card{padding:13px;gap:13px} + 1px 描边
        Assert.Equal((54.0, 54.0), (art.Bounds.Width, art.Bounds.Height)); // .radio-art 54×54
        var heartOrigin = OriginOf(heart, card);
        Assert.Equal(9, heartOrigin.Y, Tolerance); // .rfav{top:8px;right:38px}(自描边内沿算)+ 1px 描边
        Assert.Equal(card.Bounds.Width - 39, heartOrigin.X + heart.Bounds.Width, Tolerance);
        var playOrigin = OriginOf(play, card);
        Assert.Equal(card.Bounds.Width - 14, playOrigin.X + play.Bounds.Width, Tolerance); // ▶ 居右(13 内边距 + 1 描边)
        Assert.Equal(card.Bounds.Height / 2, playOrigin.Y + play.Bounds.Height / 2, 2.0); // 垂直居中

        // ♡ 悬在卡片右上角,仍然点得到:点它切换收藏,且不会触发点卡即播。
        await HeadlessUi.ClickAsync(ui.Window, heart);

        Assert.True(row.IsFavorite);
        Assert.Equal("♥", heart.Content);
        Assert.True(heart.Classes.Contains("stationfavon"));
        Assert.Null(ui.Library.NowPlaying.CurrentItem);
    });

    [Fact]
    public Task SourceRow_NameFollowsTheDot() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        ui.Library.SeedTwoStationSources();
        await ui.GoToAsync(MusicPageState.Radio);
        await HeadlessUi.WaitUntilAsync(() => HeadlessUi.Visible<Button>(ui.Window).Any(b => b.Classes.Contains("sourcerow")));
        var row = FirstCard(ui, "sourcerow", _ => true);
        var dot = row.GetVisualDescendants().OfType<Ellipse>().Single(e => e.Classes.Contains("sourcedot"));
        var name = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.FontSize == 12);
        var content = row.GetVisualDescendants().OfType<Grid>().First();

        Assert.Equal(15, LeftOf(dot, row), Tolerance); // 原型 .source-row{padding:14px;gap:12px} + 1px 描边
        Assert.Equal(LeftOf(dot, row) + 8 + 12, LeftOf(name, row), Tolerance);
        Assert.Equal(row.Bounds.Width - 30, content.Bounds.Width, Tolerance); // 两侧 14 内边距 + 1 描边:内容撑满,状态才能靠右
    });

    [Fact]
    public Task RadioToolbar_AlignsWithPageHead() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Radio);

        var intro = HeadlessUi.Visible<TextBlock>(ui.Window).Single(t => t.Text == Tr.R(Lang.Radio.Intro)); // 页头三件套已删:与介绍段左对齐
        var search = HeadlessUi.Visible<TKCode.Arc.Button>(ui.Window).Single(b => b.Classes.Contains("primarybtn"));
        var toolbar = search.GetVisualAncestors().OfType<Grid>().First();

        var content = (Visual)ui.Window.Content!;
        Assert.Equal(LeftOf(intro, content), LeftOf(toolbar, content), Tolerance); // 与介绍段左对齐
        Assert.True(toolbar.Bounds.Width <= 650.5); // 原型 .radio-toolbar{max-width:650px}
    });

    /// <summary>唯一的那张卡(按样式类 + 条件)。</summary>
    private static Button CardOf(MusicUiWindow ui, string classes, Func<Button, bool> predicate) =>
        HeadlessUi.Visible<Button>(ui.Window).Single(b => b.Classes.Contains(classes) && predicate(b));

    /// <summary>同类卡有多张时取第一张。</summary>
    private static Button FirstCard(MusicUiWindow ui, string classes, Func<Button, bool> predicate) =>
        HeadlessUi.Visible<Button>(ui.Window).First(b => b.Classes.Contains(classes) && predicate(b));

    private static T Descendant<T>(Visual root, string classes) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(e => e.Classes.Contains(classes));

    /// <summary>子控件左上角在父控件坐标系里的位置。</summary>
    private static Point OriginOf(Visual child, Visual parent) =>
        new Point(0, 0).Transform(child.TransformToVisual(parent) ?? Matrix.Identity);

    private static double LeftOf(Visual child, Visual parent) => OriginOf(child, parent).X;
}
