using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Views.Pages;

/// <summary>详情页:视图只管对话框与文件选择,删除/重命名/收藏都在 <see cref="MusicDetailViewModel" />。</summary>
public partial class MusicDetailPage : UserControl
{
    public MusicDetailPage()
    {
        InitializeComponent();
        // 窄档(原型 ≤700):详情封面 62、重命名表单堆叠
        MusicTiers.IsNarrowProperty.Changed.AddClassHandler<MusicDetailPage>((page, _) => page.ApplyTier());
        AttachedToVisualTree += (_, _) => ApplyTier();
    }

    /// <summary>窄档喂给封面与重命名表单。</summary>
    private void ApplyTier()
    {
        if (DetailCover is null || RenameForm is null)
        {
            return;
        }

        var narrow = GetValue(MusicTiers.IsNarrowProperty);
        DetailCover.Width = DetailCover.Height = narrow ? 62 : 88;
        RenameForm.Narrow = narrow;
    }

    /// <summary>「🗑 删除歌单」:二次确认后删(收录关系清理,音频文件不动)。</summary>
    private async void OnDeletePlaylist(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MusicDetailViewModel detail)
        {
            return;
        }

        var message = Tr.F(Lang.View.PlaylistDeleteConfirmFormat, detail.PlaylistName);
        if (await CMusic.Shell.Views.ConfirmWindow.ShowAsync(Tr.R(Lang.View.PlaylistDeleteTitle), message, this))
        {
            await detail.DeletePlaylistAsync();
        }
    }

    /// <summary>「✎ 重命名歌单」:展开页内重命名表单(原型 .playlist-editor rename 模式;M164-4 起不再弹原生 prompt)。</summary>
    private void OnRenamePlaylist(object? sender, RoutedEventArgs e)
    {
        (DataContext as MusicDetailViewModel)?.OpenRenameEditorCommand.Execute(null);
    }

    /// <summary>「⬇ 导出 M3U」:当前歌单的曲目写成 M3U(M47;SaveFilePicker 先例对齐 TVView)。</summary>
    private async void OnExportPlaylist(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MusicDetailViewModel { Tracks.IsEmpty: false } detail
            || TopLevel.GetTopLevel(this) is not { } window)
        {
            return;
        }

        var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = detail.PlaylistName + ".m3u",
            DefaultExtension = "m3u",
        });
        if (file is null)
        {
            return;
        }

        var content = CMusic.Infrastructure.Music.M3UWriter.Write(
            detail.Tracks.Rows.Select(row => (row.Track.Title, row.Track.Artist, row.Track.DurationMs, row.Track.FilePath)).ToList());
        await using var stream = await file.OpenWriteAsync();
        using var writer = new System.IO.StreamWriter(stream);
        await writer.WriteAsync(content);
    }
}
