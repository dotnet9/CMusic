using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Shell;

/// <summary>
/// 侧栏(原型定稿 v2)在产品壳里的形态:两分区——「音乐空间」(首页 / 发现音乐 / 在线电台) +
/// 「我的音乐」(本地曲库 / 我的歌单 / 我的收藏 / 最近播放)+ 收藏电台;⚙ 设置固定在侧栏底部 AI 入口之下。
/// </summary>
public sealed class SidebarUiTests : MusicUiTests
{
    [Fact]
    public Task Sidebar_MatchesTheRestructuredPrototype_AndSettingsRow_OpensSettings() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();

        var rows = HeadlessUi.Visible<Button>(app.Window)
            .Where(b => b.Classes.Contains("navrow")).ToList();
        var labels = rows.Select(HeadlessUi.TextOf).ToList();

        Assert.Equal(
        [
            Tr.R(Lang.Home.Title), // 首页(音乐空间)
            Tr.R(Lang.Sidebar.Discover), // 发现音乐
            Tr.R(Lang.Category.Radio), // 在线电台
            Tr.R(Lang.Sidebar.LocalMusic), // 本地曲库(我的音乐)
            Tr.R(Lang.Category.Playlists), // 我的歌单
            Tr.R(Lang.Category.Favorites), // 我的收藏
            Tr.R(Lang.Category.RecentlyPlayed), // 最近播放
            Tr.R(ShellLang.Nav.Settings), // ⚙ 设置(侧栏底部固定行,同为导航行样式)
        ], labels);

        // ⚙ 设置行:固定在侧栏底部(AI 助理入口之下),不在 NavItems 里
        var settingsRow = HeadlessUi.Visible<Button>(app.Window)
            .Single(b => b.Classes.Contains("navrow") && (b.Tag as string) == "action:shell:settings");
        await HeadlessUi.ClickAsync(app.Window, settingsRow);
        await HeadlessUi.SettleAsync();

        Assert.True(app.App.ShowSettings); // 进了设置页
    });

    [Fact]
    public Task SettingsRow_LightsUpWhileOnSettings_AndHomeRow_LightsUpOnHome() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();

        var rows = HeadlessUi.Visible<Button>(app.Window)
            .Where(b => b.Classes.Contains("navrow")).ToList();
        var homeRow = rows.Single(b => (b.Tag as string) == MusicSidebarItems.HomeAction);
        var settingsRow = HeadlessUi.Visible<Button>(app.Window)
            .Single(b => b.Classes.Contains("navrow") && (b.Tag as string) == "action:shell:settings");
        Assert.True(homeRow.Classes.Contains("navcur")); // 开库落首页:首页行亮

        await HeadlessUi.ClickAsync(app.Window, settingsRow);
        await HeadlessUi.WaitUntilAsync(() => app.App.ShowSettings
            && settingsRow.Classes.Contains("navcur") // 设置行亮
            && !homeRow.Classes.Contains("navcur"));

        await HeadlessUi.ClickAsync(app.Window, homeRow);
        await HeadlessUi.WaitUntilAsync(() => !app.App.ShowSettings
            && homeRow.Classes.Contains("navcur")
            && !settingsRow.Classes.Contains("navcur"));
        Assert.Equal(MusicPageState.Home, app.App.MusicModule!.Page.Category);
    });
}
