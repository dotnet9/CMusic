using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Radio;

/// <summary>
/// 站点墙的取数规则(领域服务,纯函数):按来源范围 / 归一化分组 / 关键词筛站点,
/// 并把一个源的站点按分组聚合成分组芯片的数据。
/// </summary>
public static class StationWall
{
    /// <summary>没有分组(或分组串首段为空)的站点归入的组键;稳定键不随语言变,显示名走资源翻译。</summary>
    public const string UngroupedKey = "未分组";

    /// <summary>分组芯片最多列多少组(站点数降序取前若干;其余站点仍可在「全部」里看到)。</summary>
    public const int GroupLimit = 40;

    /// <summary>组名归一化:iptv-org 等源组名是分号串("Entertainment;Music"),取首段作展示与过滤键。</summary>
    public static string NormalizeGroupKey(string? group)
    {
        if (string.IsNullOrWhiteSpace(group))
        {
            return UngroupedKey;
        }

        var first = group.Split(';')[0].Trim();
        return first.Length == 0 ? UngroupedKey : first;
    }

    /// <summary>
    /// 站点墙:来源范围(空 = 全部来源)+ 归一化分组键(空 = 该范围全部)+ 关键词
    /// (匹配站名或原始分组,不分大小写;空词不过滤)。
    /// </summary>
    public static IReadOnlyList<MusicStation> Filter(
        IEnumerable<MusicStation> stations, long? sourceId, string? groupKey, string? keyword)
    {
        var filter = keyword?.Trim() ?? string.Empty;
        return stations
            .Where(station => (sourceId is null || station.SourceId == sourceId)
                && (groupKey is null || NormalizeGroupKey(station.Group) == groupKey)
                && (filter.Length == 0
                    || station.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                    || station.Group.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>一个源的分组:按归一化键聚合,站点数降序、同数按名(不分大小写),最多 <see cref="GroupLimit" /> 组;没选源就没有分组。</summary>
    public static IReadOnlyList<StationGroup> GroupsOf(IEnumerable<MusicStation> stations, long? sourceId) =>
        sourceId is { } id
            ? stations.Where(station => station.SourceId == id)
                .GroupBy(station => NormalizeGroupKey(station.Group))
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Take(GroupLimit)
                .Select(group => new StationGroup(group.Key, group.Count()))
                .ToList()
            : [];
}
