using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Application.Search;

/// <summary>搜歌用例端口:一次拿到本地命中与范围内各在线源的应答。</summary>
public interface IMusicSearch
{
    /// <summary>参与搜歌的源(来源芯片行的数据;与站点源分开)。</summary>
    IReadOnlyList<MusicSource> SearchSources();

    /// <param name="scope">来源范围:null = 全部来源(本地 + 所有搜歌源);"local" = 仅本地曲库;其余 = 该 id 的搜歌源。</param>
    /// <param name="gdSource">曲库源覆盖(GD 聚合十家,原型定稿默认 QQ 音乐):只对 gdmusic 源生效,空 = 用落库配置。</param>
    Task<SongSearchResult> SearchAsync(string keyword, string? scope, string? gdSource = null);
}
