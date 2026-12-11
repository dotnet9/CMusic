using System.Collections.ObjectModel;
using CMusic.Modules.Music.Domain.Search;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Pages.Search;

/// <summary>搜索历史芯片行:<see cref="ISearchHistory" /> 的可观察镜像(有命中的搜索记一条;有历史才出这一节)。</summary>
public sealed partial class SearchHistoryList : ObservableObject
{
    private readonly ISearchHistory _port;

    public SearchHistoryList(ISearchHistory port) => _port = port;

    public ObservableCollection<string> Items { get; } = [];

    [ObservableProperty]
    public partial bool HasItems { get; private set; }

    /// <summary>从端口重读(进页 / 记录 / 清空之后)。</summary>
    public void Refresh()
    {
        Items.Clear();
        foreach (var keyword in _port.Recent())
        {
            Items.Add(keyword);
        }

        HasItems = Items.Count > 0;
    }

    /// <summary>记一条搜索并刷新。</summary>
    public void Record(string keyword)
    {
        _port.Add(keyword);
        Refresh();
    }

    /// <summary>清空历史并刷新。</summary>
    public void Clear()
    {
        _port.Clear();
        Refresh();
    }
}
