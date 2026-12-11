using System.Collections.ObjectModel;
using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Pages.Search;

/// <summary>推荐歌手芯片行:预设歌手 × 搜索,点击换歌手搜;进页默认搜首位开屏。</summary>
public sealed partial class RecommendArtistChips : ObservableObject
{
    /// <summary>推荐歌手:预设歌手 × 搜索(GD api 仅 search/url/pic/lyric 四端点,实测 types=toplist 不支持)。</summary>
    public static readonly string[] Artists =
        ["周杰伦", "林俊杰", "邓紫棋", "陈奕迅", "五月天", "Taylor Swift", "薛之谦", "张惠妹", "Coldplay", "李荣浩"];

    public ObservableCollection<CategoryChipViewModel> Chips { get; } = [];

    [ObservableProperty]
    public partial bool HasChips { get; private set; }

    private string? _selectedKey;

    /// <summary>进页默认搜的歌手(首位推荐)。</summary>
    public static string DefaultArtist => Artists[0];

    /// <summary>装一次芯片(重复调用不动);芯片点击执行 <paramref name="clickCommand" />,参数是歌手名。</summary>
    public void Build(ICommand clickCommand)
    {
        if (HasChips)
        {
            return;
        }

        foreach (var artist in Artists)
        {
            Chips.Add(new CategoryChipViewModel(artist, artist) { Command = clickCommand });
        }

        HasChips = true;
    }

    /// <summary>高亮某位歌手(null = 都不高亮:手工搜索词不是推荐歌手)。</summary>
    public void Select(string? artist)
    {
        _selectedKey = artist;
        foreach (var chip in Chips)
        {
            chip.IsCurrent = chip.Key == _selectedKey;
        }
    }

    /// <summary>按搜索词落高亮:当前词正好是哪位推荐歌手就点亮谁,别的一律不亮。</summary>
    public void SelectByKeyword(string? keyword) => Select(Artists.Contains(keyword) ? keyword : null);
}
