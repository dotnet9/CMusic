using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Modules.Music.Views.Converters;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 音乐馆版式对照原型:Hero 大标题流式字号 clamp(32px, 3.4vw, 48px) 且行高跟着字号走、简介宽度、
/// 精选唱盘(真唱盘纹路 + 82px 封面含圈边)、专辑封面(渐变底 + 盒外投影不被裁)。
/// </summary>
public sealed class HomePageLayoutUiTests : MusicUiTests
{
    [Fact]
    public Task HeroTitle_SizeFollowsWindowWidth_AndLineHeightFollowsSize() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var title = HeadlessUi.Visible<TextBlock>(ui.Window).Single(t => t.Name == "HeroTitle");

        Assert.Equal(ClampSizeConverter.Clamp(1360, 36, 0.038, 52), title.FontSize, 2); // refinement clamp(36px, 3.8vw, 52px)
        Assert.Equal(title.FontSize * 1.12, title.LineHeight, 2);
        Assert.Equal(580, title.MaxWidth);
        Assert.Equal(-1.6, title.LetterSpacing);

        ui.Window.Width = 800; // 窄窗:落到下限 36(3.8vw 在 ≤947px 都低于下限)
        await HeadlessUi.SettleAsync();
        Assert.Equal(36, title.FontSize, 2);
        Assert.Equal(36 * 1.12, title.LineHeight, 2);

        ui.Window.Width = 2400; // 宽窗:封顶
        await HeadlessUi.SettleAsync();
        Assert.Equal(52, title.FontSize, 2);
        Assert.Equal(52 * 1.12, title.LineHeight, 2);
    });

    [Fact]
    public Task FeatureArt_HasRealGrooves_AndCoverCountsItsRing() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var art = HeadlessUi.Visible<Border>(ui.Window).Single(b => b.Name == "FeatureArt");
        var disc = art.GetVisualDescendants().OfType<Border>()
            .Single(b => ReferenceEquals(b.Background, VinylGrooveBrush.Feature));

        Assert.Equal(180, disc.Width);
        Assert.Equal(180, disc.Height);
        Assert.Equal(180, disc.CornerRadius.TopLeft);
        Assert.Equal("0 18 40 #88000000", disc.BoxShadow.ToString());
        Assert.True(VinylGrooveBrush.Feature.GradientStops.Count > 20); // 一圈圈铺出来的纹路,不是几圈假描边

        var cover = Assert.IsType<Border>(disc.Child); // 原型 .disc img:82px 含 5px 圈边(盒模型 border-box)
        Assert.Equal(82, cover.Width);
        Assert.Equal(5, cover.BorderThickness.Left);
        Assert.True(cover.ClipToBounds);
    });

    [Fact]
    public Task AlbumCover_HasGradientAndOuterShadow_PlaceholderGlyphIsSoftWhite() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var cover = HeadlessUi.Visible<Border>(ui.Window).First(b => b.Classes.Contains("cardcover"));

        // M163 对齐原型 cover-fallback:回落底改主题径向珊瑚渐变(CMusicCoverFallback,深浅两套),
        // 投影随主题分档(深色 0 12 28,App.axaml);字形取 CMusicCoverFallbackGlyph(深色 #F8DCE4 @ 0.88)。
        Assert.IsType<RadialGradientBrush>(cover.Background);
        Assert.False(cover.ClipToBounds); // 投影画在盒外,裁圆角的是里层
        Assert.Equal("0 12 28 #55000000", cover.BoxShadow.ToString());

        var glyph = cover.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "♫");
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(glyph.Foreground);
        Assert.Equal(Color.FromArgb(0xE0, 0xF8, 0xDC, 0xE4), brush.Color);
        Assert.Equal(1, glyph.Opacity);
    });

    [Fact]
    public Task OnlineRecommendationSkeleton_FollowsResponsiveCardGrid() => Ui(async () =>
    {
        // 延迟假源响应,稳定观察加载骨架,不依赖外网或时间竞态。
        using var stub = new CMusic.Modules.Music.TestSupport.GdStub
        {
            ResponseDelay = TimeSpan.FromSeconds(5),
        };
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Search); // 先离开构造时的首页,确保加入假源后重新装载
        stub.AddSource(ui.Library.Database);
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.WaitUntilAsync(() => ui.Module.Home.FetchingRecs);

        var grid = HeadlessUi.Visible<UniformGrid>(ui.Window)
            .Single(g => g.Name == "OnlineRecsSkeletonGrid");
        var cards = grid.Children.OfType<Border>().ToList();
        Assert.Equal(5, cards.Count);

        foreach (var (width, columns) in new[] { (1360d, 5), (800d, 3), (640d, 2) })
        {
            ui.Window.Width = width;
            await HeadlessUi.SettleAsync();
            await HeadlessUi.WaitUntilAsync(() =>
                cards.All(card => card.Bounds.Width > 0 && card.Bounds.Height > 0));

            Assert.Equal(columns, grid.Columns);
            foreach (var card in cards)
            {
                Assert.Equal(card.Bounds.Width, card.Bounds.Height, 1.0);
            }
        }
    });

    [Fact]
    public Task FeatureArt_CoverWithoutArtwork_UsesThemedFallback() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);

        var art = HeadlessUi.Visible<Border>(ui.Window).Single(b => b.Name == "FeatureArt");
        var disc = art.GetVisualDescendants().OfType<Border>()
            .Single(b => ReferenceEquals(b.Background, VinylGrooveBrush.Feature));
        var cover = Assert.IsType<Border>(disc.Child);

        Assert.Equal(82, cover.Width);
        Assert.Equal(5, cover.BorderThickness.Left);
        Assert.True(cover.ClipToBounds);
        Assert.IsType<RadialGradientBrush>(cover.Background);

        var glyph = cover.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "♫");
        Assert.Equal(28, glyph.FontSize);
        Assert.IsAssignableFrom<ISolidColorBrush>(glyph.Foreground);
    });

}
