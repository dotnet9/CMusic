using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell.TabBar;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell.TabBar;

/// <summary>
/// 底部 Tab 的结构(原型定稿 v2:四枚 —— ⌂ 首页 / ▤ 曲库 / ◉ 电台 / ⚙ 设置;搜歌已撤,搜索唯一入口在标题栏):
/// 四枚的顺序与图标、各去哪个分类(名字要资源管理器,界面用例里验)、当前页对应哪一枚——
/// 原型的高亮是「视图键精确相等」,所以最近播放 / 收藏 / 歌单 / 详情页没有一枚亮着。
/// </summary>
public sealed class MusicMobileTabsTests
{
    [Fact]
    public void FourTabs_InThePrototypeOrder_WithTheirIcons()
    {
        var tabs = MusicMobileTabs.Build();

        Assert.Equal(
            new[] { "home", "library", "radio", "settings" },
            tabs.Select(t => t.Key).ToArray());
        Assert.Equal(
            new[] { "Home", "LibraryBig", "Radio", "Settings" },
            tabs.Select(t => t.Icon).ToArray());
    }

    [Theory]
    [InlineData("home", MusicPageState.Home)]
    [InlineData("library", MusicPageState.Library)]
    [InlineData("radio", MusicPageState.Radio)]
    [InlineData("settings", null)]
    [InlineData("no-such-tab", null)]
    [InlineData("search", null)] // 搜歌 Tab 已撤:搜索唯一入口在标题栏
    public void CategoryOf_MapsATabToTheMusicPageItOpens(string key, string? expected)
    {
        Assert.Equal(expected, MusicMobileTabs.CategoryOf(key));
    }

    [Theory]
    [InlineData(MusicPageState.Home, true, false, "home")]
    [InlineData(MusicPageState.Search, true, false, null)] // 搜歌 Tab 已撤:搜索页没有一枚亮着
    [InlineData(MusicPageState.Library, true, false, "library")]
    [InlineData(MusicPageState.Albums, true, false, "library")] // 曲库页的四个 Tab 是同一个 library 视图
    [InlineData(MusicPageState.Artists, true, false, "library")]
    [InlineData(MusicPageState.MostPlayed, true, false, "library")]
    [InlineData(MusicPageState.Radio, true, false, "radio")]
    [InlineData(MusicPageState.Recent, true, false, null)]
    [InlineData(MusicPageState.Favorites, true, false, null)]
    [InlineData(MusicPageState.Playlists, true, false, null)]
    [InlineData("playlist:3", true, false, null)]
    [InlineData(MusicPageState.AlbumDetail, true, false, null)]
    [InlineData(MusicPageState.ArtistDetail, true, false, null)]
    [InlineData(MusicPageState.Home, false, false, null)] // 播放页占着内容区 / 不在音乐模块
    [InlineData(null, true, false, null)] // 没挂音乐页面
    [InlineData(MusicPageState.Radio, false, true, "settings")]
    [InlineData(MusicPageState.Home, true, true, "settings")]
    public void CurrentKey_IsTheTabWhoseViewIsOn(string? category, bool musicPageShown, bool settingsShown, string? expected)
    {
        Assert.Equal(expected, MusicMobileTabs.CurrentKey(category, musicPageShown, settingsShown));
    }
}
