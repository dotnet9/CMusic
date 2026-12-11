using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Modules.Music.Views.Pages;
using Xunit;
using ArcButton = TKCode.Arc.Button;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 页面窄档版面(原型 .hero 单列与 .radio-toolbar 折行):窄档首页 hero 收单列(文案在上、唱盘垫底,唱盘最小高 180),
/// 电台过滤条收单列(搜索键垫底);档位沿页面区上的 MusicTiers 级联,测试直接在页上设附加属性。
/// </summary>
public sealed class PageNarrowUiTests : MusicUiTests
{
    [Fact]
    public Task NarrowTier_StacksTheHero_AndWrapsTheRadioFilter() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var page = ui.Window.GetVisualDescendants().OfType<MusicHomePage>().Single();

        // 宽档基线:两栏,唱盘列在文案右侧
        var hero = page.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "HeroGrid");
        var copy = page.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "HeroCopy");
        var art = page.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "FeatureArt");
        var copyPos = copy.TranslatePoint(new Point(0, 0), ui.Window)!.Value;
        Assert.True(copyPos.X < art.Bounds.Width, "宽档:文案列在左");

        MusicTiers.SetIsNarrow(page, true);
        await HeadlessUi.SettleAsync(200);

        // 窄档:文案在上、唱盘垫底,唱盘最小高 180
        var copyTop = copy.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
        var artTop = art.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
        Assert.True(artTop >= copyPos.Y + copy.Bounds.Height, "窄档:唱盘垫在文案下面");
        Assert.Equal(180.0, art.MinHeight);

        // 电台过滤条:窄档搜索键垫底
        await ui.GoToAsync(MusicPageState.Radio);
        var radioPage = ui.Window.GetVisualDescendants().OfType<MusicRadioPage>().Single();
        MusicTiers.SetIsNarrow(radioPage, true);
        // 电台格改单列后整页重排变重:轮询等布局真正反映窄档(固定 200ms 会量到旧位置)
        await HeadlessUi.WaitUntilAsync(() =>
        {
            var bar = radioPage.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "FilterBar");
            var input = bar.GetVisualDescendants().OfType<TextBox>().First();
            var search = bar.GetVisualDescendants().OfType<ArcButton>().First(b => b.Classes.Contains("primarybtn"));
            var inputBottom = input.TranslatePoint(new Point(0, input.Bounds.Height), ui.Window)!.Value.Y;
            var searchTop = search.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
            return searchTop >= inputBottom;
        });
        var narrowBar = radioPage.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "FilterBar");
        var narrowInput = narrowBar.GetVisualDescendants().OfType<TextBox>().First();
        var narrowSearch = narrowBar.GetVisualDescendants().OfType<ArcButton>().First(b => b.Classes.Contains("primarybtn"));
        var narrowInputBottom = narrowInput.TranslatePoint(new Point(0, narrowInput.Bounds.Height), ui.Window)!.Value.Y;
        var narrowSearchTop = narrowSearch.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
                Assert.True(narrowSearchTop >= narrowInputBottom,
            $"窄档:搜索键垫在输入框下面 searchTop={narrowSearchTop} inputBottom={narrowInputBottom} " +
            $"row={Grid.GetRow(narrowSearch)} col={Grid.GetColumn(narrowSearch)} cols={narrowBar.ColumnDefinitions.Count} rows={narrowBar.RowDefinitions.Count}");
    });

    [Fact]
    public Task WideTier_PutsTheSearchKeyBesideTheInput_NotOnTopOfIt() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Radio);
        var radioPage = ui.Window.GetVisualDescendants().OfType<MusicRadioPage>().Single();

        // 宽档基线(M172 回归钉,原型 .radio-toolbar 单行):搜索键在输入框右侧同一行,不盖在框上——
        // M167-2 曾无条件把键设回第 0 列 + Stretch,宽档下键整条盖住输入框(实机 UIA:两者同为 640x44 同位)。
        MusicTiers.SetIsNarrow(radioPage, false);
        await HeadlessUi.WaitUntilAsync(() =>
        {
            var bar = radioPage.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "FilterBar");
            var input = bar.GetVisualDescendants().OfType<TextBox>().First();
            var search = bar.GetVisualDescendants().OfType<ArcButton>().First(b => b.Classes.Contains("primarybtn"));
            var inputRight = input.TranslatePoint(new Point(input.Bounds.Width, 0), ui.Window)!.Value.X;
            var searchLeft = search.TranslatePoint(new Point(0, 0), ui.Window)!.Value.X;
            return searchLeft >= inputRight - 1;
        });

        var wideBar = radioPage.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "FilterBar");
        var wideInput = wideBar.GetVisualDescendants().OfType<TextBox>().First();
        var wideSearch = wideBar.GetVisualDescendants().OfType<ArcButton>().First(b => b.Classes.Contains("primarybtn"));
        var inputRight = wideInput.TranslatePoint(new Point(wideInput.Bounds.Width, 0), ui.Window)!.Value.X;
        var searchLeft = wideSearch.TranslatePoint(new Point(0, 0), ui.Window)!.Value.X;
        Assert.Equal(1, Grid.GetColumn(wideSearch));
        Assert.True(searchLeft >= inputRight - 1,
            $"宽档:搜索键在输入框右侧 searchLeft={searchLeft} inputRight={inputRight} col={Grid.GetColumn(wideSearch)}");
    });
}
