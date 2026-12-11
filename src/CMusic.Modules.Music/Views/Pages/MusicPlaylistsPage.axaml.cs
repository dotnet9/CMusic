using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Views.Pages;

/// <summary>我的歌单页:视图只管文件选择与对话框,建单/收歌都在 <see cref="MusicPlaylistViewModel" />。</summary>
public partial class MusicPlaylistsPage : UserControl
{
    public MusicPlaylistsPage()
    {
        InitializeComponent();
        // 窄档:编辑表单堆叠(原型 ≤700 .playlist-editor 单列)
        MusicTiers.IsNarrowProperty.Changed.AddClassHandler<MusicPlaylistsPage>((page, _) => page.ApplyTier());
        AttachedToVisualTree += (_, _) => ApplyTier();
    }

    /// <summary>窄档喂给编辑表单(XAML 填充中途具名字段未就绪时跳过,构造尾会再调)。</summary>
    private void ApplyTier()
    {
        if (EditorForm is null)
        {
            return;
        }

        EditorForm.Narrow = GetValue(MusicTiers.IsNarrowProperty);
    }


    /// <summary>「⬆ 导入 M3U」(M108):选文件 → 解析 → 只收库内文件入新歌单。</summary>
    private async void OnImportM3U(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MusicPlaylistViewModel playlists || TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Tr.R(Lang.View.ImportM3U),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("M3U") { Patterns = ["*.m3u", "*.m3u8"] }],
        });
        if (files.Count == 0)
        {
            return;
        }

        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        var text = await reader.ReadToEndAsync();
        var entries = CMusic.Content.Iptv.M3UPlaylist.Parse(text);
        var defaultName = System.IO.Path.GetFileNameWithoutExtension(files[0].Name);
        var name = await CMusic.Shell.Views.PromptWindow.ShowAsync(
            Tr.R(Lang.View.ImportM3U), defaultName, this,
            okText: Tr.R(Lang.View.CreatePlaylist), cancelText: Tr.R(Lang.View.Cancel));
        if (name is null)
        {
            return;
        }

        await playlists.ImportFromM3UAsync(name, entries.Select(entry => entry.Url));
    }
}
