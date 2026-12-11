using CMusic.Modules.Music.Domain.Sources;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Sources;

/// <summary>曲库源目录(原型标题栏搜索的「曲库源」下拉):十家聚合、默认 QQ 音乐、Id 唯一(请求参数与歌曲落库共用)。</summary>
public sealed class GdMusicSourceCatalogTests
{
    [Fact]
    public void Catalog_HasTheTenAggregatedSources_WithUniqueIds()
    {
        Assert.Equal(10, GdMusicSourceCatalog.Options.Length);
        Assert.Equal(
            GdMusicSourceCatalog.Options.Select(o => o.Id).Distinct().Count(),
            GdMusicSourceCatalog.Options.Length);
        Assert.Equal(
            ["tencent", "netease", "kuwo", "tidal", "qobuz", "joox", "bilibili", "apple", "ytmusic", "embeat"],
            GdMusicSourceCatalog.Options.Select(o => o.Id).ToList());
    }

    [Fact]
    public void Default_IsNetease_ForFirstRun()
    {
        // 首装默认网易云(2026-12-07 实测上游已下架 tencent/kuwo/tidal);
        // 之后默认项 = 上次检索成功的源(ICatalogSourceMemory 落库记忆),下拉顺序仍按原型(QQ 音乐居首)。
        Assert.Equal("netease", GdMusicSourceCatalog.Default.Id);
        Assert.Equal("tencent", GdMusicSourceCatalog.Options[0].Id);
    }
}
