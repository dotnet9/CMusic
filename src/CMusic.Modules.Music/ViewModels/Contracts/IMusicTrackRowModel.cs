using System.Windows.Input;
using Avalonia.Media.Imaging;
using CMusic.Modules.Music.ViewModels.Rows.Menu;

namespace CMusic.Modules.Music.ViewModels.Contracts;

/// <summary>
/// 曲目行控件(MusicTrackRow)要显示的东西:曲库行与搜歌结果行各实现一份,共用同一个行控件——
/// 一份版式、一套样式、同一张 ⋯ 菜单(原型 .track / .ctxmenu)。
/// </summary>
public interface IMusicTrackRowModel
{
    string Number { get; }

    string Title { get; }

    /// <summary>副行「歌手 · 专辑」。</summary>
    string Subline { get; }

    string Duration { get; }

    /// <summary>上次播放的相对时间(最近播放页的副行;没有就空)。</summary>
    string LastPlayedText { get; }

    /// <summary>本地封面缓存路径(没有为 null)。</summary>
    string? CoverPath { get; }

    /// <summary>在线封面位图(在线行懒加载;没有为 null)。</summary>
    Bitmap? CoverImage { get; }

    bool HasCover { get; }

    /// <summary>正在播放的行(标题落品牌色,缩略图铺 ♫ 徽标);拥有它的列表随换歌点亮。</summary>
    bool IsCurrent { get; set; }

    /// <summary>实时过滤后的可见性(搜歌页「输入即过滤」;其余列表恒为 true)。</summary>
    bool IsVisible { get; }

    /// <summary>这一行带不带「⋯」菜单键。</summary>
    bool HasActions { get; }

    /// <summary>「⋯」菜单的内容(每次打开现装)。</summary>
    IReadOnlyList<TrackMenuEntry> MenuItems { get; }

    ICommand PlayCommand { get; }
}
