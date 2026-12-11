using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.Views.Shell;
using TKCode.Arc;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using ArcInput = TKCode.Arc.Input;
using ArcWindow = TKCode.Arc.ArcWindow;
using ArcTitleBar = TKCode.Arc.TitleBar;
using MorphSelect = TKCode.Arc.MorphSelect;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Shell;

/// <summary>
/// 标题栏居中搜索簇(原型 .titlebar-search/.search-pop)的界面行为:点击输入框弹联想层
/// (曲库源行 + 最近词),输入即联想(点行直接播放),切电台档收起曲库源行、占位切换。
/// </summary>
public sealed class MusicTitleSearchViewUiTests : MusicUiTests
{
    /// <summary>把搜索簇装进真窗口:模块 VM 用真库(种子三首),提交回调只记词(导航是宿主的事)。</summary>
    private static async Task<(MusicUiWindow Ui, TitleSearchViewModel Vm, List<string> MusicSubmitted)> HostAsync()
    {
        var ui = new MusicUiWindow();
        var musicSubmitted = new List<string>();
        var vm = new TitleSearchViewModel(ui.Module.Search, ui.Module.Radio, ui.Library.Bus,
            q => { musicSubmitted.Add(q); return Task.CompletedTask; }, _ => { },
            ui.Library.Service<Domain.Search.IRadioSearchHistory>());
        var view = new MusicTitleSearchView { DataContext = vm };
        ui.Window.Content = view;
        await HeadlessUi.SettleAsync();
        return (ui, vm, musicSubmitted);
    }

    private static ArcInput InputOf(MusicUiWindow ui) =>
        ui.Window.GetVisualDescendants().OfType<ArcInput>().First(b => b.Name == "QueryInput");

    /// <summary>联想层 Popup(逻辑树可达;其内容渲染在独立 PopupRoot,不在主窗口可视树里)。</summary>
    private static Popup PopupOf(MusicUiWindow ui) =>
        ui.Window.GetLogicalDescendants().OfType<Popup>()
            .Single(p => p.Child is Border b && b.Classes.Contains("searchpop"));

    /// <summary>联想层浮层内容里实际可见的某类控件(扫 Popup 自身的可视子树)。</summary>
    private static IEnumerable<T> PopupVisible<T>(MusicUiWindow ui) where T : Control =>
        PopupOf(ui).Child!.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);

    /// <summary>曲库源选择器(Arc MorphSelect;原型 .pop-source select)在浮层里的实例。</summary>
    private static MorphSelect? SourceSelect(MusicUiWindow ui) =>
        PopupVisible<MorphSelect>(ui).FirstOrDefault();

    private static List<MorphSelect> SourceBoxes(MusicUiWindow ui) =>
        PopupVisible<MorphSelect>(ui).ToList();

    private static RadioButton RadioScopeOf(MusicUiWindow ui) =>
        ui.Window.GetVisualDescendants().OfType<RadioButton>()
            .First(c => c.Classes.Contains("scopeopt") && c.Content?.ToString() == Tr.R(Lang.Search.ScopeRadio));

    [Fact]
    public Task ClickInput_OpensPopup_WithCatalogSourceRow_AndRecentWords() => Ui(async () =>
    {
        var (ui, vm, _) = await HostAsync();
        await ui.Module.Search.RunSearchAsync("歌A"); // 记一条历史

        await HeadlessUi.ClickAsync(ui.Window, InputOf(ui));
        await HeadlessUi.SettleAsync();

        Assert.True(vm.PopupOpen);
        Assert.True(PopupOf(ui).IsOpen);
        Assert.Single(SourceBoxes(ui)); // 音乐档:曲库源选择器可见(首装默认网易云,记忆为空)
        Assert.Equal("netease", vm.SelectedGdSource?.Id);
        Assert.Single(PopupVisible<TextBlock>(ui).Where(t => t.Text == "歌A")); // 最近词行(ToolTip 承载全词)
    });

    [Fact]
    public Task Typing_LiveSuggests_ClickPlaysDirectly() => Ui(async () =>
    {
        // 联想真检索(M165-2):打字防抖后查所选曲库源(假源回两首),点行 = 整联想列入队该行起播。
        var (ui, vm, musicSubmitted) = await HostAsync();
        using var stub = new GdStub();
        stub.AddSource(ui.Library.Database);
        MusicPlayRequestedEvent? played = null;
        ui.Library.Bus.Subscribe<MusicPlayRequestedEvent>(e => played = e);

        var input = InputOf(ui);
        await HeadlessUi.ClickAsync(ui.Window, input); // 弹层开
        await HeadlessUi.TypeIntoAsync(ui.Window, input, "黄龄");
        await HeadlessUi.WaitUntilAsync(() => vm.Suggestions.Count == 2, 5000);

        Assert.Equal("黄龄", vm.Text);
        var row = Assert.IsType<ViewModels.Rows.SearchResultRowViewModel>(vm.Suggestions[0]);
        Assert.Equal("晴天", row.Title); // 假源应答首行

        var playKey = HeadlessUi.Visible<ArcButton>(ui.Window)
            .Union(PopupVisible<ArcButton>(ui))
            .First(b => b.DataContext == row); // 联想行本体(点行即播,渲染在 PopupRoot 浮层)
        var popupTop = TopLevel.GetTopLevel(playKey) ?? ui.Window;
        await HeadlessUi.ClickAsync(popupTop, playKey);
        await HeadlessUi.SettleAsync();

        Assert.False(vm.PopupOpen);
        Assert.NotNull(played); // 直接播放:走总线到播放中心
        Assert.Equal(2, played!.Items.Count); // 整联想列入队
        Assert.Equal(0, played.StartIndex); // 从点中的那行(第 0 位)起播
        Assert.Empty(musicSubmitted); // 点结果不是提交
    });

    [Fact]
    public Task RadioScope_HidesCatalogSourceRow_AndSwitchesPlaceholder() => Ui(async () =>
    {
        var (ui, vm, _) = await HostAsync();
        await HeadlessUi.ClickAsync(ui.Window, InputOf(ui));
        await HeadlessUi.SettleAsync();
        Assert.Single(SourceBoxes(ui)); // 音乐档:曲库源行在

        await HeadlessUi.ClickAsync(ui.Window, RadioScopeOf(ui));
        await HeadlessUi.SettleAsync();

        Assert.Equal(TitleSearchViewModel.ScopeRadio, vm.Scope);
        Assert.True(vm.IsRadioScope);
        Assert.Empty(SourceBoxes(ui)); // 电台档:曲库源行收起
        Assert.Equal(Tr.R(Lang.Search.TitlebarRadioPlaceholder), InputOf(ui).PlaceholderText); // 占位随档切换
        Assert.True(PopupOf(ui).IsOpen); // 切档弹层仍在,内容按新档重算
    });

    /// <summary>回归:真机同款宿主(ArcWindow.TitleBar.CenterContent,48px 标题栏裁剪)下点击输入框,
    /// 联想层要弹出并摆在簇底下方 8px、水平居中(原型 .search-pop 摆位)——布局内 Border 会被标题栏整段裁掉。</summary>
    [Fact]
    public Task HostedInArcTitleBar_ClickInput_PopupOpensBelowCluster() => Ui(async () =>
    {
        var library = new MusicTestLibrary();
        library.SeedThreeTracks();
        library.Module.Reload();
        var vm = new TitleSearchViewModel(library.Module.Search, library.Module.Radio, library.Bus,
            _ => Task.CompletedTask, _ => { },
            library.Service<Domain.Search.IRadioSearchHistory>());
        var view = new MusicTitleSearchView { DataContext = vm };
        var win = new ArcWindow
        {
            Width = 1280,
            Height = 820,
            TitleBar = new ArcTitleBar { CenterContent = view },
            Content = new Grid(),
        };
        win.Show();
        await HeadlessUi.SettleAsync();

        try
        {
            var input = win.GetVisualDescendants().OfType<ArcInput>().First(b => b.Name == "QueryInput");
            await HeadlessUi.ClickAsync(win, input);
            await HeadlessUi.SettleAsync();

            var popup = win.GetVisualDescendants().OfType<MusicTitleSearchView>().First()
                .GetVisualDescendants().OfType<Popup>().First();
            Assert.True(vm.PopupOpen, "PopupOpen=false");
            Assert.True(popup.IsOpen, "popup.IsOpen=false(点击未弹出)");

            // 曲库源选择器要在浮层里真渲染出来(模板已应用、有实际尺寸),而不是只"可见属性为真"
            var select = popup.Child!.GetVisualDescendants().OfType<MorphSelect>().Single();
            Assert.True(select.IsEffectivelyVisible, "曲库源选择器不可见");
            Assert.True(select.Template != null, "曲库源选择器模板未应用");
            Assert.True(select.Bounds.Height > 10 && select.Bounds.Width > 40,
                $"曲库源选择器实渲染 {select.Bounds.Width:0}×{select.Bounds.Height:0}");
            Assert.Equal("netease", vm.SelectedGdSource?.Id); // 首装默认网易云(目录默认)

            // 摆位:弹层面板与簇各取屏幕坐标(跨 PopupRoot 用 PointToScreen)对比
            var panel = Assert.IsType<Border>(popup.Child);
            var panelTop = panel.PointToScreen(new Point(0, 0));
            var clusterCenterBottom = view.PointToScreen(new Point(view.Bounds.Width / 2, view.Bounds.Height));
            Assert.True(panel.Bounds.Height > 20,
                $"弹层面板只有 {panel.Bounds.Height} 高(疑被裁剪)");
            Assert.True(Math.Abs(panelTop.X + panel.Bounds.Width / 2 - clusterCenterBottom.X) < 8,
                $"弹层未水平居中于簇:面板中心 X={panelTop.X + panel.Bounds.Width / 2:0},簇中心 X={clusterCenterBottom.X:0}");
            Assert.True(Math.Abs(panelTop.Y - clusterCenterBottom.Y - 8) < 4,
                $"弹层未落在簇底下方 8px:面板顶 Y={panelTop.Y:0},簇底 Y={clusterCenterBottom.Y:0}");
        }
        finally
        {
            win.Close();
            library.Dispose();
        }
    });
}
