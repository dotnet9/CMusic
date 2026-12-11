using System.Text.Json;
using System.Text.RegularExpressions;
using CMusic.Shell.Product;

using Xunit;

namespace CMusic.App.Tests;

/// <summary>
/// 卡带(CMusic)产品契约:brand/cmusic/product.json 是名字/端口/配色的唯一权威源;
/// Android/iOS 桌面名必须与它一致(sync-product-manifests 盖章正确性的守护)。
/// </summary>
public sealed class ProductContractTests
{
    [Fact]
    public void ProductJson_HoldsCanonicalContract()
    {
        var root = FindRepoRoot();
        var json = File.ReadAllText(Path.Combine(root, "brand", "cmusic", "product.json"));

        var product = ShellProductFileLoader.FromJson(json);

        Assert.Equal("cmusic", product.Id);
        Assert.Equal("CMusic", product.Brand);
        Assert.Equal("卡带", product.ChineseName);
        Assert.Equal(17920, product.DefaultMcpPort);
        Assert.Equal("music", product.DefaultModule);
        Assert.Equal("highrisk", product.DefaultAiApproval); // 原型默认「高危询问」
        Assert.Matches("^#[0-9A-Fa-f]{6}$", product.AccentHex);
        Assert.Contains("music", product.AlwaysModules);
    }

    [Fact]
    public void DefaultAiApproval_FollowsThePrototype()
    {
        var root = FindRepoRoot();
        var html = File.ReadAllText(Path.Combine(root, "design", "CMusic.html"));

        // 原型默认档 = 设置页审批键的初始键面
        var match = Regex.Match(html, "<button id=\"aiApproval\">([^<]+)</button>");
        Assert.True(match.Success, "原型里找不到 #aiApproval 键");
        var expected = match.Groups[1].Value switch
        {
            "每次询问" => "each",
            "高危询问" => "highrisk",
            "自动" => "auto",
            var other => throw new InvalidOperationException("原型审批键面无法识别:" + other),
        };

        var json = File.ReadAllText(Path.Combine(root, "brand", "cmusic", "product.json"));
        Assert.Equal(expected, ShellProductFileLoader.FromJson(json).DefaultAiApproval);
    }

    [Fact]
    public void PlatformManifests_AgreeWithChineseName()
    {
        var root = FindRepoRoot();
        var chineseName = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "brand", "cmusic", "product.json")))
            .RootElement.GetProperty("chineseName").GetString();

        var activity = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "Platforms", "Android", "MainActivity.cs"));
        var manifest = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "Platforms", "Android", "AndroidManifest.xml"));
        var plist = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "Platforms", "iOS", "Info.plist"));

        Assert.Contains($"Label = \"{chineseName}\"", activity);
        Assert.Contains($"android:label=\"{chineseName}\"", manifest);
        Assert.Contains($"<string>{chineseName}</string>", plist);
    }

    [Fact]
    public void TitleBar_HasNoSettingsGear_SettingsLivesInTheSidebar()
    {
        var root = FindRepoRoot();
        var titleBar = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "MainWindow.axaml"));
        var sidebarView = File.ReadAllText(Path.Combine(
            root, "src", "CMusic.Modules.Music", "Views", "Shell", "MusicSidebarView.axaml"));

        // 原型定稿:标题栏齿轮已移除,设置入口固定在侧栏底部(⚙ 设置行,Shell Nav.Settings 文案)。
        Assert.Equal(0, titleBar.Split("Classes=\"titletool\"").Length - 1);
        Assert.DoesNotContain("Kind=\"Settings\"", titleBar);
        Assert.Contains("Tag=\"action:shell:settings\"", sidebarView);
        Assert.Contains("CMusic_Shell.Nav.Settings", sidebarView);
        Assert.DoesNotContain("Kind=\"Moon\"", titleBar);
        Assert.DoesNotContain("Kind=\"Sun\"", titleBar);
        Assert.DoesNotContain("Appearance.ToggleCommand", titleBar);
    }

    [Fact]
    public void MainWindow_HasAMinimumSize_TheTitlebarSearchNeverClips()
    {
        // 标题栏中央搜索簇(单选 + 200px 框)在窗口宽度不足时会被右侧窗口键裁掉:
        // MinWidth=640 保证簇完整(实机:560px 裁、640px 完整);MinHeight 只是常规下限。
        var root = FindRepoRoot();
        var titleBar = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "MainWindow.axaml"));

        Assert.Contains("MinWidth=\"640\"", titleBar);
        Assert.Contains("MinHeight=\"380\"", titleBar);
    }

    [Fact]
    public void StartupResumeSwitch_IsWiredFromCommandLineArgs()
    {
        // --resume 启动开关(M169):桌面宿主把参数接到外壳的 RequestStartupResume,
        // 开库装回快照后直接起播;平时不带开关仍是「装回不自动播」(M110)。
        var root = FindRepoRoot();
        var app = File.ReadAllText(Path.Combine(root, "src", "CMusic.App", "App.axaml.cs"));

        Assert.Contains("RequestStartupResume", app);
        Assert.Contains("\"--resume\"", app);
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CMusic.slnx")))
        {
            dir = dir.Parent!;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
