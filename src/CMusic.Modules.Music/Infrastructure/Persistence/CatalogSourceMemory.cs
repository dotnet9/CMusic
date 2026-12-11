using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Sources;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="ICatalogSourceMemory" /> 的 SQLite 适配器(app_kv 单键存上次成功的曲库源 Id)。</summary>
public sealed class CatalogSourceMemory : ICatalogSourceMemory
{
    private const string LastGdSourceKey = "music.gd_source_last";

    private readonly MusicDatabase _database;

    public CatalogSourceMemory(MusicDatabase database) => _database = database;

    public string? Last() => _database.GetAppKv(LastGdSourceKey);

    public void Remember(string sourceId)
    {
        if (!string.IsNullOrWhiteSpace(sourceId))
        {
            _database.SetAppKv(LastGdSourceKey, sourceId);
        }
    }
}
