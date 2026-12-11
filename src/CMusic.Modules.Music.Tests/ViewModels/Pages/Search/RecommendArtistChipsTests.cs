using CMusic.Modules.Music.ViewModels.Pages.Search;
using CommunityToolkit.Mvvm.Input;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>推荐歌手芯片行:装一次(重复调用不动),点击高亮只有所选。</summary>
public sealed class RecommendArtistChipsTests
{
    [Fact]
    public void Build_CreatesOneChipPerArtist_OnlyOnce()
    {
        var clicks = new List<string?>();
        var command = new RelayCommand<string?>(artist => clicks.Add(artist));
        var chips = new RecommendArtistChips();
        Assert.False(chips.HasChips);

        chips.Build(command);
        chips.Build(new RelayCommand<string?>(_ => { })); // 重复装载不得重装或换掉命令

        Assert.Equal<string>(RecommendArtistChips.Artists, chips.Chips.Select(c => c.Key));
        Assert.All(chips.Chips, chip => Assert.Same(command, chip.Command));
        Assert.True(chips.HasChips);
        Assert.All(chips.Chips, chip => Assert.False(chip.IsCurrent));

        chips.Chips[0].Command!.Execute(chips.Chips[0].Key);
        Assert.Equal([RecommendArtistChips.DefaultArtist], clicks);
    }

    [Fact]
    public void Select_HighlightsOnlyThatArtist()
    {
        var chips = new RecommendArtistChips();
        chips.Build(new RelayCommand<string?>(_ => { }));

        chips.Select("邓紫棋");

        Assert.Equal(["邓紫棋"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key));

        chips.Select(null); // 手工搜索词:都不高亮

        Assert.DoesNotContain(chips.Chips, c => c.IsCurrent);
    }

    [Fact]
    public void DefaultArtist_IsTheFirstRecommendation()
    {
        Assert.Equal(RecommendArtistChips.Artists[0], RecommendArtistChips.DefaultArtist);
        Assert.Equal("周杰伦", RecommendArtistChips.DefaultArtist);
    }
}
