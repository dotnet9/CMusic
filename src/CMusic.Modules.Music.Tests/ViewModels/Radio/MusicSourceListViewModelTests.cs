using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Radio;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Radio;

/// <summary>音乐源清单:加源校验、拉取失败态、删源、源行说明与状态;变更经总线通知门面与宿主。设置页的添加表单另见 SourceAddFormTests。</summary>
public sealed class MusicSourceListViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly List<MusicSourcesChangedEvent> _changes = [];

    public MusicSourceListViewModelTests() => _lib.Bus.Subscribe<MusicSourcesChangedEvent>(Capture);

    public void Dispose()
    {
        _lib.Bus.Unsubscribe<MusicSourcesChangedEvent>(Capture);
        _lib.Dispose();
    }

    private void Capture(MusicSourcesChangedEvent e) => _changes.Add(e);

    [Fact]
    public async Task AddSource_InvalidUrl_ReportsAndKeepsTableEmpty()
    {
        _lib.SourceList.NewSourceUrl = "not a url";

        await _lib.SourceList.AddSourceAsync(null);

        Assert.Contains("SourceUrlInvalid", _lib.Module.StatusLine);
        Assert.Empty(_lib.Database.GetSources());
        Assert.False(_lib.SourceList.HasAny);
    }

    [Fact]
    public async Task AddSource_EmptyUrl_ReportsRequired()
    {
        await _lib.SourceList.AddSourceAsync(null);

        Assert.Contains("SourceUrlRequired", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task AddSource_SearchKind_NoStationPull_CountedAsAdded()
    {
        _lib.SourceList.NewSourceName = "自建API";
        _lib.SourceList.NewSourceUrl = "http://127.0.0.1:9"; // 不可达;搜歌源不拉站点,仍算添加成功

        await _lib.SourceList.AddSourceAsync("musicapi");

        var source = Assert.Single(_lib.Database.GetSources());
        Assert.Equal("musicapi", source.Kind);
        Assert.Contains("SourceAddedFormat", _lib.Module.StatusLine);
        Assert.True(_lib.SourceList.HasAny);
        Assert.Single(_changes); // 宿主据此重建侧栏
        Assert.Equal(string.Empty, _lib.SourceList.NewSourceUrl); // 表单清空
    }

    [Fact]
    public async Task AddSource_UnreachableStationUrl_PullFailedStatus()
    {
        _lib.SourceList.NewSourceName = "坏源";
        _lib.SourceList.NewSourceUrl = "http://127.0.0.1:9/broken.m3u";

        await _lib.SourceList.AddSourceAsync(null); // m3u:连接拒绝走拉取失败分支

        Assert.Single(_lib.Database.GetSources());
        Assert.Contains("SourceAddedPullFailedFormat", _lib.Module.StatusLine);
        Assert.Equal(MusicSourceStatus.Failed, _lib.SourceList.StatusOf(_lib.Database.GetSources()[0].Id));
    }

    [Fact]
    public async Task AddOnlineSourceAsync_TakesNameFromHost()
    {
        await _lib.SourceList.AddOnlineSourceAsync("http://127.0.0.1:9/list.m3u");

        Assert.Equal("127.0.0.1", Assert.Single(_lib.Database.GetSources()).Name);
    }

    [Fact]
    public void Remove_DropsSource_AndNotifies()
    {
        var source = _lib.Database.AddSource("源", "http://x.example/list.m3u");
        _lib.SourceList.ReloadRows();

        _lib.SourceList.Remove(source.Id);

        Assert.Empty(_lib.Database.GetSources());
        Assert.Single(_changes);
        Assert.StartsWith("Localization.CMusic_Music.Status.SourceRemovedFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task RowRemove_Confirmed_DropsSourceThroughTheSamePath()
    {
        // 源行「×」(原型 .source-remove):确认通过后走 Remove 同一删除链路(站点随删 + toast + 总线)。
        var source = _lib.Database.AddSource("源", "http://x.example/list.m3u");
        _lib.SourceList.ReloadRows();
        var row = _lib.SourceList.StationRows.Single(r => r.Source.Id == source.Id);
        var asked = new List<string>();
        _lib.SourceList.ConfirmRemove = name => { asked.Add(name); return Task.FromResult(true); };

        await row.RemoveCommand.ExecuteAsync(null);

        Assert.Equal(["源"], asked);
        Assert.Empty(_lib.Database.GetSources());
        Assert.Single(_changes);
        Assert.StartsWith("Localization.CMusic_Music.Status.SourceRemovedFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task RowRemove_Declined_KeepsSource()
    {
        var source = _lib.Database.AddSource("源", "http://x.example/list.m3u");
        _lib.SourceList.ReloadRows();
        var row = _lib.SourceList.StationRows.Single(r => r.Source.Id == source.Id);
        _lib.SourceList.ConfirmRemove = _ => Task.FromResult(false);

        await row.RemoveCommand.ExecuteAsync(null);

        Assert.Single(_lib.Database.GetSources());
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task RowRemove_WithoutConfirmInjection_RemovesDirectly()
    {
        // 无头/纯单测态不注入确认 = 直接删(行为与旧移除通路一致)。
        var source = _lib.Database.AddSource("源", "http://x.example/list.m3u");
        _lib.SourceList.ReloadRows();
        var row = _lib.SourceList.StationRows.Single(r => r.Source.Id == source.Id);

        await row.RemoveCommand.ExecuteAsync(null);

        Assert.Empty(_lib.Database.GetSources());
        Assert.Single(_changes);
    }

    [Fact]
    public void HasSource_MatchesKindAndUrlOnly()
    {
        _lib.Database.AddSource("GD", "http://gd.example/api.php", "gdmusic");

        Assert.True(_lib.SourceList.HasSource("gdmusic", "http://gd.example/api.php"));
        Assert.True(_lib.SourceList.HasSource("GDMUSIC", "http://gd.example/api.php"));
        Assert.False(_lib.SourceList.HasSource("m3u", "http://gd.example/api.php"));
        Assert.False(_lib.SourceList.HasSource("gdmusic", "http://other.example/api.php"));
    }

    [Fact]
    public void ReloadRows_SplitsStationAndSearchRows_WithStationCounts()
    {
        _lib.SeedTwoStationSources();
        _lib.Database.AddSource("GD", "http://gd.example/api.php", "gdmusic");

        _lib.SourceList.ReloadRows();

        Assert.Equal(3, _lib.SourceList.Rows.Count);
        Assert.Equal(2, _lib.SourceList.StationRows.Count);
        Assert.Equal(2, _lib.SourceList.StationRows.Single(r => r.Source.Name == "源A").StationCount);
        Assert.True(_lib.SourceList.Rows.Single(r => r.Source.Name == "GD").IsSearchKind);
        Assert.Contains("Localization.CMusic_Music.Sidebar.SourceStationsFormat",
            _lib.SourceList.StationRows.Single(r => r.Source.Name == "源A").Description);
    }

    [Theory]
    [InlineData("radio-browser", "KindRadioBrowser")]
    [InlineData("gdmusic", "KindGdMusic")]
    [InlineData("musicapi", "KindMusicApi")]
    [InlineData("m3u", "KindM3u")]
    [InlineData("future-kind", "KindM3u")]
    public void SourceRow_KindLabel_MapsByKind(string kind, string key)
    {
        var row = new MusicSourceRowViewModel(new MusicSource(1, "源", "http://x", 0, kind));

        Assert.Equal("Localization.CMusic_Music.Sidebar." + key, row.KindLabel);
    }

    [Theory]
    [InlineData("radio-browser", "SourceCategoryRadio", "SourceNoteRadioBrowser", true)]
    [InlineData("m3u", "SourceCategoryRadio", "SourceNoteM3u", true)]
    [InlineData("gdmusic", "SourceCategorySearch", "SourceNoteGdMusic", false)]
    [InlineData("musicapi", "SourceCategorySearch", "SourceNoteMusicApi", false)]
    public void SourceRow_Description_IsCategoryAndNote_StationCountOnlyForRadioSources(
        string kind, string categoryKey, string noteKey, bool radioSource)
    {
        var row = new MusicSourceRowViewModel(new MusicSource(1, "源", "http://x", 0, kind), stationCount: 7);

        var parts = row.Description.Split(" · ");

        Assert.Equal("Localization.CMusic_Music.Sidebar." + categoryKey, parts[0]);
        Assert.Equal("Localization.CMusic_Music.Sidebar." + noteKey, parts[1]);
        // 站点数跟在类型后面:格式串只占站点数一个位(存量 bug 曾把类型名也塞进去,数字显示不出来);
        // 数字本身在界面自动化里验(那里 i18n 已初始化),这里没注册语言插件,格式串回退成键名
        Assert.Equal(radioSource, parts.Length == 3);
        if (radioSource)
        {
            Assert.StartsWith("Localization.CMusic_Music.Sidebar.SourceStationsFormat", parts[2]);
        }
    }

    [Fact]
    public void SourceRow_Status_OnlineShowsConnected_FailedShowsRepullAndTheReason()
    {
        var row = new MusicSourceRowViewModel(new MusicSource(1, "源", "http://x", 0, "m3u"), stationCount: 2);

        Assert.False(row.IsOnline); // 没探测过:灰点、不出字、不出键
        Assert.False(row.ShowRepull);
        Assert.Equal(string.Empty, row.StatusText);
        Assert.DoesNotContain("SourceFailedLastPull", row.Description);

        var raised = new List<string?>();
        row.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        row.Status = MusicSourceStatus.Failed;

        Assert.False(row.IsOnline);
        Assert.True(row.ShowRepull);
        Assert.Equal(string.Empty, row.StatusText); // 失败不出状态字,原因写在说明行
        Assert.EndsWith("Localization.CMusic_Music.Sidebar.SourceFailedLastPull", row.Description);
        Assert.DoesNotContain(row.Description.Split(" · "), part => part.Contains("SourceStationsFormat")); // 失败行不带站点数(原型)
        Assert.Contains(nameof(row.Description), raised);
        Assert.Contains(nameof(row.ShowRepull), raised);

        row.Status = MusicSourceStatus.Online;

        Assert.True(row.IsOnline);
        Assert.False(row.ShowRepull);
        Assert.Equal("Localization.CMusic_Music.Sidebar.SourceConnected", row.StatusText);
        Assert.DoesNotContain("SourceFailedLastPull", row.Description);
    }
}
