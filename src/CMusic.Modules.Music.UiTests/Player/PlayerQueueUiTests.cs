using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Pages;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Player;

/// <summary>
/// 播放队列的管理闭环(原型 queue-item 拖动排序 + 清空;产品用行内 ↑/↓/✕ 键与队列页头「清空队列」等价实现):
/// 点上下移动键行序重排、正在播放的游标跟着内容走、队首队尾的越界键隐藏、清空保留正在播放。
/// </summary>
public sealed class PlayerQueueUiTests : MusicUiTests
{
    [Fact]
    public Task QueueRows_MoveUpDown_AndClearKeepsThePlayingTrack() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);
        ui.Library.NowPlaying.ToggleExpandCommand.Execute(null);
        ui.Library.NowPlaying.ShowQueueTabCommand.Execute(null);
        await HeadlessUi.SettleAsync(400);

        var titles = () => ui.Library.NowPlaying.Queue.Select(r => r.Title).ToArray();
        var startOrder = titles();
        Assert.Equal(3, startOrder.Length); // 种子曲库三首,随机播放整列入队

        // 行内 ↑ 键:把第二行上移到队首(真实点击管线)
        var rows = ui.Window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("qrow")).ToList();
        Assert.Equal(3, rows.Count);
        var upKey = rows[1].GetVisualDescendants().OfType<ArcButton>().FirstOrDefault(b => b.Content as string == "↑");
        Assert.NotNull(upKey);
        await HeadlessUi.ClickAsync(ui.Window, upKey);
        Assert.Equal(startOrder[1], titles()[0]); // 第二行到了队首
        Assert.Equal(startOrder[0], titles()[1]);

        // 移动后游标仍咬住正在播放的曲目
        var vm = ui.Library.NowPlaying;
        Assert.Equal(vm.CurrentItem!.Title, titles()[vm.CurrentIndex]);

        // 队首行的 ↑ 不在、队尾行的 ↓ 不在(越界键隐藏)
        var rowButtons = () => ui.Window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.Classes.Contains("qrow")).ToList();
        Assert.DoesNotContain(rowButtons()[0].GetVisualDescendants().OfType<ArcButton>(), b => (b.Content as string) == "↑" && b.IsEffectivelyVisible);
        Assert.DoesNotContain(rowButtons()[^1].GetVisualDescendants().OfType<ArcButton>(), b => (b.Content as string) == "↓" && b.IsEffectivelyVisible);

        // 清空队列:保留正在播放
        var clear = ui.Window.GetVisualDescendants().OfType<ArcButton>()
            .Single(b => (HeadlessUi.TextOf(b) ?? string.Empty) == Tr.R(Lang.Player.QueueClear));
        await HeadlessUi.ClickAsync(ui.Window, clear);
        var kept = Assert.Single(titles());
        Assert.Equal(vm.CurrentItem!.Title, kept);
        Assert.Equal(Tr.R(Lang.Player.QueueClearedHint), vm.Hint);
    });
}
