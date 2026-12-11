using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 标题栏搜索簇(原型定稿:标题栏是唯一搜索入口)的提交语义:回车真搜一次并记入历史、面包屑落在线搜歌;
/// 逐字输入驱动的是联想层(弹层过滤见 MusicTitleSearchViewUiTests),不再即时过滤结果页。
/// </summary>
public sealed class TopBarSearchUiTests : MusicUiTests
{
    [Fact]
    public Task Enter_RunsSearch_AndRecordsHistory() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Search);

        await ui.SearchAsync("歌");

        Assert.Equal("歌", ui.Module.Search.SearchQuery);
        Assert.Equal(3, ui.Module.Search.SearchResults.Count); // 本地三首命中
        Assert.Equal("歌", Assert.Single(ui.Library.Service<ISearchHistory>().Recent()));
        Assert.Equal(Tr.R(Lang.Sidebar.OnlineSearch), ui.Page.Crumb);
    });
}
