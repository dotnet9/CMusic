using CMusic.Infrastructure.Caching;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 在线条目详情补全:封面地址与歌词按歌曲 id 拉取,回写队列条目(起播时补,失败不阻塞播放,任一失败维持原值)。
/// 直链 / 歌词走进程内缓存:重播同一首不再打接口。
/// </summary>
public static class OnlineItemEnricher
{
    /// <summary>补封面地址与歌词;返回补全后的条目(原条目不变)。</summary>
    public static async Task<NowPlayingItem> EnrichAsync(NowPlayingItem item, MusicSourceConfig config, OnlineSong song)
    {
        var provider = MusicSourceProviders.Resolve(config.Kind);
        if (provider is null)
        {
            return item;
        }

        var coverUrl = item.CoverUrl;
        var lyrics = item.LyricsText;
        try
        {
            var songKey = MusicCacheKeys.CoverUrl(song.SourceId, song.SongId, song.PicId);
            coverUrl ??= MemoryStore.Shared.Get<string>(songKey);
            coverUrl ??= await provider.FetchCoverUrlAsync(config, song, CancellationToken.None);
            if (coverUrl is not null)
            {
                MemoryStore.Shared.Set(songKey, coverUrl);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or MusicSourceException or TaskCanceledException)
        {
        }

        try
        {
            var lyricKey = MusicCacheKeys.Lyric(song.SourceId, song.SongId, song.LyricId);
            lyrics ??= MemoryStore.Shared.Get<string>(lyricKey);
            lyrics ??= await provider.FetchLyricAsync(config, song, CancellationToken.None);
            if (lyrics is not null)
            {
                MemoryStore.Shared.Set(lyricKey, lyrics);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or MusicSourceException or TaskCanceledException)
        {
        }

        return item with { CoverUrl = coverUrl, LyricsText = lyrics };
    }
}
