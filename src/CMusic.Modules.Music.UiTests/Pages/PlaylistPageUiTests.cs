using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.Views.Controls;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using ArcInput = TKCode.Arc.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>
/// 歌单页(原型 #playlistsView)的页内新建表单(M164-4 对齐原型 .playlist-editor):
/// 「新建歌单」卡展开表单;空名保存错误行出现不收起;合法名保存建单收起。
/// </summary>
public sealed class PlaylistPageUiTests : MusicUiTests
{
    [Fact]
    public Task CreateCard_OpensInPageEditor_Validates_AndCreatesOnConfirm() => Ui(async () =>
    {
        var ui = new MusicUiWindow();
        await ui.GoToAsync(MusicPageState.Playlists);
        Assert.False(ui.Library.Database.GetPlaylists().Any());

        var createCard = HeadlessUi.Visible<Button>(ui.Window).First(b => b.Classes.Contains("createcard"));
        await HeadlessUi.ClickAsync(ui.Window, createCard);
        await HeadlessUi.SettleAsync();

        var form = ui.Window.GetVisualDescendants().OfType<MusicPlaylistEditorForm>()
            .Single(f => f.IsEffectivelyVisible); // 表单展开
        var input = form.GetVisualDescendants().OfType<ArcInput>().Single();

        // 空名保存:错误行出现、表单不收起、不建单
        var save = ArcButtonWithText(ui, Tr.R(Lang.View.CreatePlaylist));
        await HeadlessUi.ClickAsync(ui.Window, save);
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window),
            t => t.Text == Tr.R(Lang.View.PlaylistEditorErrorRequired));
        Assert.True(form.IsEffectivelyVisible);
        Assert.Empty(ui.Library.Database.GetPlaylists());

        // 合法名保存:建单、收起
        await HeadlessUi.ClickAsync(ui.Window, input);
        await HeadlessUi.TypeIntoAsync(ui.Window, input, "深夜开车");
        await HeadlessUi.ClickAsync(ui.Window, save);
        await HeadlessUi.WaitUntilAsync(() => ui.Library.Database.GetPlaylists().Any());

        Assert.Equal("深夜开车", ui.Library.Database.GetPlaylists()[0].Name);
        Assert.False(form.IsEffectivelyVisible); // 表单收起
        await HeadlessUi.WaitUntilAsync(() => HeadlessUi.Visible<TextBlock>(ui.Window)
            .Any(t => t.Text == "深夜开车")); // 墙上出卡(卡名文字块)
    });

    private static ArcButton? ArcButtonWithText(MusicUiWindow ui, string text) =>
        ui.Window.GetVisualDescendants().OfType<ArcButton>()
            .FirstOrDefault(b => b.IsEffectivelyVisible && HeadlessUi.TextOf(b) == text);
}
