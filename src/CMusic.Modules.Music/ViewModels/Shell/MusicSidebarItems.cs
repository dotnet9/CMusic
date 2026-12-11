using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Shell.ViewModels;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 卡带侧栏的结构(原型定稿):扁平四项——首页 / 最近播放 / 我的收藏 / 设置(⚙,标题栏齿轮已并入),
/// 有收藏才出现的「收藏电台」区。本地曲库 / 我的歌单 / 在线电台页保留(入口在首页快捷卡与标题栏搜索),不再占侧栏。
/// 这里只决定有哪些行、什么顺序;点了做什么在外壳 VM 的 RunSidebarAction。
/// </summary>
public static class MusicSidebarItems
{
    /// <summary>首页。</summary>
    public const string HomeAction = "action:cat:home";

    /// <summary>在线搜歌结果页(首页「探索更多」等仍指向它;入口以标题栏搜索为主)。</summary>
    public const string SearchAction = "action:opensearch";

    /// <summary>最近播放。</summary>
    public const string RecentAction = "action:cat:recent";

    /// <summary>我的收藏。</summary>
    public const string FavoritesAction = "action:cat:favorites";

    /// <summary>我的歌单(页面保留;入口在首页快捷卡)。</summary>
    public const string PlaylistsAction = "action:cat:playlists";

    /// <summary>在线电台(页面保留;入口在首页快捷卡与标题栏电台搜索)。</summary>
    public const string RadioAction = "action:cat:radio";

    /// <summary>设置(壳层标签页,⚙;原型定稿 v2:固定在侧栏底部 AI 助理入口之下,标题栏齿轮已移除)。</summary>
    public const string SettingsAction = SettingsViewTag;

    /// <summary>收藏电台行的键(点击即播)。</summary>
    public static string PlayStationAction(long stationId) => $"action:playstation:{stationId}";

    /// <summary>
    /// 当前页对应侧栏哪一行(原型 .nav button.active 只认当前视图键):首页 / 最近播放 / 我的收藏 / 设置各是自己的行,
    /// 曲库页的四个 Tab 归「本地曲库」、歌单页归「我的歌单」、电台页归「在线电台」——这三行已不在侧栏,落在这些页就没有一行亮着。
    /// </summary>
    public static string? CurrentAction(string? category)
    {
        if (category is null)
        {
            return null;
        }

        if (MusicPageState.IsLibraryTab(category))
        {
            return "music"; // 「本地曲库」行的模块键
        }

        if (category == MusicPageState.Playlists || MusicPageState.IsPlaylistDetail(category))
        {
            return PlaylistsAction;
        }

        return category switch
        {
            MusicPageState.Home => HomeAction,
            MusicPageState.Search => SearchAction,
            MusicPageState.Recent => RecentAction,
            MusicPageState.Favorites => FavoritesAction,
            MusicPageState.Radio => RadioAction,
            _ => null,
        };
    }

    public static List<ShellNavItem> Build(IReadOnlyList<MusicStation> favoriteStations)
    {
        var items = new List<ShellNavItem>
        {
            Section(Tr.R(MusicLang.Sidebar.MusicSpace), 8), // 音乐空间(首区贴顶 8,原型 .nav-label)
            new(HomeAction, Tr.R(MusicLang.Home.Title), "Home"),
            new(SearchAction, Tr.R(MusicLang.Sidebar.Discover), "Globe"), // 发现音乐(原「在线搜歌」)
            new(RadioAction, Tr.R(MusicLang.Category.Radio), "Radio"),
            Section(Tr.R(MusicLang.Sidebar.MyMusicSection)), // 我的音乐(nav-label-spaced:上距 24)
            new("music", Tr.R(MusicLang.Sidebar.LocalMusic), "LibraryBig"),
            new(PlaylistsAction, Tr.R(MusicLang.Category.Playlists), "ListMusic"),
            new(FavoritesAction, Tr.R(MusicLang.Category.Favorites), "Heart"),
            new(RecentAction, Tr.R(MusicLang.Category.RecentlyPlayed), "History"),
        };

        // 收藏电台:动态分区,点击即播(收藏是日常听电台的入口)。
        if (favoriteStations.Count > 0)
        {
            items.Add(Section(Tr.R(MusicLang.Sidebar.FavoriteStations)));
            items.AddRange(favoriteStations.Select(station =>
                new ShellNavItem(PlayStationAction(station.Id), station.Name, "Heart")));
        }

        return items;
    }

    /// <summary>⚙ 设置行不在 NavItems 里:视图把它固定在侧栏底部(AI 助理入口之下,原型 nav-settings)。</summary>
    public const string SettingsViewTag = "action:shell:settings";

    /// <summary>分区头:首区上距 8、后续区 24(原型 .nav-label / .nav-label-spaced)。</summary>
    private static ShellNavItem Section(string label, double topSpacing = 24) =>
        new("", label, "", isSection: true, sectionTopSpacing: topSpacing);
}
