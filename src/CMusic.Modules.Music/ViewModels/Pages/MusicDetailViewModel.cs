using CMusic.Infrastructure.Messaging;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 专辑 / 歌手 / 歌单详情(原型 detailView 共用一个页面):头图卡信息、进入与返回、整张收藏。
/// 曲目行是本页自己的列表;歌单数据向 <see cref="MusicPlaylistViewModel" /> 要。
/// 进入请求一律从总线来(各处卡片的点击、曲目行「查看专辑/歌手」),本页订阅后按归并键从曲库端口反查目标。
/// </summary>
public sealed partial class MusicDetailViewModel : ObservableObject, IMusicPage, IDisposable
{
    private readonly ITrackLibrary _library;
    private readonly MusicPageState _page;
    private readonly MusicTrackListViewModel _tracks;
    private readonly MusicPlaylistViewModel _playlists;
    private readonly IMusicFavorites _favorites;
    private readonly IEventBus _eventBus;
    private readonly EventBusSubscriptions _subscriptions;

    public MusicDetailViewModel(ITrackLibrary library, MusicPageState page,
        Func<MusicTrackListViewModel> trackLists, MusicPlaylistViewModel playlists, IMusicFavorites favorites,
        IEventBus eventBus)
    {
        _library = library;
        _page = page;
        _tracks = trackLists();
        _playlists = playlists;
        _favorites = favorites;
        _eventBus = eventBus;
        _subscriptions = new EventBusSubscriptions(eventBus);
        _subscriptions.Add<MusicOpenAlbumRequestedEvent>(e =>
        {
            if (_library.FindAlbum(e.AlbumKey) is { } album)
            {
                OpenAlbum(AlbumCardViewModel.From(album));
            }
        });
        _subscriptions.Add<MusicOpenArtistRequestedEvent>(e =>
        {
            if (_library.FindArtist(e.Artist) is { } artist)
            {
                OpenArtist(ArtistCardViewModel.From(artist));
            }
        });
        _subscriptions.Add<MusicOpenPlaylistRequestedEvent>(e => OpenPlaylist(e.PlaylistId));
    }

    public bool Matches(string category) => MusicPageState.IsDetailCategory(category);

    /// <summary>本页的曲目行(本页自己的列表)。</summary>
    public MusicTrackListViewModel Tracks => _tracks;

    /// <summary>当前是歌单详情(动作行多出「导出 M3U」「删除歌单」)。</summary>
    public bool IsPlaylist => _page.ShowPlaylistDetail;

    /// <summary>动作行是否显示「收藏」(原型:专辑与歌单显示,歌手不显示)。</summary>
    public bool ShowFavorite => _page.ShowDetailFavorite;

    /// <summary>当前歌单名(歌单详情态;重命名/删除确认用)。</summary>
    public string PlaylistName => ContextTitle;

    /// <summary>解除总线订阅(容器销毁这棵对象图时调用)。</summary>
    public void Dispose()
    {
        _tracks.Dispose();
        _subscriptions.Dispose();
    }

    /// <summary>专辑详情目标(专辑详情态非 null)。</summary>
    public AlbumCardViewModel? Album { get; private set; }

    /// <summary>歌手详情目标(歌手详情态非 null)。</summary>
    public ArtistCardViewModel? Artist { get; private set; }

    [ObservableProperty]
    public partial string ContextTitle { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ContextSubtitle { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string? ContextCoverPath { get; private set; }

    [ObservableProperty]
    public partial string ContextIcon { get; private set; } = "Disc3";

    /// <summary>头图 eyebrow(专辑 / 歌手 / 歌单;非详情态空)。</summary>
    public string ContextKind
        => _page.ShowAlbumDetail ? Tr.R(Lang.Category.Album)
        : _page.ShowArtistDetail ? Tr.R(Lang.Category.Artist)
        : _page.ShowPlaylistDetail ? Tr.R(Lang.Category.Playlist)
        : string.Empty;

    // —— 进入(先记来路给「←」)——

    /// <summary>进专辑详情:目标卡落在页状态上,装载时按归并键取曲目。</summary>
    private void OpenAlbum(AlbumCardViewModel album)
    {
        _page.RememberReturn();
        Album = album;
        Artist = null;
        _page.Category = MusicPageState.AlbumDetail;
    }

    /// <summary>进歌手详情。</summary>
    private void OpenArtist(ArtistCardViewModel artist)
    {
        _page.RememberReturn();
        Artist = artist;
        Album = null;
        _page.Category = MusicPageState.ArtistDetail;
    }

    /// <summary>进歌单详情。</summary>
    private void OpenPlaylist(long playlistId)
    {
        _page.RememberReturn();
        _page.Category = $"{MusicPageState.PlaylistDetailPrefix}{playlistId}";
    }

    /// <summary>删除当前歌单(视图层先确认):先回落歌单墙再删,删除后重载事件带动刷新。</summary>
    public Task DeletePlaylistAsync() => _page.PlaylistId is { } id
        ? DeleteAsync(id)
        : Task.CompletedTask;

    private async Task DeleteAsync(long id)
    {
        _page.Category = MusicPageState.Playlists;
        await _playlists.DeleteAsync(id);
    }

    /// <summary>重命名当前歌单(头图卡随重载跟随)。</summary>
    public Task RenamePlaylistAsync(string name) => _playlists.RenameAsync(_page.PlaylistId ?? -1, name);

    // —— 页内重命名表单(原型 .playlist-editor 的 rename 模式:在详情页里改名,不再弹原生 prompt) ——

    /// <summary>重命名表单是否展开。</summary>
    [ObservableProperty]
    public partial bool ShowRenameEditor { get; set; }

    /// <summary>重命名表单的名称输入(展开时预填当前名)。</summary>
    [ObservableProperty]
    public partial string RenameEditorName { get; set; } = string.Empty;

    /// <summary>重命名校验错误行。</summary>
    [ObservableProperty]
    public partial string RenameEditorError { get; set; } = string.Empty;

    /// <summary>展开重命名表单(✎ 重命名键;预填当前名)。</summary>
    [RelayCommand]
    private void OpenRenameEditor()
    {
        if (_page.PlaylistId is null)
        {
            return;
        }

        RenameEditorName = PlaylistName;
        RenameEditorError = string.Empty;
        ShowRenameEditor = true;
    }

    /// <summary>收起重命名表单(取消 / Esc)。</summary>
    [RelayCommand]
    private void CancelRenameEditor()
    {
        ShowRenameEditor = false;
        RenameEditorError = string.Empty;
    }

    /// <summary>重命名表单保存:校验(重名排除自身;与当前名相同直接收起)通过即改名收起。</summary>
    [RelayCommand]
    public async Task ConfirmRenameEditorAsync()
    {
        if (_page.PlaylistId is not { } id)
        {
            return;
        }

        var name = RenameEditorName.Trim();
        var taken = _playlists.TakenNames().Where(n => n != PlaylistName).ToList();
        if (MusicPlaylistViewModel.ValidatePlaylistName(name, taken) is { } error)
        {
            RenameEditorError = error;
            return;
        }

        ShowRenameEditor = false;
        RenameEditorError = string.Empty;
        if (name != PlaylistName)
        {
            await RenamePlaylistAsync(name);
        }
    }

    /// <summary>详情「←」返回:回进详情前所在的列表页。</summary>
    [RelayCommand]
    private void DetailBack() => _page.Category = _page.ReturnCategory;

    // —— 装载(分类已是详情态)——

    public void Load(string category)
    {
        if (_page.ShowPlaylistDetail)
        {
            LoadPlaylist();
        }
        else if (_page.ShowAlbumDetail)
        {
            LoadAlbum();
        }
        else if (_page.ShowArtistDetail)
        {
            LoadArtist();
        }

        RefreshActions();
    }

    /// <summary>离开详情:清头图卡,动作行回到只有「播放全部」。</summary>
    public void ClearHeader()
    {
        SetHeader(null);
        RefreshActions();
    }

    /// <summary>动作行哪些键可见(IsPlaylist / ShowFavorite)跟着详情类型走:换类型后要通知视图,否则键面停在页面刚建时的样子。</summary>
    private void RefreshActions()
    {
        OnPropertyChanged(nameof(IsPlaylist));
        OnPropertyChanged(nameof(ShowFavorite));
    }

    private void LoadPlaylist()
    {
        if (_page.PlaylistId is not { } id || _playlists.LoadDetail(id) is not { } detail)
        {
            _page.Category = MusicPageState.Playlists; // 歌单已删:回歌单墙。
            return;
        }

        _tracks.Fill(detail.Tracks);
        SetHeader(detail.Name, Tr.F(Lang.Summary.PlaylistTracks, detail.TrackCount),
            detail.CoverPath, "ListMusic");
        Post(Tr.F(Lang.Status.PlaylistDetailFormat, detail.Name, detail.TrackCount));
    }

    private void LoadAlbum()
    {
        if (Album is not { } album)
        {
            _page.Category = MusicPageState.Library; // 目标没了(换库/重扫后专辑不在):回曲库页。
            return;
        }

        var tracks = _library.InAlbum(album.Key);
        _tracks.Fill(tracks);
        SetHeader(album.Album, Tr.F(Lang.Summary.AlbumTracksMinutes, tracks.Count, album.DurationMs / 60000),
            album.CoverPath, "Disc3");
        Post(Tr.F(Lang.Status.AlbumOpenFormat, album.Album, tracks.Count, album.Artist));
    }

    private void LoadArtist()
    {
        if (Artist is not { } artist)
        {
            _page.Category = MusicPageState.Library;
            return;
        }

        var tracks = _library.ByArtist(artist.Name);
        _tracks.Fill(tracks);
        SetHeader(artist.Name, artist.Summary, null, "Mic2");
        Post(Tr.F(Lang.Status.ArtistOpenFormat, artist.Name, tracks.Count));
    }

    private void SetHeader(string? title, string subtitle = "", string? cover = null, string icon = "Disc3")
    {
        ContextTitle = title ?? string.Empty;
        ContextSubtitle = subtitle;
        ContextCoverPath = cover;
        ContextIcon = icon;
        OnPropertyChanged(nameof(ContextKind));
        OnPropertyChanged(nameof(PlaylistName));
    }

    /// <summary>详情「♡ 收藏」(专辑/歌单):整张收藏或整张取消(按多数态反向)。</summary>
    [RelayCommand]
    public void ToggleFavorite()
    {
        var rows = _tracks.Rows;
        if (rows.Count == 0)
        {
            return;
        }

        var makeFavorite = rows.Any(t => !t.IsFavorite);
        _favorites.SetAll(rows.Select(t => t.Track.FilePath).ToList(), makeFavorite);
        foreach (var row in rows)
        {
            row.Track = row.Track with { Favorite = makeFavorite };
            row.RefreshFavorite();
        }

        Post(Tr.F(makeFavorite ? Lang.Status.FavOnFormat : Lang.Status.FavOffFormat, rows.Count));
    }

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
