using Avalonia.Controls;
using Avalonia.Interactivity;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Shell.Views;

namespace CMusic.Modules.Music.Views.Shell;

/// <summary>卡带侧栏(原型 .sidebar):分区导航 + 底部 AI 助理入口与状态行;行结构见 <see cref="MusicSidebarItems" />。</summary>
public partial class MusicSidebarView : UserControl
{
    public MusicSidebarView()
    {
        InitializeComponent();
    }

    /// <summary>侧边导航:行上只带键,路由规则与通用侧栏同一套。</summary>
    private async void OnNavClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string key } && DataContext is MusicAppViewModel vm)
        {
            await ShellNavigation.ActivateAsync(vm, this, key);
        }
    }
}
