using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.ViewModels.Settings;
using CMusic.Infrastructure.Platform;
using CodeWF.Toolkit.EventBus;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings;

/// <summary>
/// 设置页数据面(原型定稿:只有外壳级的卡——外观 / AI / 关于 + 共享层本机模型 / MCP;随库三卡已删):
/// 进设置页各卡重读状态;「← 返回」的目标是进设置前最后待过的模块。
/// 这里不走红外壳的真开库(它会初始化全局 i18n,污染同进程其它用例的文案断言);真开库链路由界面自动化覆盖。
/// </summary>
public sealed class MusicSettingsViewModelTests : IDisposable
{
    private readonly List<IDisposable> _owned = [];

    [Fact]
    public void ShellLevelCards_AreAlwaysThere()
    {
        var page = NewApp().SettingsPage;

        Assert.NotNull(page.Appearance);
        Assert.NotNull(page.Ai);
        Assert.Equal("CMusic · 卡带", page.About.ProductLine);
    }

    [Fact]
    public void ReturnTarget_IsTheModuleYouCameFrom()
    {
        var app = NewApp();
        Assert.Equal("music", app.SettingsPage.ReturnTarget); // 没待过别处:音乐

        app.CurrentModule = "settings";
        Assert.Equal("music", app.SettingsPage.ReturnTarget);

        app.CurrentModule = "ai";
        app.CurrentModule = "settings";

        Assert.Equal("ai", app.SettingsPage.ReturnTarget); // 停在设置里不覆盖目标
    }

    private MusicAppViewModel NewApp()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"cmusic-settings-vm-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _owned.Add(new DirectoryCleanup(dir));
        var app = new MusicAppViewModel(MusicTestProducts.CMusic, sessionFactory: null!, playerFactory: () => null!,
            new SettingsStore(Path.Combine(dir, "settings.json")), new EventBus());
        _owned.Add(app);
        return app;
    }

    public void Dispose()
    {
        foreach (var owned in _owned)
        {
            owned.Dispose();
        }
    }

    /// <summary>退出用例时删临时目录(被占用就留着,不污染断言)。</summary>
    private sealed class DirectoryCleanup(string dir) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
