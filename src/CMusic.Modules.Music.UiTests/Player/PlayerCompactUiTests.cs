using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Modules.Music.Views.Player;
using Xunit;

namespace CMusic.Modules.Music.UiTests.Player;

/// <summary>
/// 播放页的紧凑档(原型 @media(max-width:950px)):海报在上、详情在下收成单列,版心 620、海报 300、词/队列面板高 220(宽档 290,M164-2);
/// 档位沿可视树上的 MusicTiers 级联,测试直接在页上设附加属性(与窗口宽度无关的控件契约)。
/// </summary>
public sealed class PlayerCompactUiTests : MusicUiTests
{
    private static NowPlayingView ViewOf(Window window) =>
        window.GetVisualDescendants().OfType<NowPlayingView>().Single();

    [Fact]
    public Task CompactTier_StacksTheArtAboveTheDetail_WithTheNarrowArtAndShortPanes() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        ui.Library.NowPlaying.ToggleExpandCommand.Execute(null);
        ui.Library.NowPlaying.ShowQueueTabCommand.Execute(null);
        await HeadlessUi.SettleAsync();
        var view = ViewOf(ui.Window);

        // 宽档基线:两栏(详情在海报右侧),版心 1120,面板 290(M164-2 对齐原型)
        Assert.False(view.GetValue(MusicTiers.IsPlayerCompactProperty));
        var art = view.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Art");
        var detail = view.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "Detail");
        Assert.Equal(290.0, view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "LyricsScroller").Height);
        Assert.True(detail.TranslatePoint(new Point(0, 0), ui.Window)!.Value.X > art.Bounds.Width, "宽档:详情在海报右侧");

        MusicTiers.SetIsPlayerCompact(view, true);
        await HeadlessUi.SettleAsync(200);

        // 单列:海报在上、详情在下;海报 ≤300;面板 220(M167-2 常量对齐)
        Assert.True(art.Bounds.Width <= 300, $"紧凑海报宽 {art.Bounds.Width}");
        var artBottom = art.TranslatePoint(new Point(0, art.Bounds.Height), ui.Window)!.Value.Y;
        var detailTop = detail.TranslatePoint(new Point(0, 0), ui.Window)!.Value.Y;
        Assert.True(detailTop >= artBottom, "紧凑:详情整块落到海报下面");
        Assert.Equal(220.0, view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "LyricsScroller").Height);
        Assert.Equal(220.0, view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "QueueScroller").Height);
        var root = view.GetVisualDescendants().OfType<Grid>().Single(g => g.Name == "RootGrid");
        Assert.True(root.MaxWidth <= 620, $"紧凑版心 {root.MaxWidth}");

        // 拨回宽档:复原
        MusicTiers.SetIsPlayerCompact(view, false);
        await HeadlessUi.SettleAsync(200);
        Assert.Equal(290.0, view.GetVisualDescendants().OfType<ScrollViewer>().Single(s => s.Name == "LyricsScroller").Height);
        Assert.True(detail.TranslatePoint(new Point(0, 0), ui.Window)!.Value.X > art.Bounds.Width);
    });
}
