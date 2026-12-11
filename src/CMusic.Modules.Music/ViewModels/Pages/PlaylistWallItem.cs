using CMusic.Modules.Music.ViewModels.Rows.Cards;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>歌单墙的一格:一张歌单卡,或末格的「新建歌单」卡(视图按类型选模板)。</summary>
public abstract record PlaylistWallItem
{
    public sealed record Existing(PlaylistCardViewModel Card) : PlaylistWallItem;

    public sealed record Create : PlaylistWallItem;
}
