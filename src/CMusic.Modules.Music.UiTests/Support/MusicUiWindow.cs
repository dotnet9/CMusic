using Avalonia.VisualTree;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using CMusic.Modules.Music.Views.Shell;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels;
using CMusic.Modules.Music.ViewModels.Pages;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>
/// 一扇真实渲染的音乐主区窗口:内容顶栏 + 页面区绑到完整模块对象图(夹具),1360×860 与桌面主窗口同量级。
/// 所有用例都经它拿到窗口、模块与播放中心;Dispose 时关窗并销毁整棵对象图。
/// </summary>
public sealed class MusicUiWindow : IDisposable
{
    public MusicUiWindow()
    {
        Library = new MusicTestLibrary();
        Library.SeedThreeTracks();
        Library.Module.Reload();
        Shell = new MusicUiShell(Library);
        Window = new Window
        {
            Title = "CMusic UI Tests",
            Width = 1360,
            Height = 860,
            Content = new MusicTestShell { DataContext = Shell },
        };
        Window.Show();
    }

    public MusicTestLibrary Library { get; }

    /// <summary>测试壳数据面(面包屑 / 播放页占位走真实的 ShellContentState)。</summary>
    public MusicUiShell Shell { get; }

    public Window Window { get; }

    /// <summary>音乐模块门面(页面 VM 都从它取)。</summary>
    public CMusic.Modules.Music.ViewModels.MusicViewModel Module => Library.Module;

    public MusicPageState Page => Library.Page;

    /// <summary>换到某个分类并等页面装载、绑定落定。</summary>
    public async Task GoToAsync(string category)
    {
        Page.Category = category;
        await HeadlessUi.SettleAsync();
    }

    /// <summary>标题栏搜索簇的输入框(主区唯一的搜索输入;Enter 走联想层提交:音乐落搜索页 / 电台落电台页)。</summary>
    public TextBox SearchBox =>
        Window.GetVisualDescendants().OfType<MusicTitleSearchView>().First()
            .GetVisualDescendants().OfType<TextBox>().First();

    /// <summary>在顶栏搜索框输入关键词并回车,等这一次搜索收尾(搜索词已落、装载态已退);框里已有文字时全选后输入新词。</summary>
    public async Task SearchAsync(string keyword)
    {
        var box = SearchBox;
        box.SelectAll();
        await HeadlessUi.TypeIntoAsync(Window, box, keyword);
        await HeadlessUi.PressEnterAsync(Window);
        await HeadlessUi.WaitUntilAsync(() =>
            Module.Search.SearchQuery == keyword && !Module.Search.ShowSearchLoading);
    }

    /// <summary>清空标题栏搜索框(不发搜索;搜索引导区按「有没有搜过」恢复显示)。</summary>
    public async Task ClearSearchBoxAsync()
    {
        var box = SearchBox;
        box.SelectAll();
        box.Text = string.Empty;
        await HeadlessUi.SettleAsync();
    }

    public void Dispose()
    {
        Window.Close();
        Dispatcher.UIThread.RunJobs();
        Library.Dispose();
    }
}
