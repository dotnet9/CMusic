using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows.Menu;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows;

/// <summary>
/// 曲目行(首页最近在听/本地曲库/收藏/最近播放/各详情页共用;原型 .track);行控件只认 <see cref="IMusicTrackRowModel" />,搜歌结果行走同一套。
/// 行自己不认识数据库与播放中心:播放与收藏经构造注入的回调交给拥有它的列表,
/// 「⋯」菜单动作经 <see cref="IMusicTrackRowActions" />(不传则这一行没有菜单键)。
/// </summary>
public sealed partial class MusicTrackRowViewModel : ObservableObject, IMusicTrackRowModel
{
    /// <summary>扫描器给无标签文件补的专辑占位;副行/专辑列遇到它按「无专辑」处理。</summary>
    public const string UnknownAlbum = "未知专辑";

    private readonly Action<MusicTrackRowViewModel> _play;
    private readonly Action<MusicTrackRowViewModel, bool>? _toggleFavorite;
    private readonly IMusicTrackRowActions? _actions;

    public MusicTrackRowViewModel(MusicTrack track, Action<MusicTrackRowViewModel> play,
        Action<MusicTrackRowViewModel, bool>? toggleFavorite = null, IMusicTrackRowActions? actions = null)
    {
        Track = track;
        _play = play;
        _toggleFavorite = toggleFavorite;
        _actions = actions;
    }

    public MusicTrack Track { get; set; }

    public string Title => Track.Title;

    public string Artist => Track.Artist;

    /// <summary>专辑名(占位专辑留空;副行用——原型行里没有专辑列)。</summary>
    public string AlbumText => Track.Album == UnknownAlbum ? string.Empty : Track.Album;

    /// <summary>副行「歌手 · 专辑」(原型 .track-sub;专辑缺失只显歌手)。</summary>
    public string Subline => AlbumText.Length > 0 ? $"{Artist} · {AlbumText}" : Artist;

    public string Duration => FormatDuration(Track.DurationMs);

    public bool IsFavorite => Track.Favorite;

    /// <summary>收藏字形(列表与详情页的动作键用;行内不再有 ♡,收藏在「⋯」菜单里)。</summary>
    public string FavoriteGlyph => IsFavorite ? "♥" : "♡";

    /// <summary>这一行能不能收藏(拥有它的列表给了收藏回调)——「⋯」菜单里才出收藏那一项。</summary>
    public bool CanToggleFavorite => _toggleFavorite is not null;

    /// <summary>「⋯」菜单里收藏那一项的文案(已收藏 → 取消收藏)。</summary>
    private string FavoriteMenuLabel => Tr.R(IsFavorite ? Lang.View.Unfavorite : Lang.View.Favorite);

    /// <summary>上次播放相对时间(最近播放页副行;未播过为空,M103)。</summary>
    public string LastPlayedText => FormatLastPlayed(Track.LastPlayedAt);

    /// <summary>内嵌封面缓存路径(QQ 音乐式行内缩略图;缺失回落 ♪ 占位)。</summary>
    public string? CoverPath => string.IsNullOrWhiteSpace(Track.CoverPath) ? null : Track.CoverPath;

    /// <summary>库内曲目的封面只有缓存路径这一路(在线位图是搜歌行的事)。</summary>
    public Avalonia.Media.Imaging.Bitmap? CoverImage => null;

    public bool HasCover => CoverPath is not null;

    /// <summary>列表行不做实时过滤,恒可见。</summary>
    public bool IsVisible => true;

    /// <summary>行首两位序号(原型 .track .num「01」;拥有它的列表装行时赋值)。</summary>
    [ObservableProperty]
    public partial string Number { get; set; } = string.Empty;

    /// <summary>列表内位次(0 起;整行播放据此定位)。</summary>
    [ObservableProperty]
    public partial int Index { get; set; } = -1;

    /// <summary>正在播放的行(标题落品牌色,缩略图铺一层品牌色淡底的 ♫ 徽标)。</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>这一行带不带「⋯」菜单键。</summary>
    public bool HasActions => _actions is not null;

    /// <summary>当前在歌单详情里:菜单多出「移出歌单 / 上移 / 下移」。</summary>
    public bool CanEditPlaylist => _actions?.CanEditPlaylist == true;

    /// <summary>「添加到歌单」子菜单的可选歌单。</summary>
    public IReadOnlyList<PlaylistCardViewModel> PlaylistChoices => _actions?.Playlists ?? [];

    /// <summary>
    /// 「⋯」菜单的内容,与原型 .ctxmenu 的条目一一对应(每次打开现装,收藏态变了文案就是新的):
    /// [收藏 / 取消收藏] ─ 下一首播放 · 查看专辑 · 查看歌手 ─ [歌单详情里:上移 · 下移 · 移出歌单] ─ 添加到歌单:各歌单 · ＋ 新歌单(先问名字)。
    /// </summary>
    public IReadOnlyList<TrackMenuEntry> MenuItems
    {
        get
        {
            var menu = new TrackMenu();
            if (CanToggleFavorite)
            {
                menu.Action(FavoriteMenuLabel, ToggleFavoriteCommand).Separator();
            }

            menu.Action(Tr.R(Lang.View.PlayNext), QueueNextCommand)
                .Action(Tr.R(Lang.View.ViewAlbum), ViewAlbumCommand)
                .Action(Tr.R(Lang.View.ViewArtist), ViewArtistCommand);
            if (CanEditPlaylist)
            {
                menu.Separator()
                    .Action(Tr.R(Lang.View.MoveUp), MoveUpCommand)
                    .Action(Tr.R(Lang.View.MoveDown), MoveDownCommand)
                    .Action(Tr.R(Lang.View.RemoveFromPlaylistRow), RemoveFromPlaylistCommand);
            }

            return menu.PlaylistSection(PlaylistChoices, AddToPlaylistCommand, CreatePlaylistAndAddCommand).Build();
        }
    }

    [RelayCommand]
    private void Play() => _play(this);

    System.Windows.Input.ICommand IMusicTrackRowModel.PlayCommand => PlayCommand;

    /// <summary>收藏切换(「⋯」菜单里的那一项;拥有它的列表负责落库并回写展示态)。</summary>
    [RelayCommand]
    private void ToggleFavorite()
    {
        _toggleFavorite?.Invoke(this, !IsFavorite);
        RefreshFavorite();
    }

    [RelayCommand]
    private void QueueNext() => _actions?.QueueNext(this);

    [RelayCommand]
    private void ViewAlbum() => _actions?.ViewAlbum(this);

    [RelayCommand]
    private void ViewArtist() => _actions?.ViewArtist(this);

    [RelayCommand]
    private Task AddToPlaylist(PlaylistCardViewModel? playlist) =>
        playlist is null ? Task.CompletedTask : _actions?.AddToPlaylistAsync(this, playlist.Id) ?? Task.CompletedTask;

    [RelayCommand]
    private Task RemoveFromPlaylist() => _actions?.RemoveFromPlaylistAsync(this) ?? Task.CompletedTask;

    [RelayCommand]
    private Task MoveUp() => _actions?.MoveInPlaylistAsync(this, -1) ?? Task.CompletedTask;

    [RelayCommand]
    private Task MoveDown() => _actions?.MoveInPlaylistAsync(this, 1) ?? Task.CompletedTask;

    /// <summary>菜单「＋ 新歌单」(参数是歌单名)。</summary>
    [RelayCommand]
    private Task CreatePlaylistAndAdd(string? name) =>
        string.IsNullOrWhiteSpace(name) ? Task.CompletedTask : _actions?.CreatePlaylistAndAddAsync(this, name.Trim()) ?? Task.CompletedTask;

    /// <summary>曲目对象被替换(收藏态回写)后刷新派生展示(菜单整体重装:收藏那一项的文案跟着变)。</summary>
    public void RefreshFavorite()
    {
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(MenuItems));
    }

    /// <summary>unix 秒 → 今天/昨天/N 天前 相对描述(双语经资源;测试态返回键名前缀,纯逻辑可测)。</summary>
    public static string FormatLastPlayed(long unixSeconds, DateTime? now = null)
    {
        if (unixSeconds <= 0)
        {
            return string.Empty;
        }

        var played = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;
        var today = (now ?? DateTime.Now).Date;
        var days = (today - played.Date).Days;
        var clock = played.ToString("HH:mm");
        return days switch
        {
            0 => Tr.F(Lang.Summary.LastToday, clock),
            1 => Tr.F(Lang.Summary.LastYesterday, clock),
            _ => Tr.F(Lang.Summary.LastDays, days, clock),
        };
    }

    public static string FormatDuration(long ms)
    {
        if (ms <= 0)
        {
            return "--:--";
        }

        var total = (int)TimeSpan.FromMilliseconds(ms).TotalSeconds;
        return $"{total / 60:D2}:{total % 60:D2}";
    }
}
