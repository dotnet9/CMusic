using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Rows;

/// <summary>芯片:稳定键 + 本地化显示名 + 当前高亮(来源芯片/分组芯片/推荐歌手/曲库 Tab 共用)。</summary>
public sealed class CategoryChipViewModel : ObservableObject
{
    private bool _isCurrent;

    public CategoryChipViewModel(string key, string name)
    {
        Key = key;
        Name = name;
    }

    /// <summary>稳定逻辑键(分类键/源 id/组名),随语言不变。</summary>
    public string Key { get; }

    /// <summary>当前语言的显示名。</summary>
    public string Name { get; }

    /// <summary>点击芯片要执行的命令(由创建它的页面 VM 指定;命令参数是 <see cref="Key" />)。</summary>
    public ICommand? Command { get; init; }

    /// <summary>是否当前选中(芯片 active 态)。</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }
}
