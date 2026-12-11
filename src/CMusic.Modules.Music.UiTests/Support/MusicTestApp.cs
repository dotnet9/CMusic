using Avalonia.Controls;
using CMusic.Content.Ai;
using CMusic.Infrastructure.Library;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Shell;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>
/// 真外壳的无头宿主:真 <see cref="MusicAppViewModel" />(真会话工厂)+ 真开库链路(首扫入库、挂模块、挂设置页),
/// 主区缺省是 <see cref="MusicTestAppShell" />;验长在真产品壳上的界面(如 AI 浮窗)时换成真 <see cref="ProductShellView" />。
/// Dispose 时销毁外壳并关窗。
/// </summary>
public sealed class MusicTestApp : IDisposable
{
    /// <param name="trackCount">音乐文件夹里预先放几首 WAV(开库首扫入库)。</param>
    /// <param name="aiClient">助手用的模型客户端(测试注入脚本化应答);缺省同产品一样真连网。</param>
    /// <param name="productShell">主区用真产品壳(侧栏 / 顶栏 / 播放条 / AI 浮窗都在);缺省用精简的测试壳。</param>
    /// <param name="product">换一份产品身份(验产品默认审批档时声明 highrisk);缺省卡带。</param>
    public MusicTestApp(int trackCount = 2, LlmClient? aiClient = null, bool productShell = false,
        CMusic.Shell.ViewModels.ShellProduct? product = null)
    {
        Root = Path.Combine(Path.GetTempPath(), $"cmusic-app-ui-{Guid.NewGuid():N}");
        MusicFolder = Path.Combine(Root, "music");
        Directory.CreateDirectory(MusicFolder);
        for (var i = 1; i <= trackCount; i++)
        {
            WavFile.Write(Path.Combine(MusicFolder, $"歌{i}.wav"));
        }

        Bus = new EventBus();
        App = new MusicAppViewModel(product ?? MusicTestProducts.CMusic, new LibrarySessionFactory(Path.Combine(Root, "data")),
            () => null!, new SettingsStore(Path.Combine(Root, "settings.json")), Bus, aiClient);
        Window = new Window
        {
            Title = "CMusic app UI tests",
            Width = 1360,
            Height = 860,
            Content = productShell
                ? new CMusic.App.Views.ProductShellView { DataContext = App }
                : new MusicTestAppShell { DataContext = App },
        };
        Window.Show();
        ProductShell = productShell;
    }

    public MusicAppViewModel App { get; }

    /// <summary>外壳用的进程内事件总线:用例可以直接往总线上发模块事件(状态行 / toast 反馈)。</summary>
    public EventBus Bus { get; }

    public Window Window { get; }

    /// <summary>主区是不是真产品壳。</summary>
    public bool ProductShell { get; }

    /// <summary>临时根目录(设置文件 / 会话数据都在这下面)。</summary>
    public string Root { get; }

    /// <summary>音乐文件夹(开库扫描入库的那一个)。</summary>
    public string MusicFolder { get; }

    /// <summary>走产品的开库链路(首扫 → 挂模块 → 挂设置页),等装载落定。</summary>
    public async Task OpenAsync()
    {
        // 真产品壳一装载先试恢复上次库、没有就弹欢迎窗:等它走完这一段再显式开库,免得开两遍。
        if (ProductShell)
        {
            await HeadlessUi.SettleAsync();
        }

        await App.OpenLibraryAsync(MusicFolder);
        await HeadlessUi.SettleAsync();
    }

    /// <summary>进设置页并等页面装载。</summary>
    public async Task OpenSettingsAsync()
    {
        await App.NavigateToAsync("settings");
        await HeadlessUi.SettleAsync();
    }

    public void Dispose()
    {
        Window.Close();
        App.Dispose();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 文件被占用(Windows 时序):留临时文件,不污染断言。
        }
    }
}
