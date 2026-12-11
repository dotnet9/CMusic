using CMusic.Infrastructure.Caching;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// 搜歌源检索适配器:经音源 Provider 检索,结果走进程内缓存(同一源同一词不再打接口)。
/// 没登记的源类型 / 不支持搜歌的源按源失败处理(抛音源异常,原因可直接给用户看)。
/// </summary>
public sealed class OnlineSongSearch : IOnlineSongSearch
{
    public async Task<IReadOnlyList<OnlineSong>> SearchAsync(MusicSource source, string keyword, string? gdSource = null)
    {
        var provider = MusicSourceProviders.Resolve(source.Kind);
        if (provider is null)
        {
            throw new MusicSourceException(Tr.F(Lang.Player.UnknownSourceKindFormat, source.Kind));
        }

        if (!provider.SupportsSearch)
        {
            throw new MusicSourceException(Tr.F(Lang.Provider.SearchNotSupportedFormat, source.Name));
        }

        var config = MusicSourceConfig.FromSource(source);
        if (!string.IsNullOrWhiteSpace(gdSource))
        {
            config = config with { SourceId = gdSource }; // 曲库源覆盖:GD 聚合十家,检索/缓存/落库歌曲的 SourceId 都按它走
        }

        var cacheKey = MusicCacheKeys.Search(config.Kind, config.Url, keyword, config.SourceId);
        if (MemoryStore.Shared.Get<IReadOnlyList<OnlineSong>>(cacheKey) is { } cached)
        {
            return cached;
        }

        var songs = await provider.SearchAsync(config, keyword, CancellationToken.None);
        MemoryStore.Shared.Set(cacheKey, songs);
        return songs;
    }
}
