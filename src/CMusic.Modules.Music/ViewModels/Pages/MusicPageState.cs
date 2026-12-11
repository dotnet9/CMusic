using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 页面分类状态:一个稳定键决定哪些视图可见、面包屑显示什么、详情往哪返回。
/// 只管「在哪个页面」,不装数据——数据在各页面子模块里。
/// </summary>
public sealed class MusicPageState : ObservableObject
{
    public const string Home = "home";
    public const string Search = "search";
    public const string Recent = "recent";
    public const string Favorites = "favorites";

    /// <summary>本地曲库页·歌曲 Tab(也是曲库页的默认落点)。</summary>
    public const string Library = "all";
    public const string Albums = "albums";
    public const string Artists = "artists";

    /// <summary>原型没给「最常听」入口:暂挂曲库页第四 Tab,待定。</summary>
    public const string MostPlayed = "most-played";

    public const string Playlists = "playlists";
    public const string PlaylistDetailPrefix = "playlist:";
    public const string Radio = "radio";
    public const string AlbumDetail = "album-detail";
    public const string ArtistDetail = "artist-detail";

    /// <summary>曲库页 Tab 点击命令(歌曲/专辑/歌手/最常听;参数是分类键)。</summary>
    public ICommand SelectTabCommand { get; }

    public MusicPageState()
    {
        SelectTabCommand = new RelayCommand<string?>(key => Category = key ?? Library);
        RefreshNames(); // 分类名注册表与曲库 Tab 一建好就有(语言切换时再重建)
    }

    private string _category = Home;

    /// <summary>当前分类(稳定键)。唯一真源:改它即换页,派生可见性随之广播。</summary>
    public string Category
    {
        get => _category;
        set
        {
            if (SetProperty(ref _category, value))
            {
                OnCategoryChanged();
            }
        }
    }

    // —— 分类判定(纯函数,视图与子模块共用同一套语义) ——

    /// <summary>本地曲库页(歌曲/专辑/歌手/最常听四个 Tab 共用一个页面壳:页头 + 统计 + Tab 行)。</summary>
    public static bool IsLibraryTab(string category) =>
        category is Library or Albums or Artists or MostPlayed;

    public static bool IsPlaylistDetail(string category) =>
        category.StartsWith(PlaylistDetailPrefix, StringComparison.Ordinal);

    /// <summary>专辑/歌手/歌单详情页(原型 detailView 共用)。</summary>
    public static bool IsDetailCategory(string category) =>
        IsPlaylistDetail(category) || category is AlbumDetail or ArtistDetail;

    public static long? PlaylistIdOf(string category) =>
        IsPlaylistDetail(category) && long.TryParse(category[PlaylistDetailPrefix.Length..], out var id) ? id : null;

    // —— 派生可见性(视图 IsVisible 直接绑) ——

    public bool ShowHome => Category == Home;
    public bool ShowSearch => Category == Search;
    public bool ShowLibrary => IsLibraryTab(Category);
    public bool ShowAlbums => Category == Albums;
    public bool ShowArtists => Category == Artists;
    public bool ShowMostPlayed => Category == MostPlayed;
    public bool ShowLibrarySongs => Category is Library or MostPlayed;
    public bool ShowRecent => Category == Recent;
    public bool ShowFavorites => Category == Favorites;
    public bool ShowPlaylists => Category == Playlists;
    public bool ShowPlaylistDetail => IsPlaylistDetail(Category);
    public bool ShowAlbumDetail => Category == AlbumDetail;
    public bool ShowArtistDetail => Category == ArtistDetail;
    public bool IsDetailPage => IsDetailCategory(Category);
    public bool ShowRadio => Category == Radio;

    /// <summary>详情「♡ 收藏」键可见范围(原型:专辑与歌单显示,歌手不显示)。</summary>
    public bool ShowDetailFavorite => ShowPlaylistDetail || ShowAlbumDetail;

    public long? PlaylistId => PlaylistIdOf(Category);

    /// <summary>
    /// 当前分类对应的一级目的地键(侧栏高亮/面包屑用):曲库各 Tab 与专辑/歌手详情归「本地曲库」,
    /// 歌单详情归「我的歌单」,其余与分类同键。
    /// </summary>
    public string PrimaryCategory => Category switch
    {
        Albums or Artists or MostPlayed or AlbumDetail or ArtistDetail => Library,
        var detail when IsPlaylistDetail(detail) => Playlists,
        _ => Category,
    };

    /// <summary>
    /// 内容顶栏面包屑(原型 viewNames):详情页 = 「详情」(专辑/歌手/歌单共用一页,原型同文案);
    /// 其余显示一级目的地名(PrimaryCategory 只管侧栏点亮,不进面包屑)。
    /// </summary>
    public string Crumb => IsDetailCategory(Category) ? Tr.R(Lang.View.Detail) : NameOf(PrimaryCategory);

    /// <summary>曲库页 Tab 行可见的 Tab(歌曲/专辑/歌手 + 最常听)。</summary>
    public ObservableCollection<CategoryChipViewModel> LibraryTabs { get; } = [];

    /// <summary>分类名注册表(稳定键 → 当前语言显示名;面包屑/移动端 Tab 取名用)。</summary>
    public ObservableCollection<CategoryChipViewModel> CategoryChips { get; } = [];

    private static readonly string[] VisibilityNotifications =
    [
        nameof(ShowHome), nameof(ShowSearch), nameof(ShowLibrary), nameof(ShowAlbums), nameof(ShowArtists),
        nameof(ShowMostPlayed), nameof(ShowLibrarySongs), nameof(ShowRecent), nameof(ShowFavorites), nameof(ShowPlaylists),
        nameof(ShowPlaylistDetail), nameof(ShowAlbumDetail), nameof(ShowArtistDetail), nameof(IsDetailPage),
        nameof(ShowRadio), nameof(ShowDetailFavorite), nameof(PrimaryCategory), nameof(PlaylistId), nameof(Crumb),
    ];

    private void OnCategoryChanged()
    {
        // Show* 是 Category 的派生计算属性:必须逐个广播,否则视图 IsVisible 绑定停在初始状态。
        foreach (var name in VisibilityNotifications)
        {
            OnPropertyChanged(name);
        }

        SyncTabSelection();
    }

    /// <summary>按稳定键取当前语言的分类名(没登记的键原样返回)。</summary>
    public string NameOf(string key) =>
        CategoryChips.FirstOrDefault(c => c.Key == key)?.Name ?? key;

    /// <summary>按当前语言重建分类注册表与曲库 Tab(稳定键保留,选中态按当前 Category 恢复)。</summary>
    public void RefreshNames()
    {
        CategoryChips.Clear();
        foreach (var (key, name) in new[]
        {
            (Home, Tr.R(Lang.Home.Title)),
            (Search, Tr.R(Lang.Sidebar.OnlineSearch)),
            (Recent, Tr.R(Lang.Category.RecentlyPlayed)),
            (Favorites, Tr.R(Lang.Category.Favorites)),
            (Library, Tr.R(Lang.Category.LocalLibrary)),
            (Albums, Tr.R(Lang.Category.Albums)),
            (Artists, Tr.R(Lang.Category.Artists)),
            (MostPlayed, Tr.R(Lang.Category.MostPlayed)),
            (Playlists, Tr.R(Lang.Category.Playlists)),
            (Radio, Tr.R(Lang.Category.Radio)),
        })
        {
            CategoryChips.Add(new CategoryChipViewModel(key, name));
        }

        LibraryTabs.Clear();
        LibraryTabs.Add(new CategoryChipViewModel(Library, Tr.R(Lang.Category.Songs)) { Command = SelectTabCommand });
        LibraryTabs.Add(new CategoryChipViewModel(Albums, Tr.R(Lang.Category.Albums)) { Command = SelectTabCommand });
        LibraryTabs.Add(new CategoryChipViewModel(Artists, Tr.R(Lang.Category.Artists)) { Command = SelectTabCommand });
        LibraryTabs.Add(new CategoryChipViewModel(MostPlayed, Tr.R(Lang.Category.MostPlayed)) { Command = SelectTabCommand });

        SyncTabSelection();
    }

    private void SyncTabSelection()
    {
        foreach (var tab in LibraryTabs)
        {
            tab.IsCurrent = tab.Key == Category;
        }
    }

    // —— 详情来路(备忘录):记进详情前所在的列表页,「←」回去 ——

    private string? _detailReturn;

    /// <summary>进详情前调用(从详情进另一张详情时保留最初的来路,返回一次就回到列表)。</summary>
    public void RememberReturn()
    {
        if (!IsDetailCategory(Category))
        {
            _detailReturn = Category;
        }
    }

    /// <summary>详情返回目标:来路;来路缺失或也是详情时回对应列表页。</summary>
    public string ReturnCategory =>
        _detailReturn is { } back && !IsDetailCategory(back)
            ? back
            : IsPlaylistDetail(Category) ? Playlists : Library;
}
