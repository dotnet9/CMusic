using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Radio;

/// <summary>站点墙取数规则:组名归一化、按来源 / 分组 / 关键词筛站点、按分组聚合(降序、上限)。</summary>
public sealed class StationWallTests
{
    private static MusicStation Station(long id, string name, string group, long sourceId) =>
        new(id, name, $"http://s{id}/stream", group, sourceId);

    private static readonly MusicStation[] Wall =
    [
        Station(1, "Jazz FM", "Music", 10),
        Station(2, "Pop FM", "Entertainment;Music", 10),
        Station(3, "Talk", "News", 10),
        Station(4, "Rock FM", "music", 20),
        Station(5, "无组台", "", 20),
    ];

    [Fact]
    public void NormalizeGroupKey_TakesFirstSegment_AndBucketsUngrouped()
    {
        // iptv-org 组名是分号串:过滤与芯片都按首段归一化。
        Assert.Equal("Entertainment", StationWall.NormalizeGroupKey("Entertainment;Music"));
        Assert.Equal("Music", StationWall.NormalizeGroupKey(" Music "));
        Assert.Equal(StationWall.UngroupedKey, StationWall.NormalizeGroupKey(null));
        Assert.Equal(StationWall.UngroupedKey, StationWall.NormalizeGroupKey(" ; ;"));
    }

    [Fact]
    public void Filter_WithoutScopeGroupOrKeyword_ReturnsEverythingInOrder()
    {
        Assert.Equal([1L, 2L, 3L, 4L, 5L], StationWall.Filter(Wall, null, null, null).Select(s => s.Id).ToList());
        Assert.Equal(5, StationWall.Filter(Wall, null, null, "   ").Count); // 空白词不过滤
    }

    [Fact]
    public void Filter_BySource()
    {
        Assert.Equal(["Jazz FM", "Pop FM", "Talk"], StationWall.Filter(Wall, 10, null, null).Select(s => s.Name).ToList());
        Assert.Empty(StationWall.Filter(Wall, 99, null, null)); // 没这个源:空墙
    }

    [Fact]
    public void Filter_ByGroup_UsesNormalizedKey()
    {
        // 原始分组是 "Entertainment;Music",按归一化键 "Entertainment" 能筛到。
        Assert.Equal(["Pop FM"], StationWall.Filter(Wall, null, "Entertainment", null).Select(s => s.Name).ToList());
        Assert.Equal(["无组台"], StationWall.Filter(Wall, null, StationWall.UngroupedKey, null).Select(s => s.Name).ToList());
    }

    [Fact]
    public void Filter_ByKeyword_MatchesNameOrRawGroup_IgnoringCase()
    {
        Assert.Equal(["Pop FM"], StationWall.Filter(Wall, null, null, " pop ").Select(s => s.Name).ToList()); // 两端空白去掉
        Assert.Equal(["Talk"], StationWall.Filter(Wall, null, null, "news").Select(s => s.Name).ToList()); // 命中原始分组
        Assert.Empty(StationWall.Filter(Wall, null, null, "没有这个台"));
    }

    [Fact]
    public void Filter_CombinesSourceGroupAndKeyword()
    {
        // 源 10 + Entertainment 组 + 词 "fm":Pop FM 留下;组换成 News 后同一词筛空(Talk 不含 fm)。
        Assert.Equal(["Pop FM"], StationWall.Filter(Wall, 10, "Entertainment", "fm").Select(s => s.Name).ToList());
        Assert.Empty(StationWall.Filter(Wall, 10, "News", "fm"));
    }

    [Fact]
    public void GroupsOf_AggregatesByNormalizedKey_MostStationsFirst_ThenName()
    {
        var stations = new[]
        {
            Station(1, "A", "Music", 10),
            Station(2, "B", "Music", 10),
            Station(3, "C", "News", 10),
            Station(4, "D", "Entertainment;Music", 10),
            Station(5, "别的源", "Sports", 20), // 不在范围内
        };

        Assert.Equal(
            [("Music", 2), ("Entertainment", 1), ("News", 1)],
            StationWall.GroupsOf(stations, 10).Select(g => (g.Key, g.Count)).ToList());
    }

    [Fact]
    public void GroupsOf_BucketsUngroupedTogether_WithResourceTranslatableKey()
    {
        var stations = new[]
        {
            Station(1, "A", "", 10),
            Station(2, "B", null!, 10),
            Station(3, "C", " ; ;", 10),
        };

        var group = Assert.Single(StationWall.GroupsOf(stations, 10));

        Assert.Equal(StationWall.UngroupedKey, group.Key);
        Assert.Equal(3, group.Count);
    }

    [Fact]
    public void GroupsOf_IsCappedAtGroupLimit_KeepingTheBiggest()
    {
        var stations = Enumerable.Range(0, 45)
            .Select(i => Station(i + 1, $"台{i}", $"G{i:00}", 10))
            .Concat([Station(100, "大组1", "Big", 10), Station(101, "大组2", "Big", 10), Station(102, "大组3", "Big", 10)])
            .ToList(); // 46 个分组:45 个单站组 + 一个三站组

        var groups = StationWall.GroupsOf(stations, 10);

        Assert.Equal(StationWall.GroupLimit, groups.Count);
        Assert.Equal(("Big", 3), (groups[0].Key, groups[0].Count));
        Assert.Equal(("G00", 1), (groups[1].Key, groups[1].Count)); // 同数按名:G00 排最前,G04 被截掉
        Assert.DoesNotContain(groups, g => g.Key == "G44");
    }

    [Fact]
    public void GroupsOf_WithoutSource_IsEmpty()
    {
        Assert.Empty(StationWall.GroupsOf(Wall, null));
        Assert.Empty(StationWall.GroupsOf(Wall, 99));
    }
}
