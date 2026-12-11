using Avalonia.Controls;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 搜歌页(原型定稿:标题栏是唯一搜索入口,来源/最近词都在标题栏联想层)——页面只剩推荐歌手引导区与结果三态:
/// 开屏默认搜首位推荐歌手且芯片高亮,点推荐芯片换歌手重搜;搜过即收起引导区,清词恢复开屏。
/// </summary>
public sealed class SearchPageUiTests : MusicUiTests
{
    [Fact]
    public Task RecommendChip_ClickSearchesThatArtist_AndHighlights() => Ui(async () =>
    {
        using var stub = new GdStub();
        using var ui = new MusicUiWindow();
        stub.AddSource(ui.Library.Database);
        await ui.GoToAsync(MusicPageState.Search);
        await HeadlessUi.WaitUntilAsync(() => ui.Module.Search.HasSearchResults);
        var search = ui.Module.Search;
        Assert.Equal(
            RecommendArtistChips.Artists,
            HeadlessUi.ChipRow(ui.Window, search.ApplyRecommendCommand).Select(HeadlessUi.TextOf).ToList());
        Assert.True(HeadlessUi.IsCurrentChip(HeadlessUi.ChipRow(ui.Window, search.ApplyRecommendCommand, "周杰伦"))); // 开屏默认搜的歌手高亮(没搜过,引导区在)

        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.ChipRow(ui.Window, search.ApplyRecommendCommand, "林俊杰"));
        await HeadlessUi.WaitUntilAsync(() => search.SearchQuery == "林俊杰" && !search.ShowSearchLoading);

        Assert.False(search.ShowSearchAssist); // 搜过即收起引导区(芯片随行隐藏)
        Assert.True(search.Recommend.Chips.Single(c => c.Key == "林俊杰").IsCurrent); // 高亮在 VM 态(引导区收起时芯片不在视觉树)
        Assert.False(search.Recommend.Chips.Single(c => c.Key == "周杰伦").IsCurrent);
        Assert.True(search.HasSearchResults);
    });

    [Fact]
    public Task RecommendSection_TogglesWithTheExecutedSearch() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Search);
        var search = ui.Module.Search;

        Assert.True(HasText(ui, Tr.R(Lang.Search.Recommend))); // 开屏:推荐歌手引导区在(还没搜过)

        await ui.SearchAsync("歌"); // 本地命中:标题栏框有词 → 引导区收起

        Assert.False(search.ShowSearchAssist);
        Assert.False(HasText(ui, Tr.R(Lang.Search.Recommend)));
        Assert.True(search.HasSearchResults);

        await ui.ClearSearchBoxAsync(); // 清框:引导区恢复(结果列表保留,与原型「清空恢复开屏入口」一致)

        Assert.True(search.ShowSearchAssist);
        Assert.True(HasText(ui, Tr.R(Lang.Search.Recommend)));
    });

    private static bool HasText(MusicUiWindow ui, string text) =>
        HeadlessUi.Visible<TextBlock>(ui.Window).Any(t => t.Text == text);
}
