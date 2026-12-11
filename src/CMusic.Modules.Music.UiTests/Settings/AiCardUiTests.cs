using Avalonia.Controls;
using CMusic.Infrastructure.Intelligence.Presets;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Settings;

/// <summary>
/// 设置页「AI 助理」卡的真实交互(原型:三颗单键循环键 + 打开助手):点一下换下一档、即生效、即落盘、各弹一条 toast;
/// 「接口配置」点「配置…」才展开,保存才落盘,取消即丢。
/// </summary>
public sealed class AiCardUiTests : MusicUiTests
{
    [Fact]
    public Task TheThreeKeys_CycleLikeThePrototype_AndTakeEffectAtOnce() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var shell = app.App;
        var card = shell.SettingsPage.Ai;
        var window = app.Window;

        // 服务预设:还没配过 → 自定义;DeepSeek → Kimi → GLM → Ollama → 回到 DeepSeek
        Assert.Equal(Tr.R(Lang.Settings.AiPresetCustom), HeadlessUi.TextOf(Key(window, Tr.R(Lang.Settings.AiPresetCustom))));
        await Click(window, Tr.R(Lang.Settings.AiPresetCustom));
        Assert.Equal(AiServicePresets.DeepSeek.BaseUrl, shell.AiBaseUrl);
        Assert.Equal(AiServicePresets.DeepSeek.BaseUrl, shell.Settings.Load().AiBaseUrl); // 点一下就落盘
        await Click(window, "DeepSeek");
        await Click(window, "Kimi");
        Assert.Equal("GLM", HeadlessUi.TextOf(Key(window, "GLM")));
        await Click(window, "GLM");
        Assert.Equal("Ollama", card.ServicePreset.Label);

        // 审批档:每次询问 → 高危询问 → 自动 → 每次询问
        await Click(window, Tr.R(Lang.Settings.AiApprovalAskAlways));
        Assert.Equal("highrisk", shell.AiApprovalMode);
        Assert.Equal("highrisk", shell.Settings.Load().AiApprovalMode);
        await Click(window, Tr.R(Lang.Settings.AiApprovalAskHighRisk));
        Assert.Equal("auto", shell.AiApprovalMode);
        await Click(window, Tr.R(Lang.Settings.AiApprovalAuto));
        Assert.Equal("each", shell.AiApprovalMode);

        // 工具档:标准 → 深全 → 精简 → 标准
        await Click(window, Tr.R(Lang.Settings.AiToolsStandard));
        Assert.Equal("deep", shell.AiToolMode);
        Assert.Equal("deep", shell.Settings.Load().AiToolMode);
        await Click(window, Tr.R(Lang.Settings.AiToolsDeep));
        Assert.Equal("fast", shell.AiToolMode);
        await Click(window, Tr.R(Lang.Settings.AiToolsLite));
        Assert.Equal("standard", shell.AiToolMode);
    });

    [Fact]
    public Task EverySwitch_RaisesAToast() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var toasts = new List<string>();
        app.App.ToastRequested += (_, text) => toasts.Add(text);

        await Click(app.Window, Tr.R(Lang.Settings.AiApprovalAskAlways));
        await Click(app.Window, Tr.R(Lang.Settings.AiToolsStandard));
        await Click(app.Window, Tr.R(Lang.Settings.AiPresetCustom));

        Assert.Equal(
        [
            Tr.F(Lang.Settings.AiApprovalChosenFormat, Tr.R(Lang.Settings.AiApprovalAskHighRisk)),
            Tr.F(Lang.Settings.AiToolsChosenFormat, Tr.R(Lang.Settings.AiToolsDeep)),
            Tr.F(Lang.Settings.AiPresetNeedsKeyFormat, "DeepSeek"), // 这家要 Key 而还没填:顺带提醒
        ], toasts);
    });

    [Fact]
    public Task OpenAssistant_OpensTheDock_WithoutLeavingSettings() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        Assert.False(app.App.IsAiDockOpen);

        await Click(app.Window, Tr.R(Lang.Settings.AiOpen));

        Assert.True(app.App.IsAiDockOpen);
        Assert.True(app.App.ShowSettings);
    });

    [Fact]
    public Task ConfigHint_NamesThePresetTheModelAndWhetherTheKeyIsThere() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var card = app.App.SettingsPage.Ai;

        Assert.Equal(Summary(Tr.R(Lang.Settings.AiPresetCustom), Tr.R(Lang.Settings.AiNoModel), Tr.R(Lang.Settings.AiKeyMissing)), card.ConfigSummary);
        await Click(app.Window, Tr.R(Lang.Settings.AiPresetCustom));
        Assert.Equal(Summary("DeepSeek", "deepseek-chat", Tr.R(Lang.Settings.AiKeyMissing)), card.ConfigSummary);
        for (var hop = 0; hop < 3; hop++)
        {
            await Click(app.Window, card.ServicePreset.Label);
        }

        Assert.Equal(Summary("Ollama", Tr.R(Lang.Settings.AiNoModel), Tr.R(Lang.Settings.AiKeyNotNeeded)), card.ConfigSummary);
        Assert.Contains(card.ConfigSummary, Texts(app.Window)); // 就写在「接口配置」那一行的小字里
    });

    [Fact]
    public Task Config_OpensToEdit_SavingPersists_CancellingDiscards() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var shell = app.App;
        var card = shell.SettingsPage.Ai;
        var window = app.Window;
        Assert.DoesNotContain(HeadlessUi.Visible<TextBox>(window), b => b.PlaceholderText == Tr.R(ShellLang.Settings.AiUrlPlaceholder));

        await Click(window, Tr.R(Lang.Settings.AiConfigButton)); // 配置…:展开

        Assert.True(card.IsConfigOpen);
        await HeadlessUi.TypeIntoAsync(window, Box(window, ShellLang.Settings.AiUrlPlaceholder), "  https://mine.example/v1 ");
        await HeadlessUi.TypeIntoAsync(window, Box(window, ShellLang.Settings.AiKeyPlaceholder), "sk-mine");
        await HeadlessUi.TypeIntoAsync(window, Box(window, ShellLang.Settings.AiModelPlaceholder), "my-model");
        await HeadlessUi.TypeIntoAsync(window, Box(window, ShellLang.Settings.RolePromptWatermark), "先汇报再行动");
        await Click(window, Tr.R(Lang.Settings.AiConfigSave));

        Assert.False(card.IsConfigOpen); // 保存完收起
        var saved = shell.Settings.Load();
        Assert.Equal("https://mine.example/v1", saved.AiBaseUrl); // 去首尾空白后落盘
        Assert.Equal("sk-mine", saved.AiApiKey);
        Assert.Equal("my-model", saved.AiModel);
        Assert.Equal("先汇报再行动", saved.AiRolePrompt);
        Assert.Equal(Tr.R(Lang.Settings.AiPresetCustom), card.ServicePreset.Label); // 自家地址:预设键面变「自定义」
        Assert.Equal(Summary(Tr.R(Lang.Settings.AiPresetCustom), "my-model", Tr.R(Lang.Settings.AiKeySet)), card.ConfigSummary);

        await Click(window, Tr.R(Lang.Settings.AiConfigButton)); // 再展开:带着上次保存的值

        Assert.Equal("https://mine.example/v1", Box(window, ShellLang.Settings.AiUrlPlaceholder).Text);
        await HeadlessUi.TypeIntoAsync(window, Box(window, ShellLang.Settings.AiModelPlaceholder), "-changed");
        await HeadlessUi.ClickIntoViewAsync(window, HeadlessUi.Visible<ArcButton>(window).Single(b => HeadlessUi.TextOf(b) == Tr.R(Lang.View.Cancel)));

        Assert.False(card.IsConfigOpen);
        Assert.Equal("my-model", shell.AiModel); // 取消:改动不落地
        Assert.Equal("my-model", shell.Settings.Load().AiModel);
    });

    private static string Summary(string preset, string model, string keyState) =>
        Tr.F(Lang.Settings.AiConfigSummaryFormat, preset, model, keyState);

    private static Task Click(TopLevel window, string buttonText) =>
        HeadlessUi.ClickIntoViewAsync(window, Key(window, buttonText));

    /// <summary>按键面文字找卡上的键(点过之后键面就换成新档的名字,所以每次都重新找)。</summary>
    private static ArcButton Key(TopLevel window, string text) =>
        HeadlessUi.Visible<ArcButton>(window).Single(b => b.Classes.Contains("setbtn") && HeadlessUi.TextOf(b) == text);

    private static TextBox Box(TopLevel window, string placeholder) =>
        HeadlessUi.Visible<TextBox>(window).Single(b => b.PlaceholderText == Tr.R(placeholder));

    private static string[] Texts(TopLevel window) =>
        [.. HeadlessUi.Visible<TextBlock>(window).Select(t => t.Text ?? string.Empty)];
}
