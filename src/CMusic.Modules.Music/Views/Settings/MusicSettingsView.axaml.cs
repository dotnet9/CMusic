using Avalonia.Controls;
using Avalonia.Interactivity;
using CMusic.Modules.Music.ViewModels.Settings;

namespace CMusic.Modules.Music.Views.Settings;

/// <summary>
/// 设置页:页头 / 网格 / 各卡的数据都在 <see cref="MusicSettingsViewModel" /> 与各卡 VM 上,
/// 这里只剩「保存设置」键:给原型之外的两张附加卡(本地语言模型 / MCP,嵌的共享层分区)落盘用。
/// </summary>
public partial class MusicSettingsView : UserControl
{
    public MusicSettingsView()
    {
        InitializeComponent();
    }

    /// <summary>保存本地语言模型 / MCP 的设置(共享层那条保存)。</summary>
    private void OnSaveClicked(object? sender, RoutedEventArgs e) =>
        (DataContext as MusicSettingsViewModel)?.Shell.SaveAppSettings();
}
