using CMusic.Modules.Music.Domain.Events;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Radio;

/// <summary>在线电台页:站点墙范围(全部/某源/分组)、源芯片同步、站点收藏与起播、当前台高亮。</summary>
public sealed class MusicRadioViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicRadioViewModelTests() => _lib.SeedTwoStationSources();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void EnterPage_ShowsAllStations_WithSourceChips()
    {
        _lib.Page.Category = MusicPageState.Radio;

        Assert.True(_lib.Page.ShowRadio);
        Assert.Equal(3, _lib.Radio.Stations.Count); // 未选源:全部站点
        Assert.Equal(["all", "1", "2"], _lib.Radio.Scope.SourceChips.Chips.Select(c => c.Key).ToList());
        Assert.True(_lib.Radio.Scope.SourceChips.Chips.Single(c => c.Key == "all").IsCurrent);
        Assert.False(_lib.Radio.Scope.GroupChips.HasChips);
    }

    [Fact]
    public void SelectSource_FiltersStationsAndHighlights()
    {
        _lib.Page.Category = MusicPageState.Radio;
        var rowA = _lib.SourceList.StationRows.Single(s => s.Source.Name == "源A");
        var rowB = _lib.SourceList.StationRows.Single(s => s.Source.Name == "源B");

        _lib.Radio.SelectSourceRowCommand.Execute(rowA);

        Assert.Equal("源A", _lib.Radio.Scope.SelectedSource?.Source.Name);
        Assert.Equal(2, _lib.Radio.Stations.Count); // 只剩源A的站点
        Assert.All(_lib.Radio.Stations, s => Assert.Equal("源A", s.SourceName));
        Assert.True(rowA.IsSelected);
        Assert.False(rowB.IsSelected);
        Assert.Equal("源A", _lib.Radio.Scope.Title);
    }

    [Fact]
    public async Task SourceChips_StayInSyncWithSelectedSource()
    {
        _lib.Page.Category = MusicPageState.Radio;
        var rowA = _lib.SourceList.StationRows.Single(s => s.Source.Name == "源A");

        _lib.Radio.SelectSourceChipCommand.Execute(rowA.Source.Id.ToString());

        Assert.Equal("源A", _lib.Radio.Scope.SelectedSource?.Source.Name);
        Assert.True(_lib.Radio.Scope.SourceChips.Chips.Single(c => c.Name == "源A").IsCurrent);
        Assert.False(_lib.Radio.Scope.SourceChips.Chips.Single(c => c.Key == "all").IsCurrent);

        _lib.Radio.SelectSourceChipCommand.Execute("all");
        await Polling.WaitUntilAsync(() => _lib.Radio.Stations.Count == 3, 1000);

        Assert.Null(_lib.Radio.Scope.SelectedSource);
        Assert.True(_lib.Radio.Scope.SourceChips.Chips.Single(c => c.Key == "all").IsCurrent);
        Assert.Equal(3, _lib.Radio.Stations.Count);
    }

    [Fact]
    public void SelectSearchKindSource_RequestsSearchPageInstead()
    {
        _lib.Page.Category = MusicPageState.Radio;
        var gd = _lib.Database.AddSource("GD", "http://gd.example/api.php", "gdmusic");
        _lib.Radio.ReloadAsync().GetAwaiter().GetResult();
        var row = _lib.SourceList.Rows.Single(s => s.Source.Id == gd.Id);

        _lib.Radio.SelectSourceRowCommand.Execute(row);

        Assert.Equal(MusicPageState.Search, _lib.Page.Category);
        Assert.Null(_lib.Radio.Scope.SelectedSource);
    }

    [Fact]
    public void RemoveSelectedSource_FallsBackToAllStations()
    {
        _lib.Page.Category = MusicPageState.Radio;
        var rowB = _lib.SourceList.StationRows.Single(s => s.Source.Name == "源B");
        _lib.Radio.SelectSourceRowCommand.Execute(rowB);

        _lib.SourceList.Remove(rowB.Source.Id);

        Assert.Null(_lib.Radio.Scope.SelectedSource);
        Assert.Equal(2, _lib.Radio.Stations.Count); // 回落全部(源A两条)
        Assert.Single(_lib.Database.GetSources());
    }

    [Fact]
    public async Task StationPlay_EnqueuesLiveItem_AndFavoritePersists()
    {
        _lib.Page.Category = MusicPageState.Radio;
        var station = _lib.Radio.Stations[0];
        var favoriteEvents = new List<StationFavoriteChangedEvent>();
        void CaptureFavorite(StationFavoriteChangedEvent e) => favoriteEvents.Add(e);
        _lib.Bus.Subscribe<StationFavoriteChangedEvent>(CaptureFavorite);

        station.ToggleFavoriteCommand.Execute(null);

        _lib.Bus.Unsubscribe<StationFavoriteChangedEvent>(CaptureFavorite);
        Assert.Equal(station.Name, Assert.Single(_lib.Database.GetFavoriteStations()).Name);
        Assert.Equal("♥", station.FavoriteGlyph);
        var changed = Assert.Single(favoriteEvents); // 宿主据此重建侧栏「收藏电台」分区
        Assert.Equal((station.Station.Id, true), (changed.StationId, changed.Favorite));

        _lib.Radio.PlayStationById(station.Station.Id);
        await Polling.WaitUntilAsync(() => station.IsCurrent); // 起播完成后的换歌事件点亮当前台

        var item = Assert.Single(_lib.NowPlaying.Queue).Item;
        Assert.Equal(NowPlayingKinds.Station, item.Kind);
        Assert.Equal(station.Station.Url, item.PlayTarget);
        Assert.True(station.IsCurrent);
    }

    [Fact]
    public void StationFilter_FiltersByNameAndGroup()
    {
        _lib.Page.Category = MusicPageState.Radio;

        _lib.Radio.StationFilter = "pop";
        Assert.Equal("Pop FM", Assert.Single(_lib.Radio.Stations).Name);

        _lib.Radio.StationFilter = string.Empty;
        Assert.Equal(3, _lib.Radio.Stations.Count);
    }
}
