namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>菜单里的分组小标题(只看不点,如「添加到歌单」)。</summary>
public sealed record TrackMenuHeading(string Header) : TrackMenuEntry;
