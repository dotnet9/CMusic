using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>首页「快速进入」卡:图标块 + 标题 + 副标 + 去哪个分类。</summary>
public sealed record QuickLink(string Icon, string Title, string Subtitle, string Target)
{
    /// <summary>原型四张卡:最近播放 / 我的收藏 / 本地曲库 / 在线电台。</summary>
    public static IReadOnlyList<QuickLink> Standard() =>
    [
        new("History", Tr.R(Lang.Home.QuickRecent), Tr.R(Lang.Home.QuickRecentSub), MusicPageState.Recent),
        new("Heart", Tr.R(Lang.Home.QuickFavorites), Tr.R(Lang.Home.QuickFavoritesSub), MusicPageState.Favorites),
        new("LibraryBig", Tr.R(Lang.Home.QuickLibrary), Tr.R(Lang.Home.QuickLibrarySub), MusicPageState.Library),
        new("Radio", Tr.R(Lang.Home.QuickRadio), Tr.R(Lang.Home.QuickRadioSub), MusicPageState.Radio),
    ];
}
