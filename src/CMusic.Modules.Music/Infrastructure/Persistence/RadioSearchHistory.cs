using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="IRadioSearchHistory" /> 的 SQLite 适配器(app_kv 单行 JSON 数组,上限 4)。</summary>
public sealed class RadioSearchHistory : IRadioSearchHistory
{
    private const string RadioHistoryKey = "music.radio_search_history";
    private const int Limit = 4;

    private readonly MusicDatabase _database;

    public RadioSearchHistory(MusicDatabase database) => _database = database;

    public IReadOnlyList<string> Recent() => _database.GetAppKvList(RadioHistoryKey);

    public void Add(string keyword)
    {
        var trimmed = keyword.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        var history = Recent().ToList();
        history.RemoveAll(h => string.Equals(h, trimmed, StringComparison.OrdinalIgnoreCase));
        history.Insert(0, trimmed);
        if (history.Count > Limit)
        {
            history = history.Take(Limit).ToList();
        }

        _database.SetAppKvList(RadioHistoryKey, history);
    }
}
