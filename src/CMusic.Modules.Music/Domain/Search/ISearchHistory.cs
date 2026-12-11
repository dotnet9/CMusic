
namespace CMusic.Modules.Music.Domain.Search;

/// <summary>搜索历史(领域端口):QQ 音乐式的最近关键词。</summary>
public interface ISearchHistory
{
    IReadOnlyList<string> Recent();

    void Add(string keyword);

    void Clear();
}
