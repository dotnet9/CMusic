using CMusic.Modules.Music.Domain.Library;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows.Cards;

/// <summary>歌手卡(歌手墙/歌手详情头图)。</summary>
public sealed record ArtistCardViewModel(string Name, int Tracks, int Albums)
{
    public string Summary => Tr.F(Lang.Summary.ArtistAlbumsTracks, Albums, Tracks);

    /// <summary>由领域层的歌手概览映射。</summary>
    public static ArtistCardViewModel From(ArtistSummary summary) => new(summary.Artist, summary.Tracks, summary.Albums);
}
