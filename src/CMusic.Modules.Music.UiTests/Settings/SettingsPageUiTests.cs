using System;
using Avalonia;
using Avalonia.Controls;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.Views.Settings.Controls;
using CMusic.Shell.Theming;
using CMusic.Shell.ViewModels;
using ArcButton = TKCode.Arc.Button;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Settings;

/// <summary>
/// 设置页(原型定稿:页头三件已删,只剩右上「← 返回」;卡=外观(单选即点即效)/AI 助理/关于 + 本机语言模型/MCP)
/// 的真实交互:「← 返回」回进设置前所在的模块;两列网格宽窗两列、窄窗单列;主题/语言单选点击即生效并跟随别的入口。
/// </summary>
public sealed class SettingsPageUiTests : MusicUiTests
{
    [Fact]
    public Task BackButton_ReturnsToTheModuleYouCameFrom() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        Assert.True(app.App.ShowSettings);
        Assert.False(app.App.ShowCrumb); // 原型定稿:设置页面包屑不显示(页头三件套已删)

        await HeadlessUi.ClickAsync(app.Window, BackButton(app));

        Assert.Equal("music", app.App.CurrentModule);
        Assert.False(app.App.ShowSettings);

        await app.App.NavigateToAsync("ai");
        await app.OpenSettingsAsync();
        await HeadlessUi.ClickAsync(app.Window, BackButton(app));

        Assert.Equal("ai", app.App.CurrentModule);
    });

    [Fact]
    public Task ThemeRadio_Selects_AndFollowsAnotherEntrance() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var appearance = app.App.Appearance;
        var wasDark = appearance.IsDark;
        try
        {
            var lightKey = ThemeRadio(app.Window, Tr.R(Lang.Settings.ThemeLight));
            await HeadlessUi.ClickAsync(app.Window, lightKey);

            Assert.False(appearance.IsDark); // 即点即效
            Assert.Equal("light", app.App.Settings.Load().Appearance); // 落盘
            Assert.True(lightKey.IsChecked);

            appearance.Set(ShellAppearance.Name(wasDark)); // 别的入口(标题栏历史行为)
            await HeadlessUi.SettleAsync(30);

            Assert.True(ThemeRadio(app.Window, Tr.R(Lang.Settings.ThemeDark)).IsChecked); // 单选跟手回深色
        }
        finally
        {
            appearance.Set(ShellAppearance.Name(wasDark)); // 全局主题还原,别的用例仍在产品默认的深色下跑
        }
    });

    [Fact]
    public Task LanguageRadio_Selects_AndHandsTheCultureToTheShell() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();

        var englishKey = LanguageRadio(app.Window, "English");
        await HeadlessUi.ClickAsync(app.Window, englishKey);
        await HeadlessUi.SettleAsync(30);

        Assert.Equal("en-US", app.App.LanguagePreference);
        Assert.True(englishKey.IsChecked);

        var chineseKey = LanguageRadio(app.Window, "中文");
        await HeadlessUi.ClickAsync(app.Window, chineseKey);
        await HeadlessUi.SettleAsync(30);

        Assert.Equal("zh-CN", app.App.LanguagePreference);
        Assert.True(chineseKey.IsChecked);
    });

    [Fact]
    public Task Grid_IsTwoColumnsOnWideWindows_AndOneColumnOnNarrowOnes() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();

        var cards = VisibleCards(app.Window).ToList();

        // 卡序(M171 六卡):外观 | AI 助理 / 在线音源 | 关于 | 本地语言模型 / MCP(末行单卡)
        Assert.Equal(
        [
            Tr.R(Lang.Settings.AppearanceSection),
            Tr.R(Lang.Settings.AiSection),
            Tr.R(Lang.Settings.SourcesSection),
            Tr.R(Lang.Settings.AboutSection),
            Tr.R(ShellLang.Settings.LocalLlmTitle),
            Tr.R(ShellLang.Settings.McpTitle),
        ], cards.Select(c => c.Title).ToList());

        // 宽窗(原型 > 1050px):外观 | AI 同行;在线音源 | 关于 同行;本机模型 | MCP 末行
        Assert.Equal(TopLeft(cards[0], app.Window).Y, TopLeft(cards[1], app.Window).Y, 1);
        Assert.True(TopLeft(cards[1], app.Window).X > TopLeft(cards[0], app.Window).X);
        Assert.Equal(TopLeft(cards[2], app.Window).Y, TopLeft(cards[3], app.Window).Y, 1);
        Assert.True(TopLeft(cards[4], app.Window).Y > TopLeft(cards[2], app.Window).Y);
        Assert.Equal(TopLeft(cards[4], app.Window).Y, TopLeft(cards[5], app.Window).Y, 1);

        app.Window.Width = 1000; // 窄窗(原型 ≤ 1050px):落成单列
        await HeadlessUi.SettleAsync();

        Assert.Equal(TopLeft(cards[0], app.Window).X, TopLeft(cards[1], app.Window).X, 1);
        Assert.True(TopLeft(cards[1], app.Window).Y > TopLeft(cards[0], app.Window).Y);
        Assert.True(TopLeft(cards[5], app.Window).Y > TopLeft(cards[4], app.Window).Y);
    });

    [Fact]
    public Task EveryRowIsOnlyAsTallAsItsTallestCard() => Ui(async () =>
    {
        using var app = new MusicTestApp();
        await app.OpenAsync();
        await app.OpenSettingsAsync();
        var cards = VisibleCards(app.Window).ToList();

        // 六张卡两列排(M171:外观 | AI 助理 / 在线音源 | 关于 / 本地语言模型 | MCP):行高 = 该行最高的一张
        Assert.Equal(6, cards.Count);
        Assert.Equal(TopLeft(cards[0], app.Window).Y, TopLeft(cards[1], app.Window).Y, 1);
        Assert.Equal(cards[0].Bounds.Height, cards[1].Bounds.Height, 1);
        Assert.Equal(TopLeft(cards[2], app.Window).Y, TopLeft(cards[3], app.Window).Y, 1);
        Assert.Equal(cards[2].Bounds.Height, cards[3].Bounds.Height, 1);
        Assert.True(TopLeft(cards[2], app.Window).Y >= BottomOf(cards[0], app.Window) + 13); // 行间距 14

        static double BottomOf(Control card, TopLevel window) =>
            new Point(0, card.Bounds.Height).Transform(card.TransformToVisual(window) ?? Matrix.Identity).Y;
    });

    /// <summary>可见的设置卡(按卡标题排出的顺序)。</summary>
    private static List<SettingsCard> VisibleCards(TopLevel window) =>
        HeadlessUi.Visible<SettingsCard>(window).ToList();

    /// <summary>页头「← 返回」键(按它绑的命令认,不靠文案)。</summary>
    private static ArcButton BackButton(MusicTestApp app) =>
        HeadlessUi.Visible<ArcButton>(app.Window).Single(b => ReferenceEquals(b.Command, app.App.SettingsPage.BackCommand));

    /// <summary>主题单选(按文案认)。</summary>
    private static RadioButton ThemeRadio(TopLevel window, string text) =>
        HeadlessUi.Visible<RadioButton>(window).Single(r =>
            r.GroupName == "themeOpt" && HeadlessUi.TextOf(r) == text);

    /// <summary>语言单选(按文案认)。</summary>
    private static RadioButton LanguageRadio(TopLevel window, string text) =>
        HeadlessUi.Visible<RadioButton>(window).Single(r =>
            r.GroupName == "langOpt" && HeadlessUi.TextOf(r) == text);

    /// <summary>控件左上角在窗口里的位置(不同父级下的卡片之间也能比)。</summary>
    private static Point TopLeft(Control control, TopLevel window) =>
        new Point(0, 0).Transform(control.TransformToVisual(window) ?? Matrix.Identity);
}
