using Avalonia.Controls;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Pages;

/// <summary>电台页的真实交互:源芯片换源、分组芯片按组过滤、过滤条逐字筛站点、点站点卡即播。</summary>
public sealed class RadioPageUiTests : MusicUiTests
{
    [Fact]
    public Task SourceChip_Click_FiltersTheWall_AndMarksItCurrent() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        var (sourceA, _) = ui.Library.SeedTwoStationSources();
        await ui.GoToAsync(MusicPageState.Radio);
        var radio = ui.Module.Radio;
        var selectSource = radio.SelectSourceChipCommand;

        Assert.Equal(
            [Tr.R(Lang.Sidebar.AllStations), "源A", "源B"],
            HeadlessUi.ChipRow(ui.Window, selectSource).Select(HeadlessUi.TextOf));
        Assert.Equal(3, StationCards(ui).Count);

        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.ChipRow(ui.Window, selectSource, "源A"));
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 2);

        Assert.Equal(sourceA.Id, radio.Scope.SelectedSourceId);
        Assert.Equal(2, StationCards(ui).Count);
        Assert.All(radio.Stations, station => Assert.Equal("源A", station.SourceName));
        Assert.True(HeadlessUi.IsCurrentChip(HeadlessUi.ChipRow(ui.Window, selectSource, "源A")));
        Assert.False(HeadlessUi.IsCurrentChip(HeadlessUi.ChipRow(ui.Window, selectSource, Tr.R(Lang.Sidebar.AllStations))));

        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.ChipRow(ui.Window, selectSource, Tr.R(Lang.Sidebar.AllStations)));
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 3);

        Assert.Null(radio.Scope.SelectedSourceId);
        Assert.True(HeadlessUi.IsCurrentChip(HeadlessUi.ChipRow(ui.Window, selectSource, Tr.R(Lang.Sidebar.AllStations))));
    });

    [Fact]
    public Task GroupChips_AppearWithTheSelectedSource_AndFilterTheWall() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        var source = ui.Library.Database.AddSource("iptv-org", "http://iptv.example/music.m3u");
        ui.Library.Database.UpsertStations(
        [
            ("台A1", "http://a1/stream", "Music", source.Id),
            ("台A2", "http://a2/stream", "Music", source.Id),
            ("台B1", "http://b1/stream", "Religious", source.Id),
        ]);
        await ui.GoToAsync(MusicPageState.Radio);
        var radio = ui.Module.Radio;

        Assert.False(radio.Scope.GroupChips.HasChips); // 没选源:分组芯片行不出
        Assert.Empty(HeadlessUi.ChipRow(ui.Window, radio.ApplyGroupFilterCommand));

        await HeadlessUi.ClickAsync(ui.Window,
            HeadlessUi.ChipRow(ui.Window, radio.SelectSourceChipCommand, source.Name));
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 3);
        var applyGroup = radio.ApplyGroupFilterCommand;

        Assert.Equal(
            [Tr.R(Lang.Category.All), "Music", "Religious"],
            HeadlessUi.ChipRow(ui.Window, applyGroup).Select(HeadlessUi.TextOf));

        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.ChipRow(ui.Window, applyGroup, "Religious"));
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 1);

        Assert.Equal("台B1", Assert.Single(radio.Stations).Name);
        Assert.True(HeadlessUi.IsCurrentChip(HeadlessUi.ChipRow(ui.Window, applyGroup, "Religious")));
        Assert.Contains(HeadlessUi.Visible<TextBlock>(ui.Window), t => t.Text == $"{source.Name} · Religious"); // 「我的电台源」旁的范围名

        await HeadlessUi.ClickAsync(ui.Window, HeadlessUi.ChipRow(ui.Window, applyGroup, Tr.R(Lang.Category.All)));
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 3);

        Assert.Null(radio.Scope.GroupFilter);
        Assert.Equal(3, StationCards(ui).Count);
    });

    [Fact]
    public Task StationFilter_TypingFiltersTheWall_Live() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        ui.Library.SeedTwoStationSources();
        await ui.GoToAsync(MusicPageState.Radio);
        var radio = ui.Module.Radio;
        var box = HeadlessUi.Visible<TextBox>(ui.Window)
            .Single(b => b.PlaceholderText == Tr.R(Lang.Radio.SearchPlaceholder));

        await HeadlessUi.TypeIntoAsync(ui.Window, box, "pop");
        await HeadlessUi.WaitUntilAsync(() => radio.Stations.Count == 1);

        Assert.Equal("Pop FM", Assert.Single(radio.Stations).Name); // 命中站名(也认分组)
        Assert.Single(StationCards(ui));
    });

    [Fact]
    public Task StationCard_Click_PlaysThatStation() => Ui(async () =>
    {
        using var ui = new MusicUiWindow();
        ui.Library.SeedTwoStationSources();
        await ui.GoToAsync(MusicPageState.Radio);
        var station = ui.Module.Radio.Stations[0].Station;

        await HeadlessUi.ClickAsync(ui.Window, StationCards(ui)[0]);
        await HeadlessUi.WaitUntilAsync(() => ui.Library.NowPlaying.Queue.Count == 1);

        var item = Assert.Single(ui.Library.NowPlaying.Queue).Item;
        Assert.Equal(NowPlayingKinds.Station, item.Kind);
        Assert.Equal(station.Url, item.PlayTarget);
    });

    private static List<Button> StationCards(MusicUiWindow ui) =>
        HeadlessUi.Visible<Button>(ui.Window).Where(b => b.Classes.Contains("stationcard")).ToList();
}
