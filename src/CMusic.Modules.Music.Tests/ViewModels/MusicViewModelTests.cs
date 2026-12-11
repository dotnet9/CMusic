using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels;

/// <summary>
/// 音乐模块门面:自己不装数据,只订阅子模块发到总线的事件做编排——
/// 起播(记播放 → 播放中心 → 状态行 + toast)、换页、插播、源直达、销毁解除订阅。
/// </summary>
public sealed class MusicViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task PlayRequest_RecordsPlay_StartsQueue_AndToasts()
    {
        _lib.SeedThreeTracks();
        var toasts = new List<string>();
        void Capture(MusicToastEvent e) => toasts.Add(e.Text);
        _lib.Bus.Subscribe((Action<MusicToastEvent>)Capture);
        _lib.Page.Category = MusicPageState.Library;

        _lib.Library.Tracks.Rows[1].PlayCommand.Execute(null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);
        _lib.Bus.Unsubscribe((Action<MusicToastEvent>)Capture);

        Assert.Equal(3, _lib.NowPlaying.Queue.Count);
        Assert.Equal("歌B", _lib.NowPlaying.CurrentItem!.Title);
        Assert.Equal(1, _lib.Database.FindTrack("b.mp3")!.PlayCount); // 起播的那一首计一次播放
        Assert.StartsWith("Localization.CMusic_Music.Status.PlayingFormat", _lib.Module.StatusLine);
        var toast = Assert.Single(toasts); // 动作反馈:toast 与状态行同步
        Assert.Equal(_lib.Module.StatusLine, toast);
    }

    [Fact]
    public void CategoryChange_CollapsesTheExpandedPlayer()
    {
        // 播放中心展开时它是盖在内容区上的一页(原型 showView 切走即失活):切分类必须收起,
        // 否则侧栏/设置返回的导航都发生在被盖住的图层里——用户看到的就是「点了没反应」。
        _lib.SeedThreeTracks();
        _lib.Page.Category = MusicPageState.Library;
        _lib.NowPlaying.IsExpanded = true;
        Assert.True(_lib.NowPlaying.IsExpanded);

        _lib.Module.Category = MusicPageState.Home;

        Assert.False(_lib.NowPlaying.IsExpanded); // 播放页收起,目标页露出
        Assert.Equal(MusicPageState.Home, _lib.Page.Category);
    }

    [Fact]
    public async Task InsertNextRequest_SlidesItemBehindCurrent()
    {
        _lib.SeedThreeTracks();
        _lib.Page.Category = MusicPageState.Library;
        _lib.Library.Tracks.Rows[0].PlayCommand.Execute(null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        var item = new NowPlayingItem("插播", Kind: NowPlayingKinds.Station, PlayTarget: "http://radio.example/live");
        _lib.Bus.Publish(new MusicInsertNextRequestedEvent(item));

        Assert.Equal(4, _lib.NowPlaying.Queue.Count);
        Assert.Same(item, _lib.NowPlaying.Queue[_lib.NowPlaying.CurrentIndex + 1].Item);
    }

    [Fact]
    public void NavigationRequest_SwitchesPage()
    {
        _lib.Home.NavigateCommand.Execute(MusicPageState.Recent);

        Assert.Equal(MusicPageState.Recent, _lib.Module.Category);
        Assert.True(_lib.Page.ShowRecent);
    }

    [Fact]
    public void StatusEvent_SetsStatusLine_AndToastsOnlyWhenNotified()
    {
        var toasts = new List<string>();
        void Capture(MusicToastEvent e) => toasts.Add(e.Text);
        _lib.Bus.Subscribe((Action<MusicToastEvent>)Capture);

        _lib.Bus.Publish(new MusicStatusEvent("装载信息", notify: false));
        _lib.Bus.Publish(new MusicStatusEvent("动作反馈"));

        _lib.Bus.Unsubscribe((Action<MusicToastEvent>)Capture);
        Assert.Equal("动作反馈", _lib.Module.StatusLine);
        var toast = Assert.Single(toasts);
        Assert.Equal("动作反馈", toast);
    }

    [Fact]
    public void Reload_LeavingDetail_ClearsHeader()
    {
        _lib.SeedThreeTracks();
        _lib.Page.Category = MusicPageState.Albums;
        _lib.Library.Cards.OpenAlbumCommand.Execute(_lib.Library.Albums[0]);
        Assert.NotEmpty(_lib.Detail.ContextTitle);

        _lib.Page.Category = MusicPageState.Home;

        Assert.Empty(_lib.Detail.ContextTitle);
        Assert.Null(_lib.Detail.ContextCoverPath);
    }

    [Fact]
    public void OpenSource_ByKind_LandsOnSearchOrRadio()
    {
        _lib.SeedTwoStationSources();
        var search = _lib.Database.AddSource("GD", "http://gd.example/api.php", "gdmusic");

        _lib.Module.OpenSource(search.Id);
        Assert.Equal(MusicPageState.Search, _lib.Page.Category);

        _lib.Module.OpenSource(_lib.Database.GetSources().First(s => s.Name == "源B").Id);
        Assert.Equal(MusicPageState.Radio, _lib.Page.Category);
        Assert.Equal("源B", _lib.Radio.Scope.SelectedSource?.Source.Name);
        Assert.Single(_lib.Radio.Stations);
    }

    [Fact]
    public void Dispose_UnsubscribesFromBus()
    {
        _lib.Module.Dispose();

        _lib.Bus.Publish(new MusicStatusEvent("没人接"));
        _lib.Bus.Publish(new MusicNavigationRequestedEvent(MusicPageState.Radio));

        Assert.NotEqual("没人接", _lib.Module.StatusLine);
        Assert.Equal(MusicPageState.Home, _lib.Page.Category);
    }
}
