using System.ComponentModel;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>搜索历史芯片行:端口的可观察镜像——记一条 / 清空之后刷新,HasItems 跟着通知。</summary>
public sealed class SearchHistoryListTests
{
    /// <summary>内存版历史端口:最近词在前。</summary>
    private sealed class FakeHistory : ISearchHistory
    {
        public List<string> Items { get; } = [];

        public IReadOnlyList<string> Recent() => [.. Items];

        public void Add(string keyword)
        {
            Items.Remove(keyword);
            Items.Insert(0, keyword);
        }

        public void Clear() => Items.Clear();
    }

    [Fact]
    public void Refresh_MirrorsPortAndRaisesHasItems()
    {
        var port = new FakeHistory();
        var list = new SearchHistoryList(port);
        var raised = new List<string?>();
        ((INotifyPropertyChanged)list).PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Assert.False(list.HasItems);

        port.Add("周杰伦");
        port.Add("林俊杰");
        list.Refresh();

        Assert.Equal<string>(["林俊杰", "周杰伦"], list.Items);
        Assert.True(list.HasItems);
        Assert.Contains(nameof(SearchHistoryList.HasItems), raised);
    }

    [Fact]
    public void Record_WritesPortThenRefreshes()
    {
        var port = new FakeHistory();
        var list = new SearchHistoryList(port);

        list.Record("周杰伦");
        list.Record("邓紫棋");

        Assert.Equal(["邓紫棋", "周杰伦"], port.Items);
        Assert.Equal<string>(port.Recent(), list.Items);
        Assert.True(list.HasItems);
    }

    [Fact]
    public void Clear_EmptiesPortAndList()
    {
        var port = new FakeHistory();
        port.Add("周杰伦");
        var list = new SearchHistoryList(port);
        list.Refresh();
        var raised = new List<string?>();
        ((INotifyPropertyChanged)list).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        list.Clear();

        Assert.Empty(port.Items);
        Assert.Empty(list.Items);
        Assert.False(list.HasItems);
        Assert.Contains(nameof(SearchHistoryList.HasItems), raised);
    }
}
