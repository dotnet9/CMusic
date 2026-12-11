using System.Windows.Input;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.ViewModels.Radio.Scope;
using CommunityToolkit.Mvvm.Input;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Tests.ViewModels.Radio.Scope;

/// <summary>分组芯片行:只有选了源才有(「全部」在首位);「未分组」键走资源翻译,其余组名原样。</summary>
public sealed class RadioGroupChipsTests
{
    private static readonly ICommand Noop = new RelayCommand(() => { });

    [Fact]
    public void Rebuild_WithoutSource_IsEmptyAndHidden()
    {
        var chips = new RadioGroupChips();
        chips.Rebuild(1, [new("Music", 2)], Noop, null);
        Assert.True(chips.HasChips);

        chips.Rebuild(null, [new("Music", 2)], Noop, null);

        Assert.False(chips.HasChips);
        Assert.Empty(chips.Chips);
    }

    [Fact]
    public void Rebuild_PutsAllFirst_ThenGroupsInGivenOrder_WiredToTheCommand()
    {
        var clicks = new List<string?>();
        var command = new RelayCommand<string?>(key => clicks.Add(key));

        var chips = new RadioGroupChips();
        chips.Rebuild(7, [new("Music", 2), new("News", 1)], command, null);

        Assert.Equal(["all", "Music", "News"], chips.Chips.Select(c => c.Key).ToList());
        Assert.All(chips.Chips, chip => Assert.Same(command, chip.Command));
        Assert.True(chips.HasChips);
        Assert.True(chips.Chips[0].IsCurrent); // 没按组过滤:「全部」当前
        Assert.Equal(Tr.R(Lang.Category.All), chips.Chips[0].Name);

        chips.Chips[2].Command!.Execute(chips.Chips[2].Key);
        Assert.Equal(["News"], clicks);
    }

    [Fact]
    public void Rebuild_TranslatesTheUngroupedKey_KeepsOtherNames()
    {
        var chips = new RadioGroupChips();

        chips.Rebuild(7, [new(StationWall.UngroupedKey, 2), new("Music", 1)], Noop, StationWall.UngroupedKey);

        Assert.Equal([StationWall.UngroupedKey, "Music"], chips.Chips.Skip(1).Select(c => c.Key).ToList());
        Assert.Equal(Tr.R(Lang.Category.Ungrouped), chips.Chips[1].Name);
        Assert.Equal("Music", chips.Chips[2].Name);
        Assert.True(chips.Chips[1].IsCurrent); // 正按「未分组」过滤
    }

    [Fact]
    public void Rebuild_SelectedSourceWithNoGroups_StillOffersAll()
    {
        var chips = new RadioGroupChips();

        chips.Rebuild(7, [], Noop, null);

        Assert.True(chips.HasChips);
        Assert.Equal(["all"], chips.Chips.Select(c => c.Key).ToList());
    }
}
