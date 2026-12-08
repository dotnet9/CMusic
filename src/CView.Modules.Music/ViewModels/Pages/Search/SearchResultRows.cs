using CView.Modules.Music.Application.Search;
using CView.Modules.Music.Domain.Library;
using CView.Modules.Music.Infrastructure.Sources;
using CView.Modules.Music.ViewModels.Contracts;
using CView.Modules.Music.ViewModels.Player;
using CView.Modules.Music.ViewModels.Rows;

namespace CView.Modules.Music.ViewModels.Pages.Search;

/// <summary>搜歌结果 → 结果行:本地行在前(带时长),其后按源顺序接在线行(带源配置供封面 / 起播解析);来源列已移除(原型定稿)。</summary>
public static class SearchResultRows
{
    /// <param name="playFrom">点播回调(整结果列入队,该行起播)。</param>
    /// <param name="queueNext">「下一首播放」回调。</param>
    /// <param name="library">本地行的菜单动作口(看专辑 / 歌手、加歌单)。</param>
    public static IEnumerable<SearchResultRowViewModel> Build(
        SongSearchResult outcome, MusicLibraryRoot root,
        Action<SearchResultRowViewModel> playFrom, Action<SearchResultRowViewModel> queueNext,
        IMusicLibraryActions library)
    {
        var index = 0;
        foreach (var track in outcome.Local)
        {
            yield return new SearchResultRowViewModel(MusicQueueItems.FromTrack(root, track), index++,
                playFrom, durationMs: track.DurationMs, queueNext: queueNext, library: library)
            {
                Track = track,
            };
        }

        foreach (var answer in outcome.Online)
        {
            if (answer.Songs is not { } songs)
            {
                continue; // 失败 / 超时的源没有行。
            }

            var config = MusicSourceConfig.FromSource(answer.Source);
            foreach (var song in songs)
            {
                var item = new NowPlayingItem(song.Name, song.Artist, song.Album,
                    Kind: NowPlayingKinds.Online, OnlineRef: song, OnlineSource: config);
                yield return new SearchResultRowViewModel(item, index++,
                    playFrom, online: (config, song), queueNext: queueNext);
            }
        }
    }
}
