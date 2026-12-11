namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>
/// 曲目行「⋯」菜单的一项:动作 / 分隔线 / 分组小标题(原型 .ctxmenu 的 button / .sep / .group)。
/// 菜单有哪些项由行 VM 决定,视图只负责把它们摆成菜单行。
/// </summary>
public abstract record TrackMenuEntry;
