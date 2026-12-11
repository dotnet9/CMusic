using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell;

/// <summary>
/// 侧栏结构(原型定稿 v2):两分区——「音乐空间」(首页 / 发现音乐 / 在线电台) +
/// 「我的音乐」(本地曲库 / 我的歌单 / 我的收藏 / 最近播放),收藏电台随收藏出现;
/// ⚙ 设置不在 NavItems 里(视图固定在侧栏底部 AI 入口之下)。搜歌行的文案是「发现音乐」。
/// </summary>
public sealed class MusicSidebarItemsTests
{
    [Fact]
    public void Build_TwoGroups_InPrototypeOrder()
    {
        var items = MusicSidebarItems.Build([]);

        Assert.Equal(
        [
            Section(Lang.Sidebar.MusicSpace),
            MusicSidebarItems.HomeAction,
            MusicSidebarItems.SearchAction, // 文案 = 发现音乐
            MusicSidebarItems.RadioAction,
            Section(Lang.Sidebar.MyMusicSection),
            "music", MusicSidebarItems.PlaylistsAction, MusicSidebarItems.FavoritesAction, MusicSidebarItems.RecentAction,
        ], items.Select(Key).ToList());
        Assert.Equal(2, items.Count(i => i.IsSection));
        Assert.All(items.Where(i => !i.IsSection), row => Assert.False(string.IsNullOrEmpty(row.Icon)));
    }

    [Fact]
    public void Discover_IsTheSearchRow_Label()
    {
        var items = MusicSidebarItems.Build([]);
        var row = items.Single(i => i.Module == MusicSidebarItems.SearchAction);

        Assert.Equal(CMusic.Shell.Localization.Tr.R(Lang.Sidebar.Discover), row.Label);
    }

    [Fact]
    public void WithFavorites_AddsFavoriteStationsSection_AtTheEnd()
    {
        var items = MusicSidebarItems.Build(
        [
            new MusicStation(7, "夜车", "http://radio/a", "", 1),
            new MusicStation(9, "清晨咖啡馆", "http://radio/b", "", 1),
        ]);

        var tail = items.TakeLast(3).ToList();
        Assert.Equal(Section(Lang.Sidebar.FavoriteStations), Key(tail[0])); // 收藏电台区在最后
        Assert.Equal("action:playstation:7", tail[1].Module);
        Assert.Equal("action:playstation:9", tail[2].Module);
        Assert.Equal("夜车", tail[1].Label);
        Assert.All(tail.Skip(1), row => Assert.False(row.IsSub));
    }

    // 单测里 Tr.R 返回资源键:分区标题按键名比对
    private static string Section(string labelKey) => "§" + labelKey;

    private static string Key(CMusic.Shell.ViewModels.ShellNavItem item) => item.IsSection ? "§" + item.Label : item.Module;

    // —— 当前页 → 侧栏哪一行亮(与底部 Tab 同一条规则,原型 .nav button.active 只认当前视图键) ——

    [Theory]
    [InlineData(MusicPageState.Home, MusicSidebarItems.HomeAction)]
    [InlineData(MusicPageState.Search, MusicSidebarItems.SearchAction)]
    [InlineData(MusicPageState.Recent, MusicSidebarItems.RecentAction)]
    [InlineData(MusicPageState.Favorites, MusicSidebarItems.FavoritesAction)]
    [InlineData(MusicPageState.Radio, MusicSidebarItems.RadioAction)]
    [InlineData(MusicPageState.Library, "music")] // 曲库页归「本地曲库」
    [InlineData(MusicPageState.Albums, "music")]
    [InlineData(MusicPageState.Artists, "music")]
    [InlineData(MusicPageState.MostPlayed, "music")]
    [InlineData(MusicPageState.Playlists, MusicSidebarItems.PlaylistsAction)]
    [InlineData("playlist:5", MusicSidebarItems.PlaylistsAction)] // 歌单详情归「我的歌单」
    [InlineData(MusicPageState.AlbumDetail, null)] // 详情页没有一行亮着
    [InlineData(MusicPageState.ArtistDetail, null)]
    [InlineData(null, null)]
    public void CurrentAction_MapsThePageToItsSidebarRow(string? category, string? expected)
    {
        Assert.Equal(expected, MusicSidebarItems.CurrentAction(category));
    }

    [Fact]
    public void SettingsRow_LivesInTheView_BelowTheAiEntry()
    {
        // ⚙ 设置不在 NavItems(M159a 定稿):视图侧栏底部固定行,Tag 走同一导航管线
        Assert.Equal("action:shell:settings", MusicSidebarItems.SettingsAction);
    }
}
