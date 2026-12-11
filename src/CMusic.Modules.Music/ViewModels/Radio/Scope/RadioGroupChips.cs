using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio.Scope;

/// <summary>分组芯片行:选中站点源后出现(「全部」+ 该源分组);点组过滤站点墙。没选源就没有这一行。</summary>
public sealed partial class RadioGroupChips : ObservableObject
{
    public ObservableCollection<CategoryChipViewModel> Chips { get; } = [];

    [ObservableProperty]
    public partial bool HasChips { get; private set; }

    /// <summary>选中源变化后重装(该源分组按站点数降序),并同步选中态。</summary>
    public void Rebuild(long? sourceId, IReadOnlyList<StationGroup> groups, ICommand applyCommand, string? groupKey)
    {
        Chips.Clear();
        if (sourceId is not null)
        {
            Chips.Add(new CategoryChipViewModel(RadioScope.AllKey, Tr.R(Lang.Category.All)) { Command = applyCommand });
            foreach (var group in groups)
            {
                Chips.Add(new CategoryChipViewModel(group.Key, LabelOf(group.Key)) { Command = applyCommand });
            }
        }

        SyncSelection(groupKey);
        HasChips = Chips.Count > 0;
    }

    public void SyncSelection(string? groupKey)
    {
        foreach (var chip in Chips)
        {
            chip.IsCurrent = chip.Key == RadioScope.AllKey
                ? groupKey is null
                : chip.Key == groupKey;
        }
    }

    /// <summary>「未分组」键走资源翻译,其余组名原样(键稳定与显示解耦)。</summary>
    private static string LabelOf(string key) =>
        key == StationWall.UngroupedKey ? Tr.R(Lang.Category.Ungrouped) : key;
}
