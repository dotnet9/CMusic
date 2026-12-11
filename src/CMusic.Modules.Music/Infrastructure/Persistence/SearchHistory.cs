using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="ISearchHistory" /> 的 SQLite 适配器。</summary>
public sealed class SearchHistory : ISearchHistory
{
    private readonly MusicDatabase _database;

    public SearchHistory(MusicDatabase database)
    {
        _database = database;
    }

    public IReadOnlyList<string> Recent() => _database.GetSearchHistory();

    public void Add(string keyword) => _database.AddSearchHistory(keyword);

    public void Clear() => _database.ClearSearchHistory();
}
