using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CodeWF.Toolkit.EventBus;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages.Search.Ai;

/// <summary>
/// 在线搜歌给 AI 助手工具用的数据面(play_online_music):按关键词搜一个源并整列连播,回报给助手看的结果说明。
/// 工具层只认这里,不碰页面状态。
/// </summary>
public sealed class KeywordPlay(IMusicSearch search, IEventBus eventBus)
{
    public async Task<string> PlayAsync(string keyword, string? scope)
    {
        var trimmed = keyword.Trim();
        if (trimmed.Length == 0)
        {
            return "先给一个歌名或歌手关键词。";
        }

        // 优先范围里的搜歌源,回落首个搜歌源。
        var sources = search.SearchSources();
        var source = sources.FirstOrDefault(s => s.Id.ToString() == scope) ?? sources.FirstOrDefault();
        if (source is null)
        {
            return "没有已配置的搜歌音源:先在设置的「在线音源」里添加 GD 音乐台或自建 API 源。";
        }

        var outcome = await search.SearchAsync(trimmed, source.Id.ToString());
        if (outcome.AllSourcesFailed)
        {
            return $"在线搜歌失败:{outcome.FirstError}";
        }

        var config = MusicSourceConfig.FromSource(source);
        var items = outcome.Online.SelectMany(answer => answer.Songs ?? [])
            .Select(song => new NowPlayingItem(song.Name, song.Artist, song.Album,
                Kind: NowPlayingKinds.Online, OnlineRef: song, OnlineSource: config))
            .ToList();
        if (items.Count == 0)
        {
            return $"没搜到与「{trimmed}」相关的歌曲。";
        }

        eventBus.Publish(new MusicPlayRequestedEvent(items, 0,
            Tr.F(Lang.Status.PlayingFormat, items[0].Title, items[0].Artist)));
        return $"已播放「{items[0].Title}」,搜索结果 {items.Count} 首全部入队连播(源:{source.Name})。";
    }
}
