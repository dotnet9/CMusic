using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Radio;

/// <summary>电台页分组:选中站点源后出现分组芯片,点组过滤站点墙,标题三态(全部 / 源名 / 源名 · 分组)。</summary>
public sealed class MusicRadioGroupFilterTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly long _sourceId;

    public MusicRadioGroupFilterTests()
    {
        var source = _lib.Database.AddSource("iptv-org", "http://iptv.example/music.m3u");
        _sourceId = source.Id;
        _lib.Database.UpsertStations(
        [
            ("台A1", "http://a1/stream", "Music", source.Id),
            ("台A2", "http://a2/stream", "Music", source.Id),
            ("台B1", "http://b1/stream", "Religious", source.Id),
        ]);
        _lib.Page.Category = MusicPageState.Radio; // 与真实使用一致:电台页已装载
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void OpenSourceGroup_FiltersTheWall()
    {
        _lib.Radio.OpenSourceGroup(_sourceId, "Music");

        Assert.Equal("iptv-org", _lib.Radio.Scope.SelectedSource?.Source.Name);
        Assert.Equal("Music", _lib.Radio.Scope.GroupFilter);
        Assert.Equal(2, _lib.Radio.Stations.Count);
        Assert.All(_lib.Radio.Stations, st => Assert.Equal("Music", st.Group));
        Assert.Equal("iptv-org · Music", _lib.Radio.Scope.Title);
    }

    [Fact]
    public void OpenSourceById_ClearsGroupFilter()
    {
        _lib.Radio.OpenSourceGroup(_sourceId, "Music");

        _lib.Radio.OpenSourceById(_sourceId); // 点源本身(不带组):组过滤清除

        Assert.Null(_lib.Radio.Scope.GroupFilter);
        Assert.Equal(3, _lib.Radio.Stations.Count);
    }

    [Fact]
    public async Task ClearSourceSelection_ResetsGroupAndShowsAll()
    {
        _lib.Radio.OpenSourceGroup(_sourceId, "Music");

        await _lib.Radio.ClearSourceSelectionAsync();

        Assert.Null(_lib.Radio.Scope.SelectedSource);
        Assert.Null(_lib.Radio.Scope.GroupFilter);
        Assert.Equal(3, _lib.Radio.Stations.Count);
        Assert.Equal("Localization.CMusic_Music.Sidebar.AllStations", _lib.Radio.Scope.Title);
    }

    [Fact]
    public void CrossPageNavigation_BySourceGroup_LandsOnRadio()
    {
        _lib.Page.Category = MusicPageState.Library;

        _lib.Module.OpenSource(_sourceId);
        _lib.Radio.OpenSourceGroup(_sourceId, "Religious");

        Assert.Equal(MusicPageState.Radio, _lib.Page.Category);
        Assert.Equal("iptv-org", _lib.Radio.Scope.SelectedSource?.Source.Name);
        Assert.Single(_lib.Radio.Stations);
        Assert.Equal("Religious", _lib.Radio.Scope.GroupFilter);
    }

    [Fact]
    public async Task GroupChips_PopulateOnSourceSelected_AndFilter()
    {
        _lib.Radio.OpenSourceById(_sourceId);

        Assert.True(_lib.Radio.Scope.GroupChips.HasChips);
        var chips = _lib.Radio.Scope.GroupChips.Chips.Select(c => c.Key).ToList();
        Assert.Equal("all", chips[0]);
        Assert.Contains("Music", chips);
        Assert.Contains("Religious", chips);

        await _lib.Radio.ApplyGroupFilterCommand.ExecuteAsync("Religious");
        Assert.Equal("Religious", _lib.Radio.Scope.GroupFilter);
        Assert.Single(_lib.Radio.Stations);
        Assert.True(_lib.Radio.Scope.GroupChips.Chips.Single(c => c.Key == "Religious").IsCurrent);
        Assert.Contains("Religious", _lib.Radio.Scope.Title);

        await _lib.Radio.ApplyGroupFilterCommand.ExecuteAsync("all");
        Assert.Null(_lib.Radio.Scope.GroupFilter);
        Assert.Equal(3, _lib.Radio.Stations.Count);
        Assert.True(_lib.Radio.Scope.GroupChips.Chips.Single(c => c.Key == "all").IsCurrent);
    }

    [Fact]
    public void GroupChips_HiddenForAllStations_AndForSearchKindSources()
    {
        Assert.False(_lib.Radio.Scope.GroupChips.HasChips);
        Assert.Empty(_lib.Radio.Scope.GroupChips.Chips);

        var gd = _lib.Database.AddSource("GD", "http://gd.example/api.php", "gdmusic");
        _lib.Page.Category = MusicPageState.Library;
        _lib.Module.OpenSource(gd.Id);

        Assert.Equal(MusicPageState.Search, _lib.Page.Category);
        Assert.False(_lib.Radio.Scope.GroupChips.HasChips);
    }
}
