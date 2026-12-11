using Avalonia.Controls;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>音乐馆(首页)的真实交互:Hero「随机播放」整库入队,快速进入卡换页。</summary>
public sealed class HomePageUiTests : MusicUiTests
{
    [Fact]
    public Task ShuffleAll_Click_EnqueuesTheWholeLibrary() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);

        await HeadlessUi.ClickAsync(ui.Window, LibraryPageUiTests.ButtonWithText(ui, Tr.R(Lang.Home.ShuffleAll)));
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.CurrentItem is not null);

        Assert.Equal(3, ui.Library.NowPlaying.Queue.Count);
        Assert.Equal(MusicPageState.Home, ui.Page.Category); // 随机播放不换页
    });

    [Fact]
    public Task QuickCard_Click_NavigatesToItsPage() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Home);
        var recentCard = HeadlessUi.Visible<Button>(ui.Window)
            .Single(b => b.Classes.Contains("quick") && b.CommandParameter as string == MusicPageState.Recent);

        await HeadlessUi.ClickAsync(ui.Window, recentCard);

        Assert.Equal(MusicPageState.Recent, ui.Page.Category);
        Assert.True(ui.Page.ShowRecent);
        Assert.False(ui.Page.ShowHome);
    });
}
