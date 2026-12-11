using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Infrastructure.Sources;

namespace CMusic.Modules.Music.ViewModels.Player;

/// <summary>播放队列一条:统一本地/在线/电台三种源;在线条目经 OnlineRef 连播时重新解析地址。</summary>
public sealed record NowPlayingItem(
    string Title,
    string Artist = "",
    string Album = "",
    string Kind = NowPlayingKinds.Local,
    string PlayTarget = "",
    string? CoverPath = null,
    string? CoverUrl = null,
    OnlineSong? OnlineRef = null,
    MusicSourceConfig? OnlineSource = null,
    string? LyricsText = null)
{
    /// <summary>可 seek 的点播条目(本地文件/在线直链);电台直播流无时长概念。</summary>
    public bool IsSeekable => Kind != NowPlayingKinds.Station;
}
