
using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Radio;

/// <summary>
/// 电台目录(领域端口):音源与站点两张表的读写口径——源增删、站点清单入库、站点收藏。
/// 搜歌源与站点源同在 sources 表,这里统一进出。
/// </summary>
public interface IStationDirectory
{
    IReadOnlyList<MusicSource> Sources();

    IReadOnlyList<MusicStation> Stations();

    IReadOnlyList<MusicStation> FavoriteStations();

    /// <summary>是否已有同类型同地址的源(出厂清单幂等播种的判据)。</summary>
    bool HasSource(string kind, string url);

    MusicSource AddSource(string name, string url, string kind, string paramsJson);

    void RemoveSource(long id);

    /// <summary>同类型同地址的重复源合并保留最早一条;返回清理掉的条数。</summary>
    int RemoveDuplicates();

    /// <summary>站点清单入库(同源同址更新,新的插入);返回新增条数。</summary>
    int SaveStations(IEnumerable<StationLink> stations);

    bool SetFavorite(long stationId, bool favorite);
}
