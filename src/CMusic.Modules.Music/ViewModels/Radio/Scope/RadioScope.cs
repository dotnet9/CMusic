using System.Windows.Input;
using CMusic.Modules.Music.Domain.Radio;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio.Scope;

/// <summary>
/// 电台页的浏览范围:选中的站点源(空 = 全部来源聚合)+ 分组过滤,连同源芯片行与分组芯片行。
/// 不变量:换源默认看全部(组过滤清零);芯片与「我的电台源」行的高亮始终跟着当前范围。
/// </summary>
public sealed partial class RadioScope : ObservableObject
{
    /// <summary>「全部来源」芯片键(源芯片行与分组芯片行的「全部」共用)。</summary>
    public const string AllKey = "all";

    private IReadOnlyList<MusicSourceRowViewModel> _rows = [];

    public RadioSourceChips SourceChips { get; } = new();

    public RadioGroupChips GroupChips { get; } = new();

    /// <summary>当前选中的站点源行(空 = 全部来源聚合)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial MusicSourceRowViewModel? SelectedSource { get; private set; }

    /// <summary>当前分组过滤(归一化组键;空 = 该源全部站点)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial string? GroupFilter { get; private set; }

    public long? SelectedSourceId => SelectedSource?.Source.Id;

    /// <summary>电台浏览范围名三态:全部来源 / 源名 / 源名 · 分组。</summary>
    public string Title
    {
        get
        {
            var baseName = SelectedSource?.Source.Name;
            if (string.IsNullOrEmpty(baseName))
            {
                return Tr.R(Lang.Sidebar.AllStations);
            }

            return GroupFilter is { } group ? $"{baseName} · {group}" : baseName;
        }
    }

    /// <summary>换源(空 = 全部来源):换源默认看全部,组过滤清零。</summary>
    public void Select(MusicSourceRowViewModel? source)
    {
        SelectedSource = source;
        GroupFilter = null;
        SyncSourceSelection();
        GroupChips.SyncSelection(null);
    }

    /// <summary>按分组过滤站点墙(空 / "all" = 该源全部)。</summary>
    public void FilterByGroup(string? key)
    {
        GroupFilter = string.IsNullOrEmpty(key) || key == AllKey ? null : key;
        GroupChips.SyncSelection(GroupFilter);
    }

    /// <summary>
    /// 源清单重装后找回选中:源行对象可能刚被重建替换,按 id 找回;
    /// 选中的源已被删回落全部来源(组过滤保留,随后的芯片重装按新范围收口)。
    /// </summary>
    public void Rebind(IReadOnlyList<MusicSourceRowViewModel> rows)
    {
        _rows = rows;
        var selectedId = SelectedSourceId;
        var selected = rows.FirstOrDefault(row => row.Source.Id == selectedId);
        if (ReferenceEquals(SelectedSource, selected))
        {
            return;
        }

        SelectedSource = selected;
        SyncSourceSelection();
    }

    /// <summary>重装两行芯片(源芯片行 = 换源入口;分组芯片随选中源)。</summary>
    public void RebuildChips(IReadOnlyList<StationGroup> groups, ICommand selectSource, ICommand applyGroup)
    {
        SourceChips.Rebuild(_rows, selectSource, SelectedSourceId);
        GroupChips.Rebuild(SelectedSourceId, groups, applyGroup, GroupFilter);
    }

    /// <summary>「我的电台源」行高亮 + 源芯片选中态跟着当前范围走。</summary>
    private void SyncSourceSelection()
    {
        var id = SelectedSourceId ?? 0;
        foreach (var row in _rows)
        {
            row.RefreshSelection(id);
        }

        SourceChips.SyncSelection(SelectedSourceId);
    }
}
