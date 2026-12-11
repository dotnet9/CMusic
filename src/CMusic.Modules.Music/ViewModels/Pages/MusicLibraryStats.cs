using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 曲库统计(曲数/专辑/歌手/占用)与展示文本:曲库页统计卡、首页空态、设置页库摘要共用同一份数。
/// </summary>
public sealed partial class MusicLibraryStats : ObservableObject
{
    private readonly ITrackLibrary _library;

    public MusicLibraryStats(ITrackLibrary library)
    {
        _library = library;
    }

    public long Tracks { get; private set; }

    public int Albums { get; private set; }

    public int Artists { get; private set; }

    public long TotalBytes { get; private set; }

    public string TracksText => Tracks.ToString("N0");

    public string AlbumsText => Albums.ToString("N0");

    public string ArtistsText => Artists.ToString("N0");

    /// <summary>占用空间(GB 一位小数「12.8 GB」;不足 1GB 显示 MB;数字先定格式再入资源,避免 double 长尾)。</summary>
    public string SizeText
    {
        get
        {
            var bytes = TotalBytes;
            return bytes >= 1L * 1024 * 1024 * 1024
                ? Tr.F(Lang.Home.SizeGb, (bytes / 1024.0 / 1024 / 1024).ToString("F1"))
                : Tr.F(Lang.Home.SizeMb, (bytes / 1024.0 / 1024).ToString("F1"));
        }
    }

    /// <summary>设置页「本地音乐扫描」副行:「路径 · N 首 · 占用」(原型设置页音乐库卡)。</summary>
    public string Summary(string musicRoot) =>
        string.IsNullOrWhiteSpace(musicRoot)
            ? TracksText
            : $"{musicRoot} · {TracksText} · {SizeText}";

    /// <summary>从库重取统计并广播(重扫/切页后调用)。</summary>
    public void Refresh()
    {
        var stats = _library.Statistics();
        Tracks = stats.Tracks;
        Albums = stats.Albums;
        Artists = stats.Artists;
        TotalBytes = stats.TotalBytes;
        OnPropertyChanged(nameof(Tracks));
        OnPropertyChanged(nameof(Albums));
        OnPropertyChanged(nameof(Artists));
        OnPropertyChanged(nameof(TotalBytes));
        OnPropertyChanged(nameof(TracksText));
        OnPropertyChanged(nameof(AlbumsText));
        OnPropertyChanged(nameof(ArtistsText));
        OnPropertyChanged(nameof(SizeText));
    }
}
