using System.ComponentModel;
using System.Windows.Input;
using CMusic.Infrastructure.Intelligence.Presets;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Shell.ViewModels;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Settings.Cards;

/// <summary>
/// 设置页「AI 助理」卡(原型 .settings-card「AI 助理」):服务预设 / 审批档 / 工具档三颗单键循环键,
/// 点一下即切换、即生效、即落盘(原型点一下就 toast),「打开助手」开 AI 浮窗;
/// 另带原型没有、但接自家模型必需的「接口配置」(点「配置…」才展开的表单)。
/// 状态都在外壳 VM 上(与 AI 浮窗、共享层设置页同一份),这里只做编排。
/// </summary>
public sealed class AiCard : ObservableObject, IDisposable
{
    /// <summary>当前接口地址哪家预设都不是(人手改过地址):键面显示「自定义」,点一下回到第一档。</summary>
    public const string CustomPresetKey = "custom";

    /// <summary>审批档三档(与 <c>AiPolicy</c> 的键一致)。</summary>
    public static readonly IReadOnlyList<string> ApprovalModes = ["each", "highrisk", "auto"];

    /// <summary>工具档三档。</summary>
    public static readonly IReadOnlyList<string> ToolModes = ["fast", "standard", "deep"];

    private readonly ShellViewModel _shell;
    private readonly IEventBus _eventBus;
    private bool _isConfigOpen;

    public AiCard(ShellViewModel shell, IEventBus eventBus)
    {
        _shell = shell;
        _eventBus = eventBus;
        ServicePreset = new CyclingOption<string>(
            [.. AiServicePresets.All.Select(preset => preset.Key)],
            key => key == CustomPresetKey ? Tr.R(Lang.Settings.AiPresetCustom) : AiServicePresets.Find(key)?.Name ?? key,
            () => AiServicePresets.Match(shell.AiBaseUrl)?.Key ?? CustomPresetKey,
            ApplyPreset);
        Approval = new CyclingOption<string>(ApprovalModes, ApprovalLabel, () => shell.AiApprovalMode, ApplyApproval);
        Tools = new CyclingOption<string>(ToolModes, ToolLabel, () => shell.AiToolMode, ApplyTools);
        OpenAssistantCommand = new RelayCommand(() => shell.OpenAiDockCommand.Execute(null));
        ToggleConfigCommand = new RelayCommand(ToggleConfig);
        CancelConfigCommand = new RelayCommand(CancelConfig);
        SaveConfigCommand = new RelayCommand(SaveConfig);
        TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync);
        shell.PropertyChanged += OnShellChanged;
    }

    /// <summary>「服务预设」键(DeepSeek → Kimi → GLM → Ollama;地址被手改过时显示「自定义」)。</summary>
    public CyclingOption<string> ServicePreset { get; }

    /// <summary>「审批档」键(每次询问 → 高危询问 → 自动)。</summary>
    public CyclingOption<string> Approval { get; }

    /// <summary>「工具档」键(精简 → 标准 → 深全)。</summary>
    public CyclingOption<string> Tools { get; }

    /// <summary>审批档那一行的小字:三档并列 + 一句影响范围。</summary>
    public string ApprovalHint => Tr.F(Lang.Settings.AiApprovalHintFormat,
        ApprovalLabel("each"), ApprovalLabel("highrisk"), ApprovalLabel("auto"));

    /// <summary>工具档那一行的小字:三档并列。</summary>
    public string ToolsHint => Tr.F(Lang.Settings.AiToolsHintFormat,
        ToolLabel("fast"), ToolLabel("standard"), ToolLabel("deep"));

    /// <summary>「打开助手」:开 AI 浮窗(停在设置页)。</summary>
    public ICommand OpenAssistantCommand { get; }

    /// <summary>「接口配置」表单。</summary>
    public AiConfigForm Config { get; } = new();

    /// <summary>接口配置展开着。</summary>
    public bool IsConfigOpen
    {
        get => _isConfigOpen;
        private set => SetProperty(ref _isConfigOpen, value);
    }

    /// <summary>接口配置那一行的小字:当前是哪家预设、模型名、API Key 填没填。</summary>
    public string ConfigSummary
    {
        get
        {
            var model = _shell.AiModel.Trim();
            var keyState = AiServicePresets.Match(_shell.AiBaseUrl) is { NeedsKey: false }
                ? Tr.R(Lang.Settings.AiKeyNotNeeded)
                : string.IsNullOrWhiteSpace(_shell.AiApiKey)
                    ? Tr.R(Lang.Settings.AiKeyMissing)
                    : Tr.R(Lang.Settings.AiKeySet);
            return Tr.F(Lang.Settings.AiConfigSummaryFormat,
                ServicePreset.Label, model.Length == 0 ? Tr.R(Lang.Settings.AiNoModel) : model, keyState);
        }
    }

    /// <summary>「配置…」:没展开就展开(从现行设置抄草稿);已展开再点 = 收起(等同取消)。</summary>
    public ICommand ToggleConfigCommand { get; }

    /// <summary>收起表单并丢掉草稿。</summary>
    public ICommand CancelConfigCommand { get; }

    /// <summary>保存:草稿写回外壳并落盘,收起表单。</summary>
    public ICommand SaveConfigCommand { get; }

    /// <summary>检测连接(原型本机模型配置的那颗键):按表单草稿的地址真发探测,结果进 toast。</summary>
    public ICommand TestConnectionCommand { get; }

    /// <summary>进设置页(或设置页开着时界面语言切了):重读键面与小字。</summary>
    public void Refresh()
    {
        ServicePreset.Refresh();
        Approval.Refresh();
        Tools.Refresh();
        OnPropertyChanged(nameof(ApprovalHint));
        OnPropertyChanged(nameof(ToolsHint));
        OnPropertyChanged(nameof(ConfigSummary));
    }

    private void ApplyPreset(string key)
    {
        if (AiServicePresets.Find(key) is not { } preset)
        {
            return;
        }

        _shell.AiBaseUrl = preset.BaseUrl;
        _shell.AiModel = preset.Model;
        _shell.SaveAppSettings();
        Toast(preset.NeedsKey && string.IsNullOrWhiteSpace(_shell.AiApiKey)
            ? Tr.F(Lang.Settings.AiPresetNeedsKeyFormat, preset.Name)
            : Tr.F(Lang.Settings.AiPresetChosenFormat, preset.Name));
    }

    private void ApplyApproval(string mode)
    {
        _shell.AiApprovalMode = mode;
        _shell.SaveAppSettings();
        Toast(Tr.F(Lang.Settings.AiApprovalChosenFormat, ApprovalLabel(mode)));
    }

    private void ApplyTools(string mode)
    {
        _shell.AiToolMode = mode;
        _shell.SaveAppSettings();
        Toast(Tr.F(Lang.Settings.AiToolsChosenFormat, ToolLabel(mode)));
    }

    private void ToggleConfig()
    {
        if (IsConfigOpen)
        {
            CancelConfig();
        }
        else
        {
            Config.Load(_shell);
            IsConfigOpen = true;
        }
    }

    private void CancelConfig()
    {
        Config.Clear();
        IsConfigOpen = false;
    }

        /// <summary>「检测连接」:探测表单草稿的地址(真发 /models),成败都进 toast。</summary>
    private async Task TestConnectionAsync()
    {
        var (_, detail) = await Config.TestConnectionAsync();
        Toast(detail);
    }

private void SaveConfig()
    {
        Config.Save(_shell);
        Config.Clear();
        IsConfigOpen = false;
        Toast(Tr.R(Lang.Settings.AiConfigSaved));
    }

    private static string ApprovalLabel(string mode) => mode switch
    {
        "highrisk" => Tr.R(Lang.Settings.AiApprovalAskHighRisk),
        "auto" => Tr.R(Lang.Settings.AiApprovalAuto),
        _ => Tr.R(Lang.Settings.AiApprovalAskAlways),
    };

    private static string ToolLabel(string mode) => mode switch
    {
        "fast" => Tr.R(Lang.Settings.AiToolsLite),
        "deep" => Tr.R(Lang.Settings.AiToolsDeep),
        _ => Tr.R(Lang.Settings.AiToolsStandard),
    };

    private void Toast(string text) => _eventBus.Publish(new MusicToastEvent(text));

    // 设置在别处被改过(AI 浮窗 / 共享层设置页 / 刚才自己那一下):哪一项变了就刷哪一项的键面。
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ShellViewModel.AiBaseUrl):
            case nameof(ShellViewModel.AiModel):
            case nameof(ShellViewModel.AiApiKey):
                ServicePreset.Refresh();
                OnPropertyChanged(nameof(ConfigSummary));
                break;
            case nameof(ShellViewModel.AiApprovalMode):
                Approval.Refresh();
                break;
            case nameof(ShellViewModel.AiToolMode):
                Tools.Refresh();
                break;
        }
    }

    public void Dispose() => _shell.PropertyChanged -= OnShellChanged;
}
