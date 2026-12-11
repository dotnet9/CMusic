using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels.Shell;
using CodeWF.Toolkit.EventBus;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Shell;

/// <summary>
/// 标题栏居中搜索(原型 .titlebar-search/.search-pop):双档提交路由、最近 4 词(音乐=搜索历史,电台=会话内)、
/// 超 4 字截断展示、联想过滤(音乐=上次搜索结果,电台=电台卡)、点结果直接播放(走总线到播放中心)。
/// </summary>
public sealed class TitleSearchViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public TitleSearchViewModelTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    private (TitleSearchViewModel Vm, List<string> Music, List<string> Radio) Make()
    {
        var music = new List<string>();
        var radio = new List<string>();
        var vm = new TitleSearchViewModel(_lib.Search, _lib.Module.Radio, _lib.Bus,
            q => { music.Add(q); return Task.CompletedTask; }, q => radio.Add(q),
            _lib.Service<CMusic.Modules.Music.Domain.Search.IRadioSearchHistory>());
        return (vm, music, radio);
    }

    private async Task SeedStationAsync(string name, string group, string filter)
    {
        var source = _lib.Database.AddSource("测试电台源", "http://127.0.0.1:9/", "m3u");
        _lib.Database.UpsertStations([(name, "http://127.0.0.1:9/stream", group, source.Id)]);
        _lib.Module.Radio.StationFilter = filter; // 触发电台页重载
        await Polling.WaitUntilAsync(() => _lib.Module.Radio.Stations.Count > 0);
    }

    [Fact]
    public void Defaults_MusicScope_WithTenCatalogSources()
    {
        var (vm, _, _) = Make();

        Assert.Equal(TitleSearchViewModel.ScopeMusic, vm.Scope);
        Assert.False(vm.IsRadioScope);
        Assert.Equal(10, GdMusicSourceCatalog.Options.Length);
        Assert.Equal("tencent", vm.GdSourceDisplays[0].Id); // 下拉顺序仍按原型:QQ 音乐居首
        Assert.Equal("netease", GdMusicSourceCatalog.Default.Id); // 首装默认网易云(上游已下架 tencent/kuwo/tidal)
        Assert.Equal(10, vm.GdSourceDisplays.Count);
        Assert.Equal("netease", vm.SelectedGdSource?.Id); // 选中桥初值 = 目录默认(首装网易云,记忆为空)
    }

    [Fact]
    public void SelectedGdSource_SetterTranslatesToGdSourceId()
    {
        var (vm, _, _) = Make();
        var kuwo = vm.GdSourceDisplays.First(d => d.Id == "kuwo");

        vm.SelectedGdSource = kuwo; // 选别的源:桥写到 Search.GdSource(Id)
        Assert.Equal("kuwo", _lib.Search.GdSource);
        Assert.Equal(kuwo, vm.SelectedGdSource);

        vm.SelectedGdSource = kuwo; // 同值重复设:不动(不触发重搜)
        Assert.Equal("kuwo", _lib.Search.GdSource);

        vm.SelectedGdSource = null; // 清空不落库:选中桥保持现值
        Assert.Equal("kuwo", vm.SelectedGdSource?.Id);
    }

    [Fact]
    public async Task MusicSubmit_RoutesToHost_FillsTheBox_AndClosesThePopup()
    {
        var (vm, music, radio) = Make();
        vm.OpenPopup();

        await vm.SubmitAsync("Tycho");

        Assert.Equal(["Tycho"], music); // 音乐档提交路由到宿主(壳层落在线搜歌页真搜)
        Assert.Empty(radio);
        Assert.Equal("Tycho", vm.Text); // 词回填输入框
        Assert.False(vm.PopupOpen); // 提交后弹层收起
    }

    [Fact]
    public async Task RadioSubmit_SetsStationFilter_SeedsRecent_AndCapsAtFour()
    {
        var (vm, _, radio) = Make();
        vm.Scope = TitleSearchViewModel.ScopeRadio; // 电台档:提交落电台页筛选
        Assert.Empty(vm.Recent);

        await vm.SubmitAsync("Ambient");
        Assert.Equal(["Ambient"], radio); // 电台档提交路由到宿主
        Assert.Equal("Ambient", _lib.Module.Radio.StationFilter); // 站点筛选同步
        Assert.Single(vm.Recent);
        Assert.Equal("Ambient", vm.Recent[0].Keyword);

        await vm.SubmitAsync("Indie");
        await vm.SubmitAsync("Jazz");
        await vm.SubmitAsync("FIP");
        await vm.SubmitAsync("KEXP"); // 第 5 条:最旧的 Ambient 出局(原型:最近 4 个)
        Assert.Equal(4, vm.Recent.Count);
        Assert.Equal(["KEXP", "FIP", "Jazz", "Indie"], vm.Recent.Select(r => r.Keyword).ToList());
        Assert.Equal(["KEXP", "FIP", "Jazz", "Indie"], _lib.Service<CMusic.Modules.Music.Domain.Search.IRadioSearchHistory>().Recent()); // 落库镜像一致
    }

    [Fact]
    public void ScopeAndSourceSwitch_ToastOnce_Each_SameValueSilent()
    {
        // 原型:切档 toast「搜索范围:xx」、换曲库源 toast「曲库源:xx」;同值重复操作不弹。
        var (vm, _, _) = Make();
        var toasts = new List<string>();
        _lib.Bus.Subscribe<CMusic.Modules.Music.ViewModels.Events.MusicToastEvent>(e => toasts.Add(e.Text));

        vm.SetScopeCommand.Execute(TitleSearchViewModel.ScopeRadio);
        Assert.Contains(toasts, t => t.StartsWith("Localization.CMusic_Music.Search.ScopeChangedFormat"));
        var afterScope = toasts.Count;

        vm.SetScopeCommand.Execute(TitleSearchViewModel.ScopeRadio); // 同档重复:不弹
        Assert.Equal(afterScope, toasts.Count);

        var kuwo = vm.GdSourceDisplays.First(d => d.Id == "kuwo");
        vm.SelectedGdSource = kuwo; // 换源:弹「曲库源:xx」
        Assert.Contains(toasts, t => t.StartsWith("Localization.CMusic_Music.Search.CatalogSourceChangedFormat"));
        var afterSource = toasts.Count;

        vm.SelectedGdSource = kuwo; // 同源重复:不弹
        Assert.Equal(afterSource, toasts.Count);
    }

    [Fact]
    public async Task RadioRecent_PersistsAcrossViewModelInstances()
    {
        // M165-3 拍板:电台最近词与音乐最近词同库落盘,重启(重建 VM)仍在。
        var (vm, _, _) = Make();
        vm.Scope = TitleSearchViewModel.ScopeRadio;
        await vm.SubmitAsync("Ambient");
        await vm.SubmitAsync("FIP");

        var (reborn, _, _) = Make(); // 同库新 VM(模拟重启)

        reborn.Scope = TitleSearchViewModel.ScopeRadio;
        Assert.Equal(["FIP", "Ambient"], reborn.Recent.Select(r => r.Keyword).ToList()); // 上次会话的词还在
    }

    [Fact]
    public void KeywordRow_TruncatesBeyondFourChars_KeepsFullWordForToolTip()
    {
        Assert.Equal("Tych...", new TitleSearchKeywordRow("Tycho").Display);
        Assert.Equal("低苦艾", new TitleSearchKeywordRow("低苦艾").Display); // 4 字以内不截
    }

    [Fact]
    public async Task MusicRecent_ComesFromSearchHistory_CappedAtFour()
    {
        var (vm, _, _) = Make();
        await _lib.Search.RunSearchAsync("歌A");
        await _lib.Search.RunSearchAsync("歌B");
        await _lib.Search.RunSearchAsync("歌C");
        await _lib.Search.RunSearchAsync("歌"); // 命中全部(最新的词在最前)

        vm.OpenPopup();

        Assert.True(vm.PopupOpen);
        Assert.Equal(["歌", "歌C", "歌B", "歌A"], vm.Recent.Select(r => r.Keyword).ToList());
    }

    [Fact]
    public async Task KeywordClick_SubmitsByCurrentScope_AndClosesThePopup()
    {
        var (vm, music, radio) = Make();
        await _lib.Search.RunSearchAsync("歌A");
        vm.OpenPopup();

        await vm.UseKeywordCommand.ExecuteAsync(null); // 空词不动
        Assert.Empty(music);

        vm.Text = "歌A";
        await vm.UseKeywordCommand.ExecuteAsync("歌A");
        Assert.Equal(["歌A"], music); // 音乐档:提交路由到宿主
        Assert.False(vm.PopupOpen); // 提交后弹层收起

        vm.Scope = TitleSearchViewModel.ScopeRadio;
        vm.Text = "Jazz";
        await vm.UseKeywordCommand.ExecuteAsync("Jazz");
        Assert.Equal(["Jazz"], radio); // 电台档:提交路由到宿主
    }

    [Fact]
    public async Task MusicSuggestions_LiveSearch_AndPlayEnqueuesTheSuggestionList()
    {
        // M165-2 拍板:音乐档输入即联想 = 防抖后真检索所选曲库源(不再只过滤上次结果);
        // 点行 = 整联想列入队、该行起播(与结果页点行同一语义)。
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        var (vm, music, _) = Make();
        MusicPlayRequestedEvent? played = null;
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(e => played = e);

        vm.OpenPopup();
        vm.Text = "黄龄";

        await Polling.WaitUntilAsync(() => vm.Suggestions.Count > 0, 5000);
        var row = Assert.IsType<SearchResultRowViewModel>(vm.Suggestions[0]);
        Assert.Equal("晴天", row.Title); // 假源的搜索应答

        vm.PlaySuggestionCommand.Execute(row);
        Assert.False(vm.PopupOpen); // 点结果弹层收起
        Assert.NotNull(played);
        Assert.Equal(2, played!.Items.Count); // 整联想列入队
        Assert.Equal(0, played.StartIndex); // 从点中的行起播
        Assert.Empty(music); // 点结果不是提交
    }

    [Fact]
    public async Task TypingFast_SupersedesTheEarlierSuggest()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        var (vm, _, _) = Make();
        vm.OpenPopup();

        vm.Text = "黄龄";
        vm.Text = "周杰伦"; // 防抖窗内连打:前一次作废,只发最终词

        await Polling.WaitUntilAsync(() => vm.Suggestions.Count > 0, 5000);
        var searchPath = Assert.Single(stub.Paths, p => p.Contains("types=search"));
        Assert.Contains("周杰伦", Uri.UnescapeDataString(searchPath));
    }

    [Fact]
    public async Task OpenPopup_AfterClosedInputDebounce_RunsSuggestionForCurrentText()
    {
        // 关键词在弹层关闭时已输入,防抖窗口也已结束;重新打开必须为当前词补发联想检索。
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);
        var (vm, _, _) = Make();
        vm.Text = "黄龄";
        await Task.Delay(TitleSearchDebounceWait()); // 确保关闭期间的防抖任务已经退出

        vm.OpenPopup();

        await Polling.WaitUntilAsync(() => vm.Suggestions.Count == 2, 5000);
        Assert.Contains(stub.Paths, p => p.Contains("types=search")
            && Uri.UnescapeDataString(p).Contains("黄龄", StringComparison.Ordinal));
        Assert.Equal("晴天", Assert.IsType<SearchResultRowViewModel>(vm.Suggestions[0]).Title);
    }

    private static int TitleSearchDebounceWait() => 500;

    [Fact]
    public async Task RadioSuggestions_FilterStations_AndPlaySuggestionPublishesPlay()
    {
        await SeedStationAsync("Paradise FM", "Eclectic", "Paradise");
        var (vm, _, _) = Make();
        MusicPlayRequestedEvent? played = null;
        _lib.Bus.Subscribe<MusicPlayRequestedEvent>(e => played = e);
        vm.Scope = TitleSearchViewModel.ScopeRadio;
        vm.OpenPopup();
        vm.Text = "Paradise";

        var row = Assert.IsType<MusicStationRowViewModel>(Assert.Single(vm.Suggestions));
        Assert.Equal("Paradise FM", row.Name);

        vm.PlaySuggestionCommand.Execute(row); // 点电台联想 = 直接开播(与电台页点卡同一事件)
        Assert.False(vm.PopupOpen);
        Assert.NotNull(played);
        Assert.Equal("Paradise FM", played!.Items.Single().Title);
        Assert.Equal(NowPlayingKinds.Station, played.Items.Single().Kind);
    }

    [Fact]
    public async Task OpenPopup_WithWordButNoSuggestionSource_ShowsNoMatchAfterSuggestReturns()
    {
        var (vm, _, _) = Make(); // 没有登记任何搜歌源:联想应答为空
        vm.Text = "随便什么词";
        Assert.False(vm.ShowNoSuggestion); // 关着不算

        vm.OpenPopup();
        await Polling.WaitUntilAsync(() => vm.ShowNoSuggestion, 5000); // 防抖 + 空应答后落空态一句
        Assert.False(vm.HasSuggestions);
        Assert.Empty(vm.Recent); // 还没搜过:最近词区为空
    }

    [Fact]
    public async Task ScopeSwitch_RetargetsRecentWords_FromHistoryToRadioRecent()
    {
        await _lib.Search.RunSearchAsync("歌A");
        var (vm, _, radio) = Make();
        vm.OpenPopup();
        Assert.Equal(["歌A"], vm.Recent.Select(r => r.Keyword).ToList()); // 音乐档:来自搜索历史

        vm.Scope = TitleSearchViewModel.ScopeRadio; // 切电台档:最近词换成会话内的电台词
        Assert.Empty(vm.Recent);
        Assert.True(vm.IsRadioScope);

        await vm.SubmitAsync("Jazz");
        Assert.Equal(["Jazz"], radio);
        vm.Scope = TitleSearchViewModel.ScopeMusic; // 切回:音乐档最近词还在
        Assert.Equal(["歌A"], vm.Recent.Select(r => r.Keyword).ToList());
    }
}
