using System.Net.Http;
using Avalonia.Media.Imaging;
using CMusic.Infrastructure.Caching;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows;

/// <summary>
/// 统一搜歌结果行(原型搜索页 .track,与曲库行共用同一个行控件):本地曲库与各在线源的结果同列表呈现,
/// 来源列已移除(原型定稿:源在搜索前选定);本地行带时长,在线行起播时由播放中心解析直链。
/// </summary>
public sealed partial class SearchResultRowViewModel : ObservableObject, IMusicTrackRowModel
{
    private static readonly HttpClient CoverHttp = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly SemaphoreSlim CoverGate = new(4, 4); // 封面并发上限,防上游限流

    private readonly Action<SearchResultRowViewModel> _play;
    private readonly Action<SearchResultRowViewModel>? _queueNext;
    private readonly IMusicLibraryActions? _library;

    /// <param name="library">本地行的菜单动作口(看专辑 / 歌手、加歌单);在线行不传,菜单里只有「下一首播放」。</param>
    public SearchResultRowViewModel(NowPlayingItem item, int index,
        Action<SearchResultRowViewModel> play,
        (MusicSourceConfig Config, OnlineSong Song)? online = null, long durationMs = 0,
        Action<SearchResultRowViewModel>? queueNext = null, IMusicLibraryActions? library = null)
    {
        Item = item;
        _play = play;
        _queueNext = queueNext;
        _library = library;
        Online = online;
        IsLocal = item.Kind == NowPlayingKinds.Local;
        Number = (index + 1).ToString("00");
        Title = item.Title;
        Artist = item.Artist;
        AlbumText = item.Album == MusicTrackRowViewModel.UnknownAlbum ? string.Empty : item.Album;
        Duration = IsLocal ? MusicTrackRowViewModel.FormatDuration(durationMs) : string.Empty;
        if (online is not null)
        {
            _ = LoadCoverAsync();
        }
    }

    public NowPlayingItem Item { get; }

    /// <summary>本地曲目行(可看专辑/歌手、加歌单;在线行为 false)。</summary>
    public bool IsLocal { get; }

    /// <summary>在线条目的源配置与歌曲引用(封面解析用;本地行 null)。</summary>
    public (MusicSourceConfig Config, OnlineSong Song)? Online { get; }

    /// <summary>本地曲目(本地行非 null;专辑/歌手/歌单动作用)。</summary>
    public MusicTrack? Track { get; init; }

    public string Number { get; }

    public string Title { get; }

    public string Artist { get; }

    public string AlbumText { get; }

    /// <summary>副行「歌手 · 专辑」。</summary>
    public string Subline => AlbumText.Length > 0 ? $"{Artist} · {AlbumText}" : Artist;

    /// <summary>时长(本地有;在线未知留空)。</summary>
    public string Duration { get; }

    /// <summary>本地封面缓存路径(在线行 null,封面走懒加载位图)。</summary>
    public string? CoverPath => Item.CoverPath;

    /// <summary>封面位图(在线行懒加载;本地行视图直接读 CoverPath)。</summary>
    [ObservableProperty]
    public partial Bitmap? CoverImage { get; private set; }

    public bool HasCover => CoverPath is not null || CoverImage is not null;

    /// <summary>搜歌行都带「⋯」菜单(至少有「下一首播放」)。</summary>
    public bool HasActions => true;

    /// <summary>上次播放时间:搜歌行不显这一行副行。</summary>
    public string LastPlayedText => string.Empty;

    /// <summary>
    /// 「⋯」菜单(原型 .ctxmenu):下一首播放 · 查看专辑 · 查看歌手 ─ 添加到歌单(各歌单 · ＋ 新歌单);
    /// 在线行没有专辑页 / 歌手页可看、也进不了歌单,只有「下一首播放」。
    /// </summary>
    public IReadOnlyList<TrackMenuEntry> MenuItems
    {
        get
        {
            var menu = new TrackMenu().Action(Tr.R(Lang.View.PlayNext), QueueNextCommand);
            if (_library is not null)
            {
                menu.Action(Tr.R(Lang.View.ViewAlbum), ViewAlbumCommand)
                    .Action(Tr.R(Lang.View.ViewArtist), ViewArtistCommand)
                    .PlaylistSection(_library.Playlists, AddToPlaylistCommand, CreatePlaylistAndAddCommand);
            }

            return menu.Build();
        }
    }

    /// <summary>实时过滤后的可见性(原型「输入即过滤」)。</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; set; } = true;

    /// <summary>正在播放的行(与曲库行同一套高亮)。</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>实时过滤匹配(标题/歌手/专辑,大小写不敏感;空词恒真)。</summary>
    public bool Matches(string keyword) => keyword.Length == 0
        || Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || Artist.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || AlbumText.Contains(keyword, StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private void Play() => _play(this);

    System.Windows.Input.ICommand IMusicTrackRowModel.PlayCommand => PlayCommand;

    /// <summary>「下一首播放」:插到当前曲目之后,不打断播放。</summary>
    [RelayCommand]
    private void QueueNext() => _queueNext?.Invoke(this);

    // —— 本地行的菜单动作(经库动作口:换页类发总线事件,歌单类直接找歌单模块)——

    [RelayCommand]
    private void ViewAlbum()
    {
        if (Track is { } track)
        {
            _library?.OpenAlbumOf(track);
        }
    }

    [RelayCommand]
    private void ViewArtist()
    {
        if (Track is { } track)
        {
            _library?.OpenArtistOf(track.Artist);
        }
    }

    [RelayCommand]
    private Task AddToPlaylist(PlaylistCardViewModel? playlist) =>
        playlist is null || Track is not { } track
            ? Task.CompletedTask
            : _library?.AddTrackToPlaylistAsync(playlist.Id, track.FilePath) ?? Task.CompletedTask;

    /// <summary>菜单「＋ 新歌单」(参数是歌单名)。</summary>
    [RelayCommand]
    private Task CreatePlaylistAndAdd(string? name) =>
        string.IsNullOrWhiteSpace(name) || Track is not { } track
            ? Task.CompletedTask
            : _library?.CreatePlaylistAndAddAsync(name.Trim(), track.FilePath) ?? Task.CompletedTask;

    private async Task LoadCoverAsync()
    {
        if (Online is not { } online)
        {
            return;
        }

        var (config, song) = online;
        try
        {
            await CoverGate.WaitAsync();
            try
            {
                // 直链与字节都走进程内缓存:同一首歌不重复请求 pic 接口、不重复下载图片。
                var songKey = MusicCacheKeys.CoverUrl(song.SourceId, song.SongId, song.PicId);
                var url = MemoryStore.Shared.Get<string>(songKey);
                if (string.IsNullOrWhiteSpace(url))
                {
                    var provider = MusicSourceProviders.Resolve(config.Kind);
                    url = provider is null ? null : await provider.FetchCoverUrlAsync(config, song, CancellationToken.None);
                    if (string.IsNullOrWhiteSpace(url))
                    {
                        return;
                    }

                    MemoryStore.Shared.Set(songKey, url);
                }

                var bytesKey = MusicCacheKeys.CoverBytes(url);
                var bytes = MemoryStore.Shared.Get<byte[]>(bytesKey);
                if (bytes is null)
                {
                    bytes = await CoverHttp.GetByteArrayAsync(url, CancellationToken.None);
                    MemoryStore.Shared.Set(bytesKey, bytes);
                }

                var bitmap = new Bitmap(new MemoryStream(bytes));
                Avalonia.Threading.Dispatcher.UIThread.Post(() => CoverImage = bitmap);
            }
            finally
            {
                CoverGate.Release();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or TaskCanceledException or ArgumentException or MusicSourceException)
        {
            // 封面拉不到就走 ♪ 占位,不打扰。
        }
    }
}
