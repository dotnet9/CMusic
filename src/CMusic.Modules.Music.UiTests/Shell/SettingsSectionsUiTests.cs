using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Shell.Product;
using CMusic.Shell.ViewModels;
using CMusic.Shell.Views;
using CMusic.Shell.Views.Settings;
using ArcCheckbox = TKCode.Arc.Checkbox;
using ArcButton = TKCode.Arc.Button;
using Xunit;
using Lang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Shell;

/// <summary>
/// 共享层设置分区拆成四个可组合视图之后的回归:组合体仍是「外观 / AI 助理 / 本地语言模型 / MCP + 保存键」按序;
/// AI 分区单独嵌出去时预设与两排芯片照旧写回外壳;MCP 分区的开关照旧回写;
/// 外壳开关(附加属性)关掉后卡片的描边、圆角、内边距、底色全部归零。
/// </summary>
public sealed class SettingsSectionsUiTests : MusicUiTests
{
    [Fact]
    public Task CoreView_IsTheFourSectionsInOrder_AndEndsWithSave() => Ui(async () =>
    {
        var window = new Window { Width = 1100, Height = 800, Content = new SettingsCoreView() };
        window.Show();
        try
        {
            await HeadlessUi.SettleAsync();

            var sections = window.GetVisualDescendants().OfType<UserControl>()
                .Where(c => c is AppearanceSection or AiSection or LocalLlmSection or McpSection)
                .Select(c => c.GetType())
                .ToList();
            Assert.Equal(
                [typeof(AppearanceSection), typeof(AiSection), typeof(LocalLlmSection), typeof(McpSection)],
                sections);
            Assert.Contains(HeadlessUi.Visible<ArcButton>(window), b => HeadlessUi.TextOf(b) == Tr.R(Lang.Settings.Save));
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task AiSection_PresetAndChips_WriteBackToTheShell() => Ui(async () =>
    {
        var dir = NewDirectory();
        try
        {
            var vm = NewShell(dir);
            await WithContentAsync(new AiSection { DataContext = vm }, async window =>
            {
                await HeadlessUi.ClickAsync(window, Tagged(window, "glm"));

                Assert.Equal("https://open.bigmodel.cn/api/paas/v4", vm.AiBaseUrl);
                Assert.Equal("glm-4-flash", vm.AiModel);
                Assert.Equal(Tr.R(Lang.Settings.PresetHint), vm.StatusLine);

                await HeadlessUi.ClickAsync(window, Tagged(window, "highrisk"));

                Assert.Equal("highrisk", vm.AiApprovalMode);
                Assert.Equal("▸ " + Tr.R(Lang.Settings.ApprovalHighRisk), HeadlessUi.TextOf(Tagged(window, "highrisk")));
                Assert.Equal(Tr.R(Lang.Settings.ApprovalEach), HeadlessUi.TextOf(Tagged(window, "each"))); // 没激活的芯片无前缀

                await HeadlessUi.ClickAsync(window, Tagged(window, "deep"));

                Assert.Equal("deep", vm.AiToolMode);
                Assert.Equal("▸ " + Tr.R(Lang.Settings.ToolTierDeep), HeadlessUi.TextOf(Tagged(window, "deep")));
            });
        }
        finally
        {
            DeleteDirectory(dir);
        }
    });

    [Fact]
    public Task McpSection_ShowsTheShellState_AndTheToggleWritesBack() => Ui(async () =>
    {
        var dir = NewDirectory();
        try
        {
            var vm = NewShell(dir);
            var section = new McpSection { DataContext = vm };
            await WithContentAsync(section, async _ =>
            {
                var status = section.FindControl<TextBlock>("McpStatus")!;
                var toggle = section.FindControl<ArcCheckbox>("McpToggle")!;

                Assert.Equal(vm.Mcp.StatusText, status.Text);
                Assert.Equal(vm.Mcp.Enabled, toggle.IsChecked);

                toggle.IsChecked = true; // 用户点开关:与运行时状态不一致即为真操作

                Assert.True(vm.Mcp.Enabled);
            });
        }
        finally
        {
            DeleteDirectory(dir);
        }
    });

    [Fact]
    public Task ShowChrome_Off_DropsTheCardChrome() => Ui(async () =>
    {
        var card = new AppearanceSection();
        var bare = new AppearanceSection();
        SettingsChrome.SetShowChrome(bare, false); // 宿主自带卡片版式:只取内容

        await WithContentAsync(new StackPanel { Children = { card, bare } }, async _ =>
        {
            var chrome = Chrome(card);
            Assert.Equal(new Thickness(16), chrome.Padding);
            Assert.Equal(new Thickness(1), chrome.BorderThickness);
            Assert.Equal(new CornerRadius(18), chrome.CornerRadius);
            Assert.NotNull(chrome.Background);
            Assert.DoesNotContain("chromeless", chrome.Classes);

            var flat = Chrome(bare);
            Assert.Equal(default(Thickness), flat.Padding);
            Assert.Equal(default(Thickness), flat.BorderThickness);
            Assert.Equal(default(CornerRadius), flat.CornerRadius);
            Assert.Equal(Colors.Transparent, (flat.Background as ISolidColorBrush)?.Color);
            Assert.Contains("chromeless", flat.Classes);
        });
    });

    private static Border Chrome(UserControl section) =>
        section.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("sectionchrome"));

    private static ArcButton Tagged(TopLevel window, string tag) =>
        HeadlessUi.Visible<ArcButton>(window).Single(b => b.Tag as string == tag);

    /// <summary>把一块内容摆进无头窗口显示,跑完用例体后关窗。</summary>
    private static async Task WithContentAsync(Control content, Func<Window, Task> body)
    {
        var window = new Window { Width = 1100, Height = 800, Content = content };
        window.Show();
        try
        {
            await HeadlessUi.SettleAsync();
            await body(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static ShellViewModel NewShell(string dir) =>
        new(ShellProductFileLoader.FromJson("""
            {
              "id": "cmusic", "brand": "CMusic", "chineseName": "卡带",
              "windowTitle": "本地优先的音乐库", "welcomeTagline": "把声音，听清楚",
              "defaultModule": "music", "alwaysModules": ["music", "ai"],
              "optionalModules": [], "accentHex": "#E85570", "defaultMcpPort": 17920
            }
            """), sessionFactory: null!, playerFactory: () => null!,
            settings: new SettingsStore(Path.Combine(dir, "settings.json")));

    private static string NewDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"cmusic-settings-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void DeleteDirectory(string dir)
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
