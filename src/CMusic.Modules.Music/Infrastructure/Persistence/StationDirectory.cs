using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;

namespace CMusic.Modules.Music.Infrastructure.Persistence;

/// <summary><see cref="IStationDirectory" /> 的 SQLite 适配器。</summary>
public sealed class StationDirectory : IStationDirectory
{
    private readonly MusicDatabase _database;

    public StationDirectory(MusicDatabase database)
    {
        _database = database;
    }

    public IReadOnlyList<MusicSource> Sources() => _database.GetSources();

    public IReadOnlyList<MusicStation> Stations() => _database.GetStations();

    public IReadOnlyList<MusicStation> FavoriteStations() => _database.GetFavoriteStations();

    public bool HasSource(string kind, string url) => Sources().Any(source =>
        string.Equals(source.Kind, kind, StringComparison.OrdinalIgnoreCase)
        && string.Equals(source.Url, url, StringComparison.Ordinal));

    public MusicSource AddSource(string name, string url, string kind, string paramsJson) =>
        _database.AddSource(name, url, kind, paramsJson);

    public void RemoveSource(long id) => _database.RemoveSource(id);

    public int RemoveDuplicates() => _database.RemoveDuplicateSources();

    public int SaveStations(IEnumerable<StationLink> stations) =>
        _database.UpsertStations(stations.Select(s => (s.Name, s.Url, s.Group, s.SourceId)));

    public bool SetFavorite(long stationId, bool favorite) => _database.SetStationFavorite(stationId, favorite);
}
