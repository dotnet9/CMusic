using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Shell.Views;
using CommunityToolkit.Mvvm.Input;
using TKCode.Arc;
using ContextMenu = TKCode.Arc.ContextMenu;
using Xunit;

namespace CMusic.Modules.Music.UiTests.Menus;

/// <summary>
/// Arc 菜单的两条用法都真的画得出、点得动:代码里临时弹(ArcMenu)与挂在控件上(ContextMenu.Menu 附件)。
/// 相纸 / 包场的侧栏「删除源」右键菜单与包场的站点右键菜单靠它们——那两个产品没有界面测试工程,机制在这里背书。
/// </summary>
public sealed class ArcMenuUiTests : MusicUiTests
{
    [Fact]
    public Task Show_OpensARealMenuAtThePoint_AndRunsTheEntryOnClick() => Ui(async () =>
    {
        var window = NewWindow(out var target);
        var ran = new List<string>();

        var menu = ArcMenu.Show(target, new Point(30, 15), new MenuEntry
        {
            Header = "删除源",
            Command = new RelayCommand(() => ran.Add("删除源")),
        });

        await HeadlessUi.SettleAsync(); // 菜单面刚挂进窗口浮层,等一拍版面落定

        Assert.True(menu.IsOpen);
        var entry = Assert.Single(menu.GetVisualDescendants().OfType<MenuEntry>());
        Assert.Equal("删除源", entry.Header);
        Assert.True(entry.Bounds.Height >= 34); // 真画出来了(原生 ContextMenu 量出来是 0×0)
        var at = target.TranslatePoint(new Point(30, 15), window)!.Value;
        var corner = menu.TranslatePoint(default, window)!.Value;
        Assert.InRange(corner.X, at.X - 2, at.X + 2); // 在给的点弹
        Assert.InRange(corner.Y, at.Y - 2, at.Y + 2);

        await HeadlessUi.ClickAsync(window, entry);

        Assert.Equal(["删除源"], ran);
        Assert.False(menu.IsOpen);
        window.Close();
    });

    [Fact]
    public Task AttachedMenu_OpensOnRightClick_AndTheEntrySeesTheDataOfTheControl() => Ui(async () =>
    {
        var window = NewWindow(out var target);
        target.DataContext = "站点甲"; // 包场站点右键菜单据它认出是哪个站点
        var seen = new List<string?>();
        var entry = new MenuEntry { Header = "删除站点" };
        var menu = new MenuSurface();
        menu.Items.Add(entry);
        menu.ItemClicked += (_, e) => seen.Add(e.Entry.DataContext as string); // 包场站点右键菜单的接法
        ContextMenu.SetMenu(target, menu);

        await HeadlessUi.RightClickAsync(window, target);

        Assert.True(menu.IsOpen);
        Assert.True(entry.Bounds.Height >= 34);

        await HeadlessUi.ClickAsync(window, entry);

        Assert.Equal(["站点甲"], seen);
        Assert.False(menu.IsOpen);
        window.Close();
    });

    private static Window NewWindow(out Border target)
    {
        target = new Border
        {
            Width = 120,
            Height = 30,
            Margin = new Thickness(40, 50, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = Brushes.Orange,
            Child = new TextBlock { Text = "站点" },
        };
        var window = new Window { Title = "ArcMenu", Width = 600, Height = 400, Content = new Panel { Children = { target } } };
        window.Show();
        return window;
    }
}
