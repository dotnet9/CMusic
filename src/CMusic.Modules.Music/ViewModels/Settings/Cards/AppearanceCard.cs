using System.ComponentModel;
using CMusic.Shell.Theming;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Settings.Cards;

/// <summary>
/// 设置页「外观」卡(原型定稿):主题与语言两行单选(深色/浅色、中文/English),即点即效。
/// 主题状态由 <see cref="AppearancePreference" /> 统一持有;语言切换交给外壳(即时生效并落盘)。
/// </summary>
public sealed partial class AppearanceCard : INotifyPropertyChanged, IDisposable
{
    /// <summary>界面语言的两个取值(与外壳设置文件里的取值一致)。</summary>
    public const string Chinese = "zh-CN";

    public const string English = "en-US";

    private readonly AppearancePreference _appearance;
    private readonly Func<string> _currentLanguage;
    private readonly Action<string> _applyLanguage;

    public AppearanceCard(AppearancePreference appearance, Func<string> currentLanguage, Action<string> applyLanguage)
    {
        _appearance = appearance;
        _currentLanguage = currentLanguage;
        _applyLanguage = applyLanguage;
        _appearance.Changed += OnAppearanceChanged;
    }

    /// <summary>当前是否深色主题(浅色 = 非;单选键面 OneWay 绑定)。</summary>
    public bool IsDarkTheme => _appearance.IsDark;

    /// <summary>当前是否浅色主题。</summary>
    public bool IsLightTheme => !_appearance.IsDark;

    /// <summary>当前是否中文界面(English = 非;单选键面 OneWay 绑定)。</summary>
    public bool IsChinese => _currentLanguage() == Chinese;

    /// <summary>当前是否英文界面。</summary>
    public bool IsEnglish => !IsChinese;

    /// <summary>选主题(深色 / 浅色;即点即效)。</summary>
    [RelayCommand]
    private void SetTheme(string? theme)
    {
        if (theme != ShellAppearance.Dark && theme != ShellAppearance.Light)
        {
            return;
        }

        if ((_appearance.IsDark ? ShellAppearance.Dark : ShellAppearance.Light) != theme)
        {
            _appearance.Set(theme);
        }

        Refresh();
    }

    /// <summary>选界面语言(中文 / English;即点即效)。</summary>
    [RelayCommand]
    private void SetLanguage(string? culture)
    {
        if (culture != Chinese && culture != English)
        {
            return;
        }

        if (_currentLanguage() != culture)
        {
            _applyLanguage(culture);
        }

        Refresh();
    }

    /// <summary>进设置页时(或语言 / 主题在别处切了)重读键面。</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(IsChinese));
        OnPropertyChanged(nameof(IsEnglish));
    }

    private void OnAppearanceChanged(object? sender, EventArgs e) => Refresh();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() => _appearance.Changed -= OnAppearanceChanged;
}
