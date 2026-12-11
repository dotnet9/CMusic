using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using TKCode.Arc;
using TKCode.Arc.Icons.Lucide;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Layout;

/// <summary>
/// 输入框对照原型(真实渲染后的断言):InputSkin 把 Arc 输入框里层那圈框换成原型的皮(1px 描边 / 圆角),
/// 外面不再包一层 Border(以前是双层框);顶栏搜索框的放大镜在输入框的前缀槽里。
/// </summary>
public sealed class InputFrameUiTests : MusicUiTests
{
    [Fact]
    public Task TitlebarSearch_UsesTheArcFrameWithPrototypeSkin_AndNoOuterBox() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await HeadlessUi.SettleAsync(); // 等首帧:里层框在「已装载」后才换皮

        var box = ui.Window.GetVisualDescendants().OfType<TKCode.Arc.Input>()
            .First(b => b.PlaceholderText == Tr.R(Lang.Search.TitlebarMusicPlaceholder)); // 标题栏搜索框(顶栏搜索框已收口)
        var frame = FrameOf(box);

        Assert.Equal(new Thickness(1), frame.BorderThickness);
        Assert.Equal(new CornerRadius(10), frame.CornerRadius);
        Assert.Equal(Tr.R(Lang.Search.TitlebarMusicPlaceholder), box.PlaceholderText);
        Assert.IsType<StackPanel>(box.GetVisualParent()); // 外面没有再包一层框(标题栏簇是横向 StackPanel)
        Assert.Contains(box.GetVisualDescendants().OfType<LucideIcon>(), i => i.Kind == LucideIconKind.Search);
    });

    [Fact]
    public Task RadioFilter_UsesTheSameFrame_WithRoundCorner11() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Radio);

        var box = InputWithPlaceholder(ui, Tr.R(Lang.Radio.SearchPlaceholder));
        var frame = FrameOf(box);

        Assert.Equal(new Thickness(1), frame.BorderThickness);
        Assert.Equal(new CornerRadius(11), frame.CornerRadius);
        Assert.IsType<Grid>(box.GetVisualParent());
    });

    private static Input InputWithPlaceholder(MusicUiWindow ui, string placeholder) =>
        HeadlessUi.Visible<Input>(ui.Window).Single(i => i.PlaceholderText == placeholder);

    /// <summary>输入框模板里真正画框的那一层。</summary>
    private static Border FrameOf(Input box) =>
        box.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Border");
}
