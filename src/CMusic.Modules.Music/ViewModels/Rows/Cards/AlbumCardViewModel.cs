using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Player;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows.Cards;

/// <summary>专辑卡(专辑墙/首页精选/专辑详情头图;封面取专辑内任一曲目的内嵌封面缓存)。</summary>
public sealed record AlbumCardViewModel(
    string Key, string Album, string Artist, int Tracks, long DurationMs, string? CoverPath = null)
{
    public string Summary => Tr.F(Lang.Summary.AlbumTracksMinutes, Tracks, DurationMs / 60000);

    /// <summary>由领域层的专辑概览映射(封面空白转 null)。</summary>
    public static AlbumCardViewModel From(AlbumSummary summary) =>
        new(summary.AlbumKey, summary.Album, summary.Artist, summary.Tracks, summary.DurationMs,
            MusicQueueItems.NullIfEmpty(summary.CoverPath));
}
