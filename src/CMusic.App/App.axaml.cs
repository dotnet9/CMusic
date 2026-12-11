using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia;
using CMusic.App.Views;
using CMusic.Infrastructure.Library;
using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.ViewModels;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using CodeWF.Toolkit.EventBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CMusic.App;

public partial class App : Avalonia.Application
{
    /// <summary>产品身份:品牌文案/模块集/MCP 端口;三个产品各不相同。</summary>
    /// <summary>产品配置:从应用输出目录 product.json 加载,用户目录可覆盖。</summary>
    public static readonly ShellProduct Product = LoadProduct();

    private static ShellProduct LoadProduct()
    {
        // 产品根目录(%LocalAppData%\CMusic):首启把旧共享根 %LocalAppData%\CMusic 的自家文件迁过来。
        var userDataDir = CMusic.Core.Data.AppData.EnsureProductRoot("cmusic");
#if ANDROID
        // Android:product.json 以 asset(assets/brand/cmusic/product.json)随包,文件式加载前先落盘到用户目录
        var embeddedPath = Path.Combine(userDataDir, "product.json");
        using var asset = Android.App.Application.Context.Assets!.Open("brand/cmusic/product.json");
        using (var file = File.Create(embeddedPath))
        {
            asset.CopyTo(file);
        }
        return CMusic.Shell.Product.ShellProductFileLoader.Load(embeddedPath, userDataDir, "cmusic");
#else
        return CMusic.Shell.Product.ShellProductFileLoader.Load(
            Path.Combine(AppContext.BaseDirectory, "product.json"),
            userDataDir,
            "cmusic");
#endif
    }

    /// <summary>应用级宿主:服务注册集中在 <see cref="BuildHost" />,界面只取用。</summary>
    public IHost AppHost { get; private set; } = null!;

    public override void Initialize() => AvaloniaXamlLoader.Load(this); // XamlIl 要求类型内可见 Load 调用,否则 AVLN3000 跳过整个程序集的 populate 发射

    public override void OnFrameworkInitializationCompleted()
    {
        AppHost = BuildHost();
        AppHost.Start();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainVm = AppHost.Services.GetRequiredService<MusicAppViewModel>();
            // --resume 启动开关:开库装回队列快照后直接从游标起播(验证/演示用;平时装回不自动播,M110)。
            mainVm.RequestStartupResume = desktop.Args.Contains("--resume");
            // 外观赶在首帧之前套上(上次选的深浅):壳视图 Loaded 里那次因幂等不会重复套。
            mainVm.Appearance.Initialize();
            desktop.MainWindow = new MainWindow { DataContext = mainVm };
            // MCP 服务随应用启动恢复(开关开着就监听);本地模型开关开着也顺手把服务拉起来。
            _ = mainVm.Mcp.InitializeAsync();
            _ = mainVm.LocalLlm.RefreshAsync();
            desktop.ShutdownRequested += (_, _) =>
            {
                mainVm.LocalLlm.Shutdown();
                _ = mainVm.Mcp.ShutdownAsync();
                _ = AppHost.StopAsync(TimeSpan.FromSeconds(3));
            };
        }
        else if (ApplicationLifetime is IActivityApplicationLifetime factoryLifetime)
        {
            // 移动端(Avalonia 12):活动生命周期用工厂供给壳层视图。
            factoryLifetime.MainViewFactory = () => new ProductShellView
            {
                DataContext = AppHost.Services.GetRequiredService<MusicAppViewModel>(),
            };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new ProductShellView
            {
                DataContext = AppHost.Services.GetRequiredService<MusicAppViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static IHost BuildHost()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();

        // 数据根目录:产品根(%LocalAppData%\CMusic),旁挂数据/设置都在这;旧 settings.json 回落。
        var dataRoot = App.Product.DataRoot;
        var settingsPath = Path.Combine(dataRoot, "settings.cmusic.json");
        builder.Services.AddSingleton(new SettingsStore(settingsPath,
            Path.Combine(dataRoot, "settings.json"), App.Product.DefaultMcpPort));
        builder.Services.AddSingleton<ILibrarySessionFactory>(new LibrarySessionFactory(dataRoot,
            CMusic.Core.Data.AppData.LegacyRoot()));
        builder.Services.AddSingleton<Func<VideoPlayerSession>>(() => VideoPlayerSession.CreateShared());
        // 进程内事件总线:模块之间、模块与宿主之间只经这条总线通信(单例,全应用一条)。
        builder.Services.AddSingleton<IEventBus>(InProcessEventBus.Instance);
        builder.Services.AddSingleton<MusicAppViewModel>(sp => ActivatorUtilities.CreateInstance<MusicAppViewModel>(
            sp, App.Product, sp.GetRequiredService<ILibrarySessionFactory>(),
            sp.GetRequiredService<Func<VideoPlayerSession>>(),
            sp.GetRequiredService<SettingsStore>()));

        return builder.Build();
    }
}
