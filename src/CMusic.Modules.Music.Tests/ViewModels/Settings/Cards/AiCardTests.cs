using CMusic.Infrastructure.Intelligence.Presets;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Settings.Cards;
using CMusic.Modules.Music.ViewModels.Shell;
using CodeWF.Toolkit.EventBus;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings.Cards;

/// <summary>
/// 设置页「AI 助理」卡:三颗单键循环键点一下即切换、即生效、即落盘,并各发一条 toast;
/// 别处改了设置键面跟着变;「打开助手」开浮窗;接口配置是「抄草稿 → 保存才写回」的表单。
/// 文案走资源,这里没注册语言插件,断言看键名。
/// </summary>
public sealed class AiCardTests : IDisposable
{
    private readonly List<IDisposable> _owned = [];
    private readonly EventBus _bus = new();
    private readonly List<string> _toasts = [];

    public AiCardTests() => _bus.Subscribe<MusicToastEvent>(e => _toasts.Add(e.Text));

    public void Dispose()
    {
        foreach (var owned in _owned)
        {
            owned.Dispose();
        }
    }

    [Fact]
    public void PresetKey_CyclesThroughTheCatalog_AndAppliesAddressAndModelAtOnce()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;
        Assert.Equal(AiCard.CustomPresetKey, card.ServicePreset.Value); // 还没配过:自定义

        card.ServicePreset.Cycle();

        Assert.Equal("deepseek", card.ServicePreset.Value);
        Assert.Equal(AiServicePresets.DeepSeek.BaseUrl, app.AiBaseUrl);
        Assert.Equal("deepseek-chat", app.AiModel);

        card.ServicePreset.Cycle();
        Assert.Equal("kimi", card.ServicePreset.Value);
        card.ServicePreset.Cycle();
        Assert.Equal("glm", card.ServicePreset.Value);
        Assert.Equal("glm-4-flash", app.AiModel);

        card.ServicePreset.Cycle();
        Assert.Equal("ollama", card.ServicePreset.Value);
        Assert.Equal(string.Empty, app.AiModel); // 本地服务:模型名留给人填

        card.ServicePreset.Cycle();
        Assert.Equal("deepseek", card.ServicePreset.Value); // 末档回头
    }

    [Fact]
    public void PresetKey_IsPersistedTheMomentYouClick()
    {
        var (app, settingsPath) = NewApp();

        app.SettingsPage.Ai.ServicePreset.Cycle();

        var saved = new SettingsStore(settingsPath).Load();
        Assert.Equal(AiServicePresets.DeepSeek.BaseUrl, saved.AiBaseUrl);
        Assert.Equal("deepseek-chat", saved.AiModel);
    }

    [Fact]
    public void CustomAddress_ShowsAsCustom_AndClickingLandsOnTheFirstPreset()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;
        app.AiBaseUrl = "https://my-proxy.example/v1";

        Assert.Equal(AiCard.CustomPresetKey, card.ServicePreset.Value); // 键面跟着地址变,不用手动刷新
        card.ServicePreset.Cycle();

        Assert.Equal("deepseek", card.ServicePreset.Value);
        Assert.Equal(AiServicePresets.DeepSeek.BaseUrl, app.AiBaseUrl);
    }

    [Fact]
    public void ApprovalKey_CyclesAskAlwaysHighRiskAuto_AndPersists()
    {
        var (app, settingsPath) = NewApp();
        var card = app.SettingsPage.Ai;
        Assert.Equal("each", card.Approval.Value); // 缺省逐项询问

        card.Approval.Cycle();
        Assert.Equal("highrisk", card.Approval.Value);
        Assert.Equal("highrisk", new SettingsStore(settingsPath).Load().AiApprovalMode);

        card.Approval.Cycle();
        Assert.Equal("auto", card.Approval.Value);
        card.Approval.Cycle();
        Assert.Equal("each", card.Approval.Value);
    }

    [Fact]
    public void ToolsKey_CyclesStandardDeepLite_AndPersists()
    {
        var (app, settingsPath) = NewApp();
        var card = app.SettingsPage.Ai;
        Assert.Equal("standard", card.Tools.Value); // 原型缺省标准

        card.Tools.Cycle();
        Assert.Equal("deep", card.Tools.Value);
        Assert.Equal("deep", new SettingsStore(settingsPath).Load().AiToolMode);

        card.Tools.Cycle();
        Assert.Equal("fast", card.Tools.Value);
        card.Tools.Cycle();
        Assert.Equal("standard", card.Tools.Value);
    }

    [Fact]
    public void Labels_UseThePrototypeWording()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;

        Assert.Equal(Lang.Settings.AiApprovalAskAlways, card.Approval.Label);
        card.Approval.Cycle();
        Assert.Equal(Lang.Settings.AiApprovalAskHighRisk, card.Approval.Label);
        card.Approval.Cycle();
        Assert.Equal(Lang.Settings.AiApprovalAuto, card.Approval.Label);

        Assert.Equal(Lang.Settings.AiToolsStandard, card.Tools.Label);
        card.Tools.Cycle();
        Assert.Equal(Lang.Settings.AiToolsDeep, card.Tools.Label);
        card.Tools.Cycle();
        Assert.Equal(Lang.Settings.AiToolsLite, card.Tools.Label);

        Assert.Equal(Lang.Settings.AiPresetCustom, card.ServicePreset.Label);
        card.ServicePreset.Cycle();
        Assert.Equal("DeepSeek", card.ServicePreset.Label); // 品牌名不翻译
        Assert.Equal(Lang.Settings.AiApprovalHintFormat, card.ApprovalHint);
        Assert.Equal(Lang.Settings.AiToolsHintFormat, card.ToolsHint);
    }

    [Fact]
    public void EverySwitch_RaisesAToast()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;

        card.ServicePreset.Cycle();
        Assert.Equal(Lang.Settings.AiPresetNeedsKeyFormat, Assert.Single(_toasts)); // 这家要 Key 而还没填:顺带提醒

        card.Approval.Cycle();
        Assert.Equal(Lang.Settings.AiApprovalChosenFormat, _toasts[^1]);

        card.Tools.Cycle();
        Assert.Equal(Lang.Settings.AiToolsChosenFormat, _toasts[^1]);
        Assert.Equal(3, _toasts.Count);

        app.AiApiKey = "sk-test";
        card.ServicePreset.Cycle();
        Assert.Equal(Lang.Settings.AiPresetChosenFormat, _toasts[^1]); // Key 有了就只是报一下切到了哪家
    }

    [Fact]
    public void Keys_FollowChangesMadeElsewhere()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;
        var raised = new List<string?>();
        card.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        app.AiApprovalMode = "auto";
        app.AiToolMode = "deep";
        app.AiBaseUrl = AiServicePresets.Kimi.BaseUrl;

        Assert.Equal("auto", card.Approval.Value);
        Assert.Equal("deep", card.Tools.Value);
        Assert.Equal("kimi", card.ServicePreset.Value);
        Assert.Contains(nameof(card.ConfigSummary), raised); // Key 填没填变了,接口配置那行的小字要重取
    }

    [Fact]
    public void OpenAssistant_OpensTheDock()
    {
        var (app, _) = NewApp();
        Assert.False(app.IsAiDockOpen);

        app.SettingsPage.Ai.OpenAssistantCommand.Execute(null);

        Assert.True(app.IsAiDockOpen);
    }

    [Fact]
    public void Config_OpensWithADraftOfTheCurrentSettings()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;
        app.AiBaseUrl = "https://x.example/v1";
        app.AiApiKey = "sk-1";
        app.AiModel = "m1";
        app.AiRolePrompt = "先汇报再行动";

        card.ToggleConfigCommand.Execute(null);

        Assert.True(card.IsConfigOpen);
        Assert.Equal("https://x.example/v1", card.Config.BaseUrl);
        Assert.Equal("sk-1", card.Config.ApiKey);
        Assert.Equal("m1", card.Config.Model);
        Assert.Equal("先汇报再行动", card.Config.RolePrompt);
    }

    [Fact]
    public void Config_EditThenCancel_LeavesTheRealSettingsAlone_AndDropsTheDraft()
    {
        var (app, settingsPath) = NewApp();
        var card = app.SettingsPage.Ai;
        app.AiBaseUrl = "https://x.example/v1";
        card.ToggleConfigCommand.Execute(null);
        card.Config.BaseUrl = "https://changed.example/v1";
        card.Config.ApiKey = "sk-draft";

        card.CancelConfigCommand.Execute(null);

        Assert.False(card.IsConfigOpen);
        Assert.Equal("https://x.example/v1", app.AiBaseUrl);
        Assert.Equal(string.Empty, app.AiApiKey);
        Assert.Equal(string.Empty, card.Config.ApiKey); // 草稿不留在内存里
        Assert.Null(new SettingsStore(settingsPath).Load().AiBaseUrl); // 取消不落盘:文件里仍是空的
    }

    [Fact]
    public void Config_TogglingWhileOpen_Cancels()
    {
        var (app, _) = NewApp();
        var card = app.SettingsPage.Ai;

        card.ToggleConfigCommand.Execute(null);
        card.ToggleConfigCommand.Execute(null);

        Assert.False(card.IsConfigOpen);
    }

    [Fact]
    public void Config_Save_WritesBackTrimmed_Persists_AndFoldsTheFormAway()
    {
        var (app, settingsPath) = NewApp();
        var card = app.SettingsPage.Ai;
        card.ToggleConfigCommand.Execute(null);
        card.Config.BaseUrl = "  https://mine.example/v1 ";
        card.Config.ApiKey = " sk-mine ";
        card.Config.Model = " my-model ";
        card.Config.RolePrompt = " 你是细致的中文音乐管家 ";

        card.SaveConfigCommand.Execute(null);

        Assert.False(card.IsConfigOpen);
        Assert.Equal("https://mine.example/v1", app.AiBaseUrl);
        Assert.Equal("sk-mine", app.AiApiKey);
        Assert.Equal("my-model", app.AiModel);
        Assert.Equal(AiCard.CustomPresetKey, card.ServicePreset.Value); // 自家地址:预设键面变「自定义」
        var saved = new SettingsStore(settingsPath).Load();
        Assert.Equal("https://mine.example/v1", saved.AiBaseUrl);
        Assert.Equal("sk-mine", saved.AiApiKey);
        Assert.Equal("my-model", saved.AiModel);
        Assert.Equal("你是细致的中文音乐管家", saved.AiRolePrompt);
        Assert.Equal(string.Empty, card.Config.ApiKey);
        Assert.Equal(Lang.Settings.AiConfigSaved, Assert.Single(_toasts));
    }

    [Fact]
    public void ApprovalKey_StartsFromTheProductDefault_WhenTheManifestDeclaresOne()
    {
        var (app, _) = NewApp(MusicTestProducts.CMusic with { DefaultAiApproval = "highrisk" });
        var card = app.SettingsPage.Ai;

        Assert.Equal("highrisk", card.Approval.Value); // 卡带清单声明的默认档 = 原型默认「高危询问」

        card.Approval.Cycle();
        Assert.Equal("auto", card.Approval.Value); // 循环顺序照旧:下一档是「自动」
    }

    /// <param name="product">换一份产品身份(验产品默认档时声明 highrisk);缺省卡带。</param>
    private (MusicAppViewModel App, string SettingsPath) NewApp(CMusic.Shell.ViewModels.ShellProduct? product = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"cmusic-ai-card-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _owned.Add(new DirectoryCleanup(dir));
        var settingsPath = Path.Combine(dir, "settings.json");
        var app = new MusicAppViewModel(product ?? MusicTestProducts.CMusic, sessionFactory: null!, playerFactory: () => null!,
            new SettingsStore(settingsPath), _bus);
        _owned.Add(app);
        return (app, settingsPath);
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
