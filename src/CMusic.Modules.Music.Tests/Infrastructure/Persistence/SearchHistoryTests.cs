using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Infrastructure.Persistence;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Persistence;

/// <summary>搜索历史端口适配器:最近关键词、去重置顶、清空。</summary>
public sealed class SearchHistoryTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly ISearchHistory _history;

    public SearchHistoryTests()
    {
        _history = new SearchHistory(_lib.Database);
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void Add_PutsLatestFirstAndDedupes()
    {
        Assert.Empty(_history.Recent());

        _history.Add("周杰伦");
        _history.Add("林俊杰");
        _history.Add("周杰伦");

        Assert.Equal(["周杰伦", "林俊杰"], _history.Recent().ToList());
    }

    [Fact]
    public void Clear_EmptiesHistory()
    {
        _history.Add("周杰伦");

        _history.Clear();

        Assert.Empty(_history.Recent());
    }
}
