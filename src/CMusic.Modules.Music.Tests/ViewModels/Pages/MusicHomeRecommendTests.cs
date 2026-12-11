using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CodeWF.Toolkit.EventBus;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>
/// 首页在线推荐(用户拍板:方案 A + 本地精选不足时从 GD 曲库源获取推荐信息):
/// 空库拉默认推荐歌手的歌曲(曲库源=默认 QQ 音乐)、整列入队该卡起播、本地足够不拉、失败回落空态提示。
/// </summary>
public sealed class MusicHomeRecommendTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicHomeRecommendTests() { } // 空库:正是用户场景

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task EmptyLibrary_FillsOnlineRecs_FromTheDefaultGdSource()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);

        _lib.Module.Home.Load(MusicPageState.Home); // 显式装载(默认分类即 Home,赋值不会触发变更)
        await Polling.WaitUntilAsync(() => _lib.Module.Home.OnlineRecs.Count == 2); // 假源回两首推荐

        var searchPath = Assert.Single(stub.Paths, p => p.Contains("types=search"));
        Assert.Contains("source=netease", searchPath); // 曲库源首装默认网易云(M165-1:记忆为空回落目录默认)
        Assert.False(_lib.Module.Home.ShowRecsEmpty);
    }

    [Fact]
    public async Task ClickRec_EnqueuesTheWholeList_AndStartsAtThatCard()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Module.Home.Load(MusicPageState.Home);
        await Polling.WaitUntilAsync(() => _lib.Module.Home.OnlineRecs.Count == 2);

        MusicPlayRequestedEvent? played = null;
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(e => played = e);

        var rec = _lib.Module.Home.OnlineRecs[1];
        rec.PlayCommand.Execute(null);

        Assert.NotNull(played);
        Assert.Equal(2, played!.Items.Count); // 整列在线推荐入队
        Assert.Equal(1, played.StartIndex); // 从点中的卡起播
        Assert.Equal(NowPlayingKinds.Online, played.Items[1].Kind);
    }

    [Fact]
    public async Task LocalAlbumsSufficient_DoesNotFetchOnline()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Database.UpsertTracks(
        [
            TrackSeed.Create("a.mp3", "歌A", "歌手一", "专辑一"),
            TrackSeed.Create("b.mp3", "歌B", "歌手一", "专辑一"),
            TrackSeed.Create("c.mp3", "歌C", "歌手二", "专辑二"),
            TrackSeed.Create("d.mp3", "歌D", "歌手二", "专辑三"),
            TrackSeed.Create("e.mp3", "歌E", "歌手三", "专辑四"),
            TrackSeed.Create("f.mp3", "歌F", "歌手三", "专辑五"),
        ]);

        _lib.Module.Home.Load(MusicPageState.Home);
        await Polling.WaitUntilAsync(() => _lib.Module.Home.Albums.Count >= 5);

        Assert.Equal(0, stub.Requests); // 本地精选足够:不打 GD
        Assert.Empty(_lib.Module.Home.OnlineRecs);
        Assert.False(_lib.Module.Home.ShowRecsEmpty);
    }

    [Fact]
    public async Task NoGdSource_ShowsTheEmptyHint()
    {
        _lib.Module.Home.Load(MusicPageState.Home);
        await Polling.WaitUntilAsync(() => _lib.Module.Home.ShowRecsEmpty);

        Assert.Empty(_lib.Module.Home.OnlineRecs);
        Assert.True(_lib.Module.Home.IsEmpty); // 空库 + 无源:方案 A 空态提示行
    }

    [Fact]
    public async Task UnreachableGdSource_FallsBackToTheEmptyHint()
    {
        _lib.Database.AddSource("GD", "http://127.0.0.1:9/", "gdmusic"); // 不可达

        _lib.Module.Home.Load(MusicPageState.Home);
        await Polling.WaitUntilAsync(() => _lib.Module.Home.ShowRecsEmpty);

        Assert.Empty(_lib.Module.Home.OnlineRecs); // 在线失败:静默回落方案 A 空态
        Assert.False(_lib.Module.Home.FetchingRecs);
    }
}
