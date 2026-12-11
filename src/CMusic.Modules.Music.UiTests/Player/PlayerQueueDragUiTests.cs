using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Player;

/// <summary>
/// 队列拖动排序(原型 queue-item 的拖拽):按住行竖向拖过别的行当场换位,正在播放的游标跟着内容走,
/// 拖完松手不触发跳播;普通点击(位移在阈值内)仍是跳播。无头环境用窗口鼠标事件走真实输入管线。
/// </summary>
public sealed class PlayerQueueDragUiTests : MusicUiTests
{
    private static string[] Titles(MusicUiWindow ui) =>
        ui.Library.NowPlaying.Queue.Select(r => r.Title).ToArray();

    private static System.Collections.Generic.List<Control> Rows(MusicUiWindow ui) =>
        ui.Window.GetVisualDescendants().OfType<Control>().Where(c => c.Classes.Contains("qrowsep")).ToList();

    private static Point RowCenter(MusicUiWindow ui, int index)
    {
        var row = Rows(ui)[index];
        var topLeft = row.TranslatePoint(new Point(0, 0), ui.Window)!.Value;
        return new Point(topLeft.X + row.Bounds.Width / 2, topLeft.Y + row.Bounds.Height / 2);
    }

    [Fact]
    public Task DraggingARowOverAnother_ReordersLive_AndDoesNotJumpPlay() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);
        ui.Library.NowPlaying.ToggleExpandCommand.Execute(null);
        ui.Library.NowPlaying.ShowQueueTabCommand.Execute(null);
        await HeadlessUi.SettleAsync(400);

        var vm = ui.Library.NowPlaying;
        var before = Titles(ui);
        var currentBefore = vm.CurrentItem!.Title;
        var start = RowCenter(ui, 1); // 第二行
        var rowPitch = RowCenter(ui, 2).Y - start.Y; // 行距(拖一行 = 一个行距)

        // 按住第二行往下拖一行(分三段移动,真实输入管线)
        ui.Window.MouseMove(start);
        ui.Window.MouseDown(start, MouseButton.Left);
        for (var i = 1; i <= 3; i++)
        {
            ui.Window.MouseMove(new Point(start.X, start.Y + rowPitch * i / 3.0));
            await HeadlessUi.SettleAsync(40);
        }

        ui.Window.MouseUp(new Point(start.X, start.Y + rowPitch), MouseButton.Left);
        await HeadlessUi.SettleAsync(200);

        var after = Titles(ui);
        Assert.Equal(before[1], after[2]); // 第二行落到了原第三行的位子(越过的行让位)
        Assert.Equal(before[2], after[1]);
        Assert.Equal(before[0], after[0]); // 队首不动
        Assert.Equal(currentBefore, vm.CurrentItem!.Title); // 游标咬住正在播放,拖动没换歌
        Assert.Equal(Titles(ui)[vm.CurrentIndex], currentBefore); // 位置与内容一致

        // 拖完松手不触发跳播:当前条目仍是刚才那首;普通点击仍可跳播(阈值内 = click)
        var rows = ui.Window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("qrow")).ToList();
        var clickTarget = vm.Queue.First(r => !r.IsCurrent);
        await HeadlessUi.ClickAsync(ui.Window, rows[vm.Queue.IndexOf(clickTarget)]);
        Assert.Equal(clickTarget.Title, vm.CurrentItem!.Title);
    });

    [Fact]
    public Task ClickingARow_WithoutDragging_StillJumpsToPlay() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);
        ui.Library.NowPlaying.ToggleExpandCommand.Execute(null);
        ui.Library.NowPlaying.ShowQueueTabCommand.Execute(null);
        await HeadlessUi.SettleAsync(400);

        var vm = ui.Library.NowPlaying;
        var before = vm.CurrentItem!.Title;
        var rows = ui.Window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("qrow")).ToList();
        var target = vm.Queue.First(r => !r.IsCurrent);

        await HeadlessUi.ClickAsync(ui.Window, rows[vm.Queue.IndexOf(target)]);

        Assert.Equal(target.Title, vm.CurrentItem!.Title); // 点行即跳播(拖拽阈值内 = 普通 click)
        Assert.NotEqual(before, vm.CurrentItem.Title);
    });
}
