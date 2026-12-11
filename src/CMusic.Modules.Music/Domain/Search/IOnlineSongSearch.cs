using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Search;

/// <summary>
/// 单个搜歌源的检索端口:按关键词取歌曲列表(适配器负责进程内缓存,命中秒回)。
/// 这个源检索失败就抛异常,由搜歌用例按源记作失败,不拖垮其它源。
/// </summary>
public interface IOnlineSongSearch
{
    /// <param name="gdSource">
    /// 曲库源覆盖(GD 聚合十家,原型标题栏搜索按它选家;默认 QQ 音乐):
    /// 只对 gdmusic 源生效,空 = 用源配置里落库的 source。
    /// </param>
    Task<IReadOnlyList<OnlineSong>> SearchAsync(MusicSource source, string keyword, string? gdSource = null);
}
