using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.ViewModels.Rows;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages.Search;

/// <summary>
/// 来源芯片行(全部来源 / 本地曲库 / 各搜歌源)与当前范围。
/// 范围是稳定键:null = 全部来源;"local" = 仅本地曲库;其余 = 搜歌源 id——原样进搜歌用例的 scope。
/// </summary>
public sealed partial class SearchScopeChips : ObservableObject
{
    /// <summary>「全部来源」芯片键(只用于芯片行;对外的范围用 null)。</summary>
    public const string AllKey = "all";

    /// <summary>「本地曲库」芯片键 = 仅本地曲库的范围键(与搜歌用例约定一致)。</summary>
    public const string LocalKey = MusicSearch.LocalScope;

    public ObservableCollection<CategoryChipViewModel> Chips { get; } = [];

    /// <summary>当前范围(null = 全部来源;"local" = 仅本地曲库;其余 = 搜歌源 id)。</summary>
    [ObservableProperty]
    public partial string? Scope { get; private set; }

    /// <summary>重建芯片行(进页 / 语言切换 / 源增删后);范围里的源被删了回落全部来源。</summary>
    public void Rebuild(IReadOnlyList<MusicSource> searchSources, ICommand selectCommand)
    {
        Chips.Clear();
        Chips.Add(new CategoryChipViewModel(AllKey, Tr.R(Lang.Sidebar.AllStations)) { Command = selectCommand });
        Chips.Add(new CategoryChipViewModel(LocalKey, Tr.R(Lang.Category.LocalLibrary)) { Command = selectCommand });
        foreach (var source in searchSources)
        {
            Chips.Add(new CategoryChipViewModel(source.Id.ToString(), source.Name) { Command = selectCommand });
        }

        if (Scope is { } scope && scope != LocalKey && Chips.All(chip => chip.Key != scope))
        {
            Scope = null;
        }

        SyncSelection();
    }

    /// <summary>换范围(芯片键:"all" / 空 = 全部来源),并同步芯片选中态。</summary>
    public void Select(string? key)
    {
        Scope = key is null or AllKey ? null : key;
        SyncSelection();
    }

    private void SyncSelection()
    {
        var current = Scope ?? AllKey;
        foreach (var chip in Chips)
        {
            chip.IsCurrent = chip.Key == current;
        }
    }
}
