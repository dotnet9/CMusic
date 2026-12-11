using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Shell.TabBar;

/// <summary>
/// 底部 Tab 条(窄屏替代侧栏):有哪些、当前哪一枚亮着在这里;点了去哪由外壳给的路由决定。
/// 外壳在页面 / 模块变化时调 <see cref="Sync" />,这里自己不订阅任何东西。
/// </summary>
public sealed partial class MusicTabBarViewModel : ObservableObject
{
    private readonly Func<string, Task> _open;

    /// <param name="open">点了某枚之后外壳要做的事(参数是 Tab 键)。</param>
    public MusicTabBarViewModel(Func<string, Task> open)
    {
        _open = open;
        Tabs = [.. MusicMobileTabs.Build().Select(item => new MusicTabViewModel(item))];
    }

    public ObservableCollection<MusicTabViewModel> Tabs { get; }

    /// <summary>当前亮着的键;没有一枚对应当前页时为 null。</summary>
    public string? CurrentKey => Tabs.FirstOrDefault(t => t.IsCurrent)?.Key;

    /// <summary>按外壳此刻的页面状态落高亮:至多一枚亮着。</summary>
    public void Sync(string? category, bool musicPageShown, bool settingsShown)
    {
        var current = MusicMobileTabs.CurrentKey(category, musicPageShown, settingsShown);
        foreach (var tab in Tabs)
        {
            tab.SetCurrent(tab.Key == current);
        }
    }

    /// <summary>语言切换:五枚重取名。</summary>
    public void RefreshNames()
    {
        foreach (var tab in Tabs)
        {
            tab.RefreshName();
        }
    }

    [RelayCommand]
    private Task SelectAsync(string? key) => key is null ? Task.CompletedTask : _open(key);
}
