using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>在线搜歌页:本地命中 + 多源在线检索、空词短路、全源失败、输入即过滤、来源范围与历史。</summary>
public sealed class MusicSearchViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicSearchViewModelTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void EnterPage_WithoutSearchSources_ShowsLocalOnlyScope()
    {
        _lib.Page.Category = MusicPageState.Search;

        Assert.True(_lib.Page.ShowSearch);
        Assert.Equal(["all", "local"], _lib.Search.Sources.Chips.Select(c => c.Key).ToList());
        Assert.Equal(10, _lib.Search.Recommend.Chips.Count);
    }

    [Fact]
    public async Task RunSearch_EmptyKeyword_ResetsToWelcome()
    {
        _lib.Page.Category = MusicPageState.Search;

        await _lib.Search.RunSearchAsync("   ");

        // 清空后回开屏态:结果清掉,默认搜首位推荐歌手(本地无命中 → 空态),不留错误与历史。
        await Polling.WaitUntilAsync(() => !_lib.Search.ShowSearchLoading, 3000);
        Assert.False(_lib.Search.ShowSearchError);
        Assert.False(_lib.Search.HasSearchResults);
        Assert.Empty(_lib.Search.History.Items);
    }

    [Fact]
    public async Task RunSearch_LocalHits_ComeFirst_AndRecordHistory()
    {
        _lib.Page.Category = MusicPageState.Search;

        await _lib.Search.RunSearchAsync("歌");

        Assert.Equal(3, _lib.Search.SearchResults.Count);
        Assert.Equal("歌A", _lib.Search.SearchResults[0].Item.Title);
        Assert.Equal(NowPlayingKinds.Local, _lib.Search.SearchResults[0].Item.Kind);
        Assert.True(_lib.Search.HasSearchResults);
        Assert.Equal("歌", Assert.Single(_lib.Service<ISearchHistory>().Recent()));
        Assert.StartsWith("Localization.CMusic_Music.Status.SearchDoneFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task RunSearch_NoHitsNoSources_StaysEmptyWithoutError()
    {
        _lib.Page.Category = MusicPageState.Search;

        await _lib.Search.RunSearchAsync("没有这首歌");

        Assert.True(_lib.Search.ShowSearchEmpty);
        Assert.False(_lib.Search.ShowSearchError);
        Assert.Empty(_lib.Service<ISearchHistory>().Recent());
    }

    [Fact]
    public async Task RunSearch_AllSourcesUnreachable_FallsIntoErrorState()
    {
        _lib.Database.AddSource("GD", "http://127.0.0.1:9/api.php", "gdmusic");
        _lib.Page.Category = MusicPageState.Search;

        await _lib.Search.RunSearchAsync("周杰伦");

        Assert.True(_lib.Search.ShowSearchError);
        Assert.NotEmpty(_lib.Search.SearchError);
        Assert.Empty(_lib.Search.SearchResults);
        Assert.StartsWith("Localization.CMusic_Music.Status.OnlineSearchFailedFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task Search503_RetriesWithinTheSameRequest_AndRecovers()
    {
        // GD 公共实例在 Cloudflare 后面,坏节点会随机吐 503(实测单发命中率不低):
        // Provider 短退避重试两次,否则搜索/解析动辄全灭(2026-12-05 用户实测在线播放全军覆没)。
        using var stub = new GdStub { FailFirst = 1 }; // 开屏搜索先吃掉一个 503
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);
        Assert.False(_lib.Search.ShowSearchError); // 开屏没被 503 打挂:重试后成功

        stub.FailFirst = 1; // 手动搜索再吃一个 503:同样应当重试恢复
        await _lib.Search.RunSearchAsync("周杰伦");

        Assert.False(_lib.Search.ShowSearchError);
        Assert.Equal(2, _lib.Search.SearchResults.Count);
        Assert.True(stub.Requests >= 4); // 开屏 2 发(503+重试)+ 手动 2 发(503+重试):确有重试而非缓存静默通过
    }

    [Fact]
    public async Task GdSource_DefaultsToMemoryOrNetease_AndRemembersSuccess()
    {
        // 曲库源(M165-1 拍板):首装默认网易云(上游已下架 tencent/kuwo/tidal),之后默认 = 上次检索成功的源(落库记忆);
        // 选中家进检索请求,换家即带词重搜且不串缓存。
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        Assert.Equal("netease", _lib.Search.GdSource); // 首装:记忆为空,回落目录默认

        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2); // 开屏默认搜首位推荐歌手
        Assert.Equal("netease", _lib.Database.GetAppKv("music.gd_source_last")); // 成功即落库

        _lib.Search.GdSource = "tencent"; // 换曲库源:框里有词(开屏词)即按新家重搜,同词不同家不串缓存
        await Polling.WaitUntilAsync(() => stub.Paths.Any(p =>
            p.Contains("types=search") && p.Contains("source=tencent")));
        Assert.Equal("周杰伦", _lib.Search.SearchQuery); // 词不变,家换了
        await Polling.WaitUntilAsync(() => _lib.Database.GetAppKv("music.gd_source_last") == "tencent"); // 成功记住新家
    }

    [Fact]
    public async Task RunSearch_SelectedGdSourceDeprecated_FallsBack_FollowsEffective_AndTellsOnce()
    {
        // 上游已下架所选曲库源(2026-12 实测:腾讯回 400「source not supported」):
        // Provider 回退网易云把结果带回来;选中静默跟随实际生效的源(下次不再打死源),
        // toast/状态行说明「已用网易云搜索」,且同一所选源只说一次,不逐词弹。
        using var stub = new GdStub { RejectSource = "tencent" };
        stub.AddSource(_lib.Database);
        _lib.Search.GdSource = "tencent";
        _lib.Page.Category = MusicPageState.Search;
        var toasts = new List<MusicToastEvent>();
        _lib.Bus.Subscribe<MusicToastEvent>(e => toasts.Add(e)); // 模块状态经总线发 toast(宿主侧收)

        await _lib.Search.RunSearchAsync("黄龄");
        await Polling.WaitUntilAsync(() => !_lib.Search.ShowSearchLoading, 5000);

        Assert.True(_lib.Search.HasSearchResults); // 回退把结果带回来,不是错误态
        Assert.False(_lib.Search.ShowSearchError);
        Assert.Equal("netease", _lib.Search.GdSource); // 选中静默跟随实际生效的源
        Assert.Equal("netease", _lib.Database.GetAppKv("music.gd_source_last")); // 成功的家落库
        Assert.Equal(1, toasts.Count(e => e.Text.StartsWith("Localization.CMusic_Music.Search.GdSourceFallbackFormat")));

        await _lib.Search.RunSearchAsync("七里香"); // 同一所选源再回退:不再重复提示
        await Polling.WaitUntilAsync(() => !_lib.Search.ShowSearchLoading, 5000);
        Assert.Equal(1, toasts.Count(e => e.Text.StartsWith("Localization.CMusic_Music.Search.GdSourceFallbackFormat")));
    }

    [Fact]
    public async Task RunSearch_SupportedGdSource_DoesNotClaimFallback()
    {
        using var stub = new GdStub(); // 上游正常:行 source 回显请求的 source,不该误报回退
        stub.AddSource(_lib.Database);
        _lib.Search.GdSource = "tencent";
        _lib.Page.Category = MusicPageState.Search;

        await _lib.Search.RunSearchAsync("周杰伦");
        await Polling.WaitUntilAsync(() => !_lib.Search.ShowSearchLoading, 5000);

        Assert.True(_lib.Search.HasSearchResults);
        Assert.Equal("tencent", _lib.Search.GdSource); // 所选源成功:选中不动
        Assert.StartsWith("Localization.CMusic_Music.Status.SearchDoneFormat", _lib.Module.StatusLine);
    }

    [Fact]
    public async Task LocalScope_DropsOnlineSources_AndSwitchingBackClearsStaleRows()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2); // 开屏默认搜首位推荐歌手
        Assert.True(stub.Requests >= 1);

        await _lib.Search.SelectSearchScopeAsync("local");
        await _lib.Search.RunSearchAsync("周杰伦");

        Assert.Empty(_lib.Search.SearchResults); // 本地曲库范围:无在线源,本地也没命中
        Assert.True(_lib.Search.Sources.Chips.Single(c => c.Key == "local").IsCurrent);
    }

    [Fact]
    public async Task RowPlay_EnqueuesWholeResultListFromClickedRow()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);

        _lib.Search.SearchResults[1].PlayCommand.Execute(null); // 点第二行
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Equal(2, _lib.NowPlaying.Queue.Count); // 整列入队
        Assert.Equal("七里香", _lib.NowPlaying.CurrentItem?.Title); // 从所点行起播
    }

    [Fact]
    public async Task ReenterSearchSource_ReloadsResultsAfterListCleared()
    {
        // 回归:侧栏重进同一搜歌源,行对象重建回指清空结果;防重装哨兵若不复位,推荐列表永远不再填充。
        using var stub = new GdStub();
        var source = stub.AddSource(_lib.Database);

        _lib.Module.OpenSource(source.Id);
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);
        _lib.Module.OpenSource(source.Id); // 重进同一源:清空后必须重新装载
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);

        Assert.Equal(2, _lib.Search.SearchResults.Count);
        Assert.True(_lib.Search.Recommend.HasChips);
        Assert.True(_lib.Search.Sources.Chips.Single(c => c.Key == source.Id.ToString()).IsCurrent);
    }

    [Fact]
    public async Task ApplySearchFilter_FiltersResultRowsWithoutSearching()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);

        _lib.Search.ApplySearchFilter("七里");

        Assert.Equal(1, _lib.Search.VisibleSearchCount);
        Assert.Equal("七里香", Assert.Single(_lib.Search.SearchResults, r => r.IsVisible).Item.Title);

        _lib.Search.ApplySearchFilter(string.Empty);
        Assert.Equal(2, _lib.Search.VisibleSearchCount);
    }

    [Fact]
    public async Task SearchAssist_VisibleOnlyWhileTheBoxIsEmpty()
    {
        // 原型 2026-12-05 设计变更:框里有词即收起搜索引导区(历史/推荐),结果成为重点;清空恢复开屏入口
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);
        Assert.True(_lib.Search.ShowSearchAssist); // 开屏自动搜推荐歌手,但框是空的:引导区照常显示

        _lib.Search.SearchBoxText = "七里";
        Assert.False(_lib.Search.ShowSearchAssist); // 输入即收起
        Assert.Equal(1, _lib.Search.VisibleSearchCount);

        _lib.Search.SearchBoxText = string.Empty;
        Assert.True(_lib.Search.ShowSearchAssist); // 清空恢复
        Assert.Equal(2, _lib.Search.VisibleSearchCount);

        var chip = _lib.Search.Recommend.Chips[0];
        chip.Command!.Execute(chip.Key); // 点推荐芯片会同步进搜索框:同样收起
        await Polling.WaitUntilAsync(() => _lib.Search.SearchQuery == chip.Key);
        Assert.False(_lib.Search.ShowSearchAssist);
    }

    [Fact]
    public async Task ClearSearchHistory_EmptiesChipsAndPort()
    {
        _lib.Page.Category = MusicPageState.Search;
        await _lib.Search.RunSearchAsync("歌");
        Assert.True(_lib.Search.History.HasItems);

        _lib.Search.ClearSearchHistoryCommand.Execute(null);

        Assert.False(_lib.Search.History.HasItems);
        Assert.Empty(_lib.Service<ISearchHistory>().Recent());
    }

    [Fact]
    public async Task PlayKeywordAsync_WithoutSources_ReportsFailure()
    {
        var message = await _lib.Search.PlayKeywordAsync("随便");

        Assert.NotEqual(string.Empty, message);
        Assert.Empty(_lib.NowPlaying.Queue);
    }

    [Fact]
    public async Task RunSearch_PartialSourceFailure_ShowsResultsWithFailureNote()
    {
        using var stub = new GdStub();
        _lib.Database.AddSource("挂掉的", "http://127.0.0.1:9/api.php", "gdmusic");
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2); // 开屏默认搜首位推荐歌手

        Assert.False(_lib.Search.ShowSearchError); // 有源应答就不落错误态
        Assert.Equal(2, _lib.Search.SearchResults.Count);
        Assert.StartsWith("Localization.CMusic_Music.Search.PartialFailureFormat", _lib.Search.SearchFailureNote);
    }

    [Fact]
    public async Task RecommendChip_HighlightsItsArtistAfterTheSearch()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);

        _lib.Search.Recommend.Chips.Single(c => c.Key == "林俊杰").Command!.Execute("林俊杰");
        await Polling.WaitUntilAsync(() => _lib.Search.Recommend.Chips.Any(c => c.IsCurrent));

        Assert.Equal("林俊杰", _lib.Search.SearchQuery);
        Assert.Equal("林俊杰", Assert.Single(_lib.Search.Recommend.Chips, c => c.IsCurrent).Key);
    }

    [Fact]
    public async Task ManualKeywordSearch_ClearsRecommendHighlight()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        _lib.Page.Category = MusicPageState.Search;
        await Polling.WaitUntilAsync(() => _lib.Search.SearchResults.Count == 2);
        Assert.Contains(_lib.Search.Recommend.Chips, c => c.IsCurrent); // 开屏默认搜的歌手高亮

        await _lib.Search.RunSearchAsync("歌");

        Assert.DoesNotContain(_lib.Search.Recommend.Chips, c => c.IsCurrent);
    }
}
