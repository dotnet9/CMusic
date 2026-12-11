using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>
/// 源类型的本地化文案:大类(搜歌源 / 电台源)、类型名、类型说明——
/// 源行的说明(原型 .source-row small:「大类 · 类型说明」)、添加表单的类型芯片共用这一份。
/// 键随 kind、文案随语言,所以每次现取不缓存。
/// </summary>
public static class MusicSourceKindText
{
    /// <summary>大类:搜歌源 / 电台源。</summary>
    public static string Category(string kind) => MusicSourceKinds.IsSearchKind(kind)
        ? Tr.R(Lang.Sidebar.SourceCategorySearch)
        : Tr.R(Lang.Sidebar.SourceCategoryRadio);

    /// <summary>类型名(Radio Browser / GD Music / Music API / M3U 电台)。</summary>
    public static string Label(string kind) => kind switch
    {
        MusicSourceKinds.RadioBrowser => Tr.R(Lang.Sidebar.KindRadioBrowser),
        MusicSourceKinds.GdMusic => Tr.R(Lang.Sidebar.KindGdMusic),
        MusicSourceKinds.MusicApi => Tr.R(Lang.Sidebar.KindMusicApi),
        _ => Tr.R(Lang.Sidebar.KindM3u),
    };

    /// <summary>类型说明(在线曲库搜索与点播 / 自建聚合 / 全球公开电台检索 / M3U)。</summary>
    public static string Note(string kind) => kind switch
    {
        MusicSourceKinds.RadioBrowser => Tr.R(Lang.Sidebar.SourceNoteRadioBrowser),
        MusicSourceKinds.GdMusic => Tr.R(Lang.Sidebar.SourceNoteGdMusic),
        MusicSourceKinds.MusicApi => Tr.R(Lang.Sidebar.SourceNoteMusicApi),
        _ => Tr.R(Lang.Sidebar.SourceNoteM3u),
    };
}
