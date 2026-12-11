using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Shell.TabBar;

/// <summary>底部 Tab 条的一枚:键与图标不变,名字随语言换,亮不亮由 <see cref="MusicTabBarViewModel" /> 落。</summary>
public sealed partial class MusicTabViewModel : ObservableObject
{
    private readonly MusicTabItem _item;

    public MusicTabViewModel(MusicTabItem item)
    {
        _item = item;
        Label = item.Name();
    }

    public string Key => _item.Key;

    public string Icon => _item.Icon;

    [ObservableProperty]
    public partial string Label { get; private set; }

    [ObservableProperty]
    public partial bool IsCurrent { get; private set; }

    /// <summary>亮不亮由 Tab 条落。</summary>
    public void SetCurrent(bool isCurrent) => IsCurrent = isCurrent;

    /// <summary>语言切换:按新语言重取名。</summary>
    public void RefreshName() => Label = _item.Name();
}
