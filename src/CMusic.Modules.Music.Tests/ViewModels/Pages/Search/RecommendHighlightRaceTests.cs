using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Pages;
using CommunityToolkit.Mvvm.Input;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>推荐歌手的高亮不被晚回的旧搜索抢走:结果有搜索纪元兜底,高亮此前没有(全解决方案并行跑时偶发失败的那个用例即此)。</summary>
public sealed class RecommendHighlightRaceTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public RecommendHighlightRaceTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task EarlierRecommendSearch_AnsweredAfterANewerKeywordSearch_DoesNotStealTheHighlight()
    {
        var search = new GatedSearch();
        using var vm = NewViewModel(search);
        vm.Recommend.Build(vm.ApplyRecommendCommand);

        var earlier = vm.ApplyRecommendCommand.ExecuteAsync(vm.Recommend.Chips[0].Key); // 先发:点推荐歌手
        var newer = vm.SearchKeywordAsync("七里香");                                  // 后发:顶栏 / 历史词搜索

        search.Answer("七里香");
        await newer;
        search.Answer(vm.Recommend.Chips[0].Key); // 先发的那次现在才回
        await earlier;

        Assert.Equal("七里香", vm.SearchQuery);
        Assert.DoesNotContain(vm.Recommend.Chips, chip => chip.IsCurrent); // 高亮没有跳回推荐歌手
    }

    private MusicSearchViewModel NewViewModel(IMusicSearch search) =>
        new(_lib.Service<MusicLibraryRoot>(), _lib.Service<IMusicLibraryActions>(), _lib.Service<ISearchHistory>(), search, _lib.Bus,
            _lib.Service<ICatalogSourceMemory>());
}
