using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.TestSupport;
using CMusic.Shell.ViewModels;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Modules.Music.Views.Player;
using Avalonia.VisualTree;
using ArcButton = TKCode.Arc.Button;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Player;

/// <summary>
/// 播放条与播放页的真实交互(原型 footer.player / #playerView):
/// 「播放中心」「队列」入口键、歌词 / 队列 Tab、队列行跳播、进度与音量按落点取值、面包屑联动。
/// </summary>
public sealed class PlayerUiTests : MusicUiTests
{
    [Fact]
    public Task PlayerCenterButton_TogglesThePlayerPage_AndCrumbFollows() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;

        await HeadlessUi.ClickAsync(ui.Window, ToolButton(ui, TKCode.Arc.Icons.Lucide.LucideIconKind.Maximize2));

        Assert.True(player.IsExpanded);
        Assert.True(ui.Shell.ShowPlayerPage);
        Assert.Empty(HeadlessUi.Visible<MusicView>(ui.Window)); // 音乐页面整体让位
        Assert.Single(HeadlessUi.Visible<NowPlayingView>(ui.Window));
        Assert.Equal(Tr.R(Lang.Player.PlayerCenter), CrumbText(ui));

        await HeadlessUi.ClickAsync(ui.Window, ToolButton(ui, TKCode.Arc.Icons.Lucide.LucideIconKind.Maximize2));

        Assert.False(player.IsExpanded);
        Assert.Single(HeadlessUi.Visible<MusicView>(ui.Window));
        Assert.Equal(ui.Page.Crumb, CrumbText(ui));
    });

    [Fact]
    public Task PlayerPage_OpensOnTheLyricsTab_WithASquareArtCard() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);

        ui.Library.NowPlaying.ToggleExpandCommand.Execute(null);
        await HeadlessUi.SettleAsync();

        Assert.True(ui.Library.NowPlaying.IsLyricsTab);
        var art = Art(ui);
        Assert.Equal(art.Bounds.Width, art.Bounds.Height, 1); // 唱盘海报卡恒为正方形(高跟宽走)
        Assert.InRange(art.Bounds.Width, 200, 480);
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == Tr.R(Lang.Player.NoLyrics));
        Assert.Empty(HeadlessUi.Visible<Button>(ui.Window).Where(b => b.Classes.Contains("qrow")));
    });

    [Fact]
    public Task QueueButton_OpensTheQueueTab_AndRowClickJumps() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;

        await HeadlessUi.ClickAsync(ui.Window, ToolButton(ui, TKCode.Arc.Icons.Lucide.LucideIconKind.ListMusic));

        Assert.True(player.IsExpanded);
        Assert.True(player.IsQueueTab);
        var rows = HeadlessUi.Visible<Button>(ui.Window).Where(b => b.Classes.Contains("qrow")).ToList();
        Assert.Equal(player.Queue.Count, rows.Count);
        Assert.Equal("01", FirstText(rows[0]));
        Assert.Equal("03", FirstText(rows[2]));

        // 页签头计数(原型 #queueCount):「N 首 · 第 x 位」,游标移位即刷新
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == "3 首 · 第 1 位");

        await HeadlessUi.ClickAsync(ui.Window, rows[2]);
        await HeadlessUi.WaitUntilAsync(() => player.CurrentIndex == 2);

        Assert.Equal(2, player.CurrentIndex);
        Assert.True(player.Queue[2].IsCurrent);
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == "3 首 · 第 3 位");
    });

    [Fact]
    public Task QueueRowRemove_DropsTheRow_WithoutStoppingPlayback() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;
        player.OpenQueueCommand.Execute(null);
        await HeadlessUi.SettleAsync();
        // 当前曲的移除钮不显示(正在播的条目不可移):挑第一条非当前行。
        var victim = player.Queue.First(r => !r.IsCurrent);
        var row = HeadlessUi.Visible<Button>(ui.Window).First(b => ReferenceEquals(b.DataContext, victim));
        var remove = HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => ReferenceEquals(b.DataContext, victim) && (b.Content as string) == "✕");
        Assert.Equal(1, remove.Classes.Count(c => c == "qx"));

        remove.Command!.Execute(null); // 移除钮常态透明、悬停才显:直接走它的命令(与点击同一语义)
        await HeadlessUi.SettleAsync();

        Assert.DoesNotContain(victim, player.Queue);
        Assert.Equal(2, player.Queue.Count);
        Assert.Equal("01", player.Queue[0].Number);
        Assert.Equal("02", player.Queue[1].Number);
        Assert.Empty(HeadlessUi.Visible<Button>(ui.Window).Where(b => ReferenceEquals(b.DataContext, victim)));
    });

    [Fact]
    public Task QueueRows_FollowThePrototype_KindGlyphRightAfterTheNumber_AndNowPlayingOnTheCurrentRow() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;
        player.OpenQueueCommand.Execute(null);
        await HeadlessUi.SettleAsync();
        var rows = HeadlessUi.Visible<Button>(ui.Window).Where(b => b.Classes.Contains("qrow")).ToList();

        Assert.Equal(player.Queue.Count, rows.Count);
        foreach (var row in rows)
        {
            var texts = row.GetVisualDescendants().OfType<TextBlock>().ToList();
            Assert.Equal("♪", texts[1].Text); // 类型徽标(本地 ♪)紧跟序号
            Assert.Equal(Tr.R(Lang.Player.KindLocal), ToolTip.GetTip(texts[1])); // 悬停见说明
            Assert.True(texts[1].TranslatePoint(default, row)!.Value.X < texts[2].TranslatePoint(default, row)!.Value.X); // 排在歌名之前
        }

        var current = rows.Single(b => ReferenceEquals(b.DataContext, player.Queue.Single(r => r.IsCurrent)));
        var label = current.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == Tr.R(Lang.Player.NowPlayingLabel));
        Assert.Equal(Color.FromArgb(0xFF, 0xE8, 0x55, 0x70), Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color); // 品牌色小字
        Assert.DoesNotContain(current.GetVisualDescendants().OfType<ArcButton>().Where(b => b.IsEffectivelyVisible), b => b.Classes.Contains("qx")); // 正在播的条目不可移除

        foreach (var other in rows.Where(b => !ReferenceEquals(b, current)))
        {
            Assert.DoesNotContain(other.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible), t => t.Text == Tr.R(Lang.Player.NowPlayingLabel));
            // 行尾三键(原型 queue-item 拖动排序的产品等价):↑ ↓ ✕;移动键随队首/队尾隐藏(见 PlayerQueueUiTests)
            var remove = Assert.Single(other.GetVisualDescendants().OfType<ArcButton>().Where(b => b.Classes.Contains("qx") && (b.Content as string) == "✕"));
            Assert.Equal(0, remove.Opacity); // 移除键悬停才显(原型 .qx 的 opacity:0)
            Assert.Single(other.GetVisualDescendants().OfType<ArcButton>().Where(b => b.Classes.Contains("qx") && (b.Content as string) == "↑"));
            Assert.Single(other.GetVisualDescendants().OfType<ArcButton>().Where(b => b.Classes.Contains("qx") && (b.Content as string) == "↓"));
        }
    });

    [Fact]
    public Task LyricsAndQueueTabs_SwitchThePaneUnderThem() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;
        player.OpenQueueCommand.Execute(null);
        await HeadlessUi.SettleAsync();
        Assert.True(player.IsQueueTab);

        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Player.LyricsTab)));

        Assert.True(player.IsLyricsTab);
        Assert.Empty(HeadlessUi.Visible<Button>(ui.Window).Where(b => b.Classes.Contains("qrow")));
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == Tr.R(Lang.Player.NoLyrics));

        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Player.QueueTitle)));

        Assert.True(player.IsQueueTab);
        Assert.Equal(player.Queue.Count, HeadlessUi.Visible<Button>(ui.Window).Count(b => b.Classes.Contains("qrow")));
    });

    [Fact]
    public Task SeekBar_Click_SeeksToTheClickedRatio() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var session = ui.Library.NowPlaying.Session!;
        var seek = HeadlessUi.Visible<ThinBar>(ui.Window).Single(b => b.Maximum == 1000);

        await HeadlessUi.ClickAtAsync(ui.Window, seek, new Point(seek.Bounds.Width * 0.5, seek.Bounds.Height / 2));

        await HeadlessUi.WaitUntilAsync(() => Math.Abs(session.SeekValue - 500) < 5);
        Assert.InRange(session.SeekValue, 490, 510);
    });

    [Fact]
    public Task SeekBar_IsHiddenAndInert_ForLiveStreams() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        var live = new PlayerViewModel(
            new FakePlaybackSession(lengthMs: 100_000), "直播台", new Uri("http://127.0.0.1:1/live"), isLive: true);
        await ui.Library.NowPlaying.AdoptAsync(live);
        await HeadlessUi.SettleAsync();
        var seek = HeadlessUi.Visible<ThinBar>(ui.Window).Single(b => b.Maximum == 1000);

        Assert.True(seek.Classes.Contains("live")); // 直播流没有进度可言:线隐去且不可拖
        Assert.False(seek.IsHitTestVisible);
    });

    [Fact]
    public Task VolumeBar_ClickAtCenter_SetsHalfVolume() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var volume = HeadlessUi.Visible<ThinBar>(ui.Window).Single(b => b.Maximum == 100);

        await HeadlessUi.ClickAsync(ui.Window, volume);

        Assert.Equal(50, ui.Library.NowPlaying.VolumePercent);
        Assert.Equal(0.5, ui.Library.NowPlaying.Volume, 3);
    });

    [Fact]
    public Task FavoriteButton_TogglesFavorite_WithoutExpandingThePlayerPage() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await PlayAsync(ui);
        var player = ui.Library.NowPlaying;
        var favorites = ui.Library.Service<IMusicFavorites>();
        player.ConfigureTrackFavorites(favorites.IsFavorite, favorites.SetAtFullPath);
        var favorite = HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => b.Classes.Contains("barfav"));
        Assert.Equal("♡", HeadlessUi.TextOf(favorite)); // 未收藏:空心

        await HeadlessUi.ClickAsync(ui.Window, favorite);

        Assert.True(player.Favorite.IsFavorite);
        Assert.False(player.IsExpanded); // 收藏键是独立热区,不触发「点曲目区开播放页」
        Assert.Equal(Tr.F(Lang.Player.FavOnFormat, player.CurrentItem!.Title), player.Hint);
        Assert.Equal("♥", HeadlessUi.TextOf(favorite)); // 播放条收藏键回显
        Assert.Contains("barfavon", favorite.Classes);

        // 播放页的收藏圆钮与播放条同状态源:开页即显已收藏
        player.ToggleExpandCommand.Execute(null);
        await HeadlessUi.SettleAsync();
        var pageFavorite = HeadlessUi.Visible<ArcButton>(ui.Window).Single(b => b.Classes.Contains("iconaction"));
        Assert.Equal("♥", HeadlessUi.TextOf(pageFavorite));
        Assert.Contains("iconon", pageFavorite.Classes);
    });

    /// <summary>细进度条的值始终钳在量程里(走 RangeBase 的 coercion)。</summary>
    [Fact]
    public Task ThinBar_CoercesItsValueIntoTheRange() => Ui(() =>
    {
        var bar = new ThinBar { Minimum = 0, Maximum = 100 };
        Assert.False(bar.ShowThumb); // 播放进度条原型只有色段
        Assert.Equal(0, bar.Value);

        bar.Value = 42;
        Assert.Equal(42, bar.Value);
        bar.Value = 500;
        Assert.Equal(100, bar.Value);
        return Task.CompletedTask;
    });

    private static async Task PlayAsync(MusicUiWindow ui)
    {
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);
        await HeadlessUi.SettleAsync();
    }

    /// <summary>播放条工具区里显示指定文字的键(内容里第一个文本块即键名)。</summary>
    /// <summary>播放条工具键已改纯图标(原型定稿):按图标类型找所属按钮。</summary>
    private static ArcButton ToolButton(MusicUiWindow ui, TKCode.Arc.Icons.Lucide.LucideIconKind kind) =>
        HeadlessUi.Visible<ArcButton>(ui.Window).Single(b =>
            b.GetVisualDescendants().OfType<TKCode.Arc.Icons.Lucide.LucideIcon>().Any(i => i.Kind == kind));

    /// <summary>内容顶栏的面包屑文字(顶栏里第一个文本块)。</summary>
    private static string? CrumbText(MusicUiWindow ui) =>
        HeadlessUi.Visible<MusicTopBar>(ui.Window).Single().GetVisualDescendants().OfType<TextBlock>().First().Text;

    private static Border Art(MusicUiWindow ui) =>
        HeadlessUi.Visible<Border>(ui.Window).Single(b => b.Classes.Contains("npart"));

    private static string? FirstText(Control control) =>
        control.GetVisualDescendants().OfType<TextBlock>().First().Text;
}
