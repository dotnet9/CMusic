using System.ComponentModel;
using System.Reflection;
using System.Windows.Input;
using CodeWF.Toolkit.EventBus;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Settings.Cards;
using CMusic.Modules.Music.ViewModels.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Settings;

/// <summary>
/// 设置页(原型 #settingsView):只做编排——页面由一张张设置卡组成,各卡自己管一摊;
/// 这里决定有哪些卡、「← 返回」回哪、进页时让各卡重读状态。
/// 外壳级的卡(外观 / AI 助理 / 关于)随外壳建一次;随库的卡(音乐库 / 在线音源 / 播放)开库时挂上,换库整批换新。
/// </summary>
public sealed class MusicSettingsViewModel : ObservableObject, IDisposable
{
    private readonly MusicAppViewModel _shell;
    private readonly SettingsReturn _return = new();

    /// <param name="shell">产品外壳。</param>
    /// <param name="eventBus">进程内事件总线(各卡的动作反馈走 toast)。</param>
    public MusicSettingsViewModel(MusicAppViewModel shell, IEventBus eventBus)
    {
        _shell = shell;
        Appearance = new AppearanceCard(shell.Appearance, () => shell.LanguagePreference, ApplyLanguage);
        Ai = new AiCard(shell, eventBus);
        // 「在线音源」卡(M171,恢复随卡删除的入口):清单现取自当前模块(换库随新清单),不缓存实例。
        Sources = new SourcesCard(() => shell.MusicModule?.SourceList);
        About = new AboutCard(shell.Product, AppVersion.Of(Assembly.GetEntryAssembly() ?? typeof(MusicSettingsViewModel).Assembly));
        BackCommand = new RelayCommand(() => _ = BackAsync());
        shell.PropertyChanged += OnShellChanged;
        shell.LanguageChanged += OnLanguageChanged;
    }

    /// <summary>产品外壳(换音乐文件夹这类要开库的动作从视图经它走)。</summary>
    public MusicAppViewModel Shell => _shell;

    /// <summary>「外观」卡。</summary>
    public AppearanceCard Appearance { get; }

    /// <summary>「AI 助理」卡。</summary>
    public AiCard Ai { get; }

    /// <summary>「在线音源」卡(M171):自建 Music-Api / GD 兼容 / M3U 源在这里接入。</summary>
    public SourcesCard Sources { get; }

    /// <summary>「关于」卡。</summary>
    public AboutCard About { get; }

    /// <summary>「← 返回」:回进设置前所在的模块。</summary>
    public ICommand BackCommand { get; }

    /// <summary>进设置页(或设置页开着时界面语言切了):各卡重读状态。</summary>
    public void Refresh()
    {
        Appearance.Refresh();
        Ai.Refresh();
        Sources.Refresh(); // 源清单现取现刷(M171):行增删/换库后卡面跟上
    }

    /// <summary>「← 返回」:回进设置前所在的模块。</summary>
    public Task BackAsync() => _shell.NavigateToAsync(_return.Target);

    /// <summary>返回键会去哪:进设置前最后待过的模块(没待过别处 = 音乐)。</summary>
    public string ReturnTarget => _return.Target;

    // 语言切换交给外壳那条既有通路:即时刷新界面并落盘。
    private void ApplyLanguage(string culture) => _ = _shell.ApplyLanguageCommand.ExecuteAsync(culture);

    // 进设置就刷新键面;离开设置则记下去了哪(返回键的目标)。
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MusicAppViewModel.CurrentModule))
        {
            return;
        }

        if (_shell.CurrentModule == SettingsReturn.SettingsModule)
        {
            Refresh();
        }
        else
        {
            _return.Track(_shell.CurrentModule);
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    public void Dispose()
    {
        _shell.PropertyChanged -= OnShellChanged;
        _shell.LanguageChanged -= OnLanguageChanged;
        Appearance.Dispose();
        Ai.Dispose();
        Sources.Dispose(); // 掐断对旧行集合的订阅(M171)
    }
}
