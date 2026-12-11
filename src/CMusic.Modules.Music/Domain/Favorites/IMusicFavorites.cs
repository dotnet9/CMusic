using CMusic.Modules.Music.Domain.Events;

namespace CMusic.Modules.Music.Domain.Favorites;

/// <summary>
/// 曲目收藏(领域端口):行内收藏键、详情整张收藏、播放条收藏键共用的唯一写入口,
/// 落库后广播 <see cref="TrackFavoriteChangedEvent" />。
/// </summary>
public interface IMusicFavorites
{
    /// <summary>按完整路径查收藏态(播放条键用;不在库内的路径一律 false)。</summary>
    bool IsFavorite(string fullPath);

    /// <summary>按库内相对路径写收藏态。</summary>
    void Set(string libraryPath, bool favorite);

    /// <summary>按完整路径写收藏态(播放条收藏键用;路径归一到库内相对路径后落库)。</summary>
    void SetAtFullPath(string fullPath, bool favorite);

    /// <summary>一批曲目整张收藏 / 整张取消。</summary>
    void SetAll(IReadOnlyList<string> libraryPaths, bool favorite);
}
