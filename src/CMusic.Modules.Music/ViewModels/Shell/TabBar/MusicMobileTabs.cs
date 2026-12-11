using CMusic.Modules.Music.ViewModels.Pages;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell.TabBar;

/// <summary>
/// 底部 Tab 的结构(原型定稿 v2:.mobile-tabs 四枚 —— ⌂ 首页 / ▤ 曲库 / ◉ 电台 / ⚙ 设置;搜歌已撤,
/// 搜索唯一入口在标题栏)。这里只定有哪些、各去哪个页面、当前页对应哪一枚;
/// 点了怎么导航在外壳(与侧栏同一套导航管线)。高亮是「视图键精确相等」:
/// 最近播放 / 收藏 / 歌单 / 详情 / 播放中心页没有一枚亮着。
/// </summary>
public static class MusicMobileTabs
{
    public const string Home = "home";

    public const string Library = "library";

    public const string Radio = "radio";

    public const string Settings = "settings";

    public static IReadOnlyList<MusicTabItem> Build() =>
    [
        new(Home, "Home", () => Tr.R(Lang.Home.Title)),
        new(Library, "LibraryBig", () => Tr.R(Lang.Tab.Library)),
        new(Radio, "Radio", () => Tr.R(Lang.Tab.Radio)),
        new(Settings, "Settings", () => Tr.R(ShellLang.Nav.Settings)),
    ];

    /// <summary>点了某枚 Tab 之后音乐页面该落在哪个分类(设置不是音乐页面,返回 null)。</summary>
    public static string? CategoryOf(string key) => key switch
    {
        Home => MusicPageState.Home,
        Library => MusicPageState.Library,
        Radio => MusicPageState.Radio,
        _ => null,
    };

    /// <summary>当前页对应哪一枚;没有一枚对应返回 null(音乐页面没在台上,或放的是别的分类)。</summary>
    public static string? CurrentKey(string? category, bool musicPageShown, bool settingsShown)
    {
        if (settingsShown)
        {
            return Settings;
        }

        if (!musicPageShown || category is null)
        {
            return null;
        }

        // 曲库页的四个 Tab(歌曲 / 专辑 / 歌手 / 最常听)在原型里是同一个 library 视图。
        if (MusicPageState.IsLibraryTab(category))
        {
            return Library;
        }

        return category is Home or Radio ? category : null;
    }
}
