using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio.Scope;

/// <summary>源芯片行(全部来源 + 各站点源):电台页的换源入口;选中态与「我的电台源」行的高亮同步。</summary>
public sealed class RadioSourceChips
{
    public ObservableCollection<CategoryChipViewModel> Chips { get; } = [];

    /// <summary>重装芯片行(站点源行可能刚被源清单重建替换),并同步选中态。</summary>
    public void Rebuild(IReadOnlyList<MusicSourceRowViewModel> rows, ICommand selectCommand, long? selectedSourceId)
    {
        Chips.Clear();
        Chips.Add(new CategoryChipViewModel(RadioScope.AllKey, Tr.R(Lang.Sidebar.AllStations)) { Command = selectCommand });
        foreach (var row in rows)
        {
            Chips.Add(new CategoryChipViewModel(row.Source.Id.ToString(), row.Source.Name) { Command = selectCommand });
        }

        SyncSelection(selectedSourceId);
    }

    public void SyncSelection(long? selectedSourceId)
    {
        var id = selectedSourceId?.ToString();
        foreach (var chip in Chips)
        {
            chip.IsCurrent = chip.Key == RadioScope.AllKey ? id is null : chip.Key == id;
        }
    }
}
