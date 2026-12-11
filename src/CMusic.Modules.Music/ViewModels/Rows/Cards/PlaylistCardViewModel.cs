using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows.Cards;

/// <summary>歌单墙卡片(原型 playlist-card:封面取首曲内嵌封面,没有就按名字轮转三色渐变 + 字形)。</summary>
public sealed record PlaylistCardViewModel(
    long Id, string Name, int TrackCount, string? CoverPath)
{
    /// <summary>无封面时的渐变档(cover-coral / cover-purple / cover-blue;按名字稳定哈希)。</summary>
    public int PaletteIndex => Math.Abs(Name.GetHashCode(StringComparison.OrdinalIgnoreCase)) % 3;

    /// <summary>无封面时走哪一档渐变(珊瑚 / 紫 / 蓝;视图按它挂样式类)。</summary>
    public bool CoverCoral => PaletteIndex == 0;

    public bool CoverPurple => PaletteIndex == 1;

    public bool CoverBlue => PaletteIndex == 2;

    /// <summary>无封面时压在渐变上的字形(三档各一:♫ / ☾ / ◌)。</summary>
    public string Glyph => PaletteIndex switch
    {
        1 => "☾",
        2 => "◌",
        _ => "♫",
    };

    /// <summary>卡片段落「N 首歌曲」(原型 playlist-card small)。</summary>
    public string TrackSummary => Tr.F(Lang.Summary.PlaylistSongs, TrackCount);
}
