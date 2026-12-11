namespace CMusic.Modules.Music.Domain.Search;

/// <summary>电台搜索历史(领域端口):与音乐搜索历史同库落盘的最近关键词(上限 4)。</summary>
public interface IRadioSearchHistory
{
    IReadOnlyList<string> Recent();

    void Add(string keyword);
}
