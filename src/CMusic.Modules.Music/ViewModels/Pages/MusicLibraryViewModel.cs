using System.Collections.ObjectModel;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Library;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 本地曲库页:统计卡 + 歌曲/专辑/歌手/最常听四个 Tab。歌曲行是本页自己的曲目行列表,
/// 这里只管装哪一批、专辑墙/歌手墙、卡片悬停播放,以及整库重扫。
/// </summary>
public sealed partial class MusicLibraryViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly MusicLibraryRoot _root;
    private readonly IMusicLibraryRescanner _rescanner;
    private readonly IEventBus _eventBus;

    public MusicLibraryViewModel(ITrackLibrary library, MusicLibraryRoot root, MusicLibraryStats stats,
        MusicPageState page, Func<MusicTrackListViewModel> trackLists, IMusicLibraryRescanner rescanner,
        IMusicCardActions cards, IEventBus eventBus)
    {
        _library = library;
        _root = root;
        Page = page;
        Stats = stats;
        Tracks = trackLists();
        Cards = cards;
        _rescanner = rescanner;
        _eventBus = eventBus;
    }

    public bool Matches(string category) => MusicPageState.IsLibraryTab(category);

    /// <summary>页面分类状态(视图按它切 Tab 可见性;专辑墙/歌手墙容器以本 VM 为 DataContext)。</summary>
    public MusicPageState Page { get; }

    /// <summary>解除曲目行列表的总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose() => Tracks.Dispose();

    public MusicLibraryStats Stats { get; }

    /// <summary>专辑墙 / 歌手墙的卡片点击进详情。</summary>
    public IMusicCardActions Cards { get; }

    /// <summary>歌曲 / 最常听两个 Tab 共用的曲目行。</summary>
    public MusicTrackListViewModel Tracks { get; }

    /// <summary>专辑墙。</summary>
    public ObservableCollection<AlbumCardViewModel> Albums { get; } = [];

    /// <summary>歌手墙。</summary>
    public ObservableCollection<ArtistCardViewModel> Artists { get; } = [];

    /// <summary>整库空态(没有曲目;歌曲/专辑/歌手都没有可浏览的内容)。</summary>
    public bool IsEmpty => Stats.Tracks == 0;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>按 Tab 装数据:歌曲 = 全部曲目;最常听 = 播放次数榜;专辑/歌手 = 两面墙。</summary>
    public void Load(string category)
    {
        Stats.Refresh();
        switch (category)
        {
            case MusicPageState.Albums:
                FillAlbums();
                Post(Tr.F(Lang.Status.AlbumsFormat, Albums.Count), notify: false);
                break;

            case MusicPageState.Artists:
                FillArtists();
                Post(Tr.F(Lang.Status.ArtistsFormat, Artists.Count), notify: false);
                break;

            case MusicPageState.MostPlayed:
                Tracks.Fill(_library.MostPlayed());
                Post(Tr.F(Lang.Status.ListFormat, Tr.R(Lang.Category.MostPlayed), Tracks.Rows.Count), notify: false);
                break;

            default:
                Tracks.Fill(_library.All());
                Post(Tr.F(Lang.Status.ListFormat, Tr.R(Lang.Category.LocalLibrary), Tracks.Rows.Count), notify: false);
                break;
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void FillAlbums()
    {
        Albums.Clear();
        foreach (var album in _library.Albums())
        {
            Albums.Add(AlbumCardViewModel.From(album));
        }
    }

    private void FillArtists()
    {
        Artists.Clear();
        foreach (var artist in _library.Artists())
        {
            Artists.Add(ArtistCardViewModel.From(artist));
        }
    }

    // —— 播放 ——

    [RelayCommand]
    private void PlayAlbum(AlbumCardViewModel? album)
    {
        if (album is not null)
        {
            PlayTracks(_library.InAlbum(album.Key),
                Tr.F(Lang.Status.PlayingFormat, album.Album, album.Artist));
        }
    }

    [RelayCommand]
    private void PlayArtist(ArtistCardViewModel? artist)
    {
        if (artist is not null)
        {
            PlayTracks(_library.ByArtist(artist.Name),
                Tr.F(Lang.Status.PlayingFormat, artist.Name, Tr.R(Lang.Category.Artists)));
        }
    }

    /// <summary>一批库曲目从头整列入队,首曲计一次播放(专辑/歌手卡悬停播放键)。</summary>
    public void PlayTracks(IReadOnlyList<MusicTrack> tracks, string statusText)
    {
        if (tracks.Count > 0)
        {
            _eventBus.Publish(new MusicPlayRequestedEvent(MusicQueueItems.FromTracks(_root, tracks), 0, statusText, tracks[0].FilePath));
        }
    }

    // —— 重扫 ——

    /// <summary>重扫本地曲库(TagLib 读标签;批量入库),完成后请门面重载当前页。</summary>
    [RelayCommand]
    public async Task RescanAsync()
    {
        if (!Directory.Exists(_root.Folder))
        {
            Post(Tr.R(Lang.Status.RootMissing));
            return;
        }

        IsBusy = true;
        try
        {
            Post(Tr.R(Lang.Status.Scanning));
            var report = await _rescanner.ScanAsync(_root.Folder);
            _eventBus.Publish(new MusicReloadRequestedEvent());
            Post(Tr.F(Lang.Status.ScanDoneFormat, report.Upserted, report.Pruned, report.Skipped, _library.Count()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or TagLib.UnsupportedFormatException or TagLib.CorruptFileException)
        {
            Post(Tr.F(Lang.Status.ScanFailedFormat, ex.Message));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
