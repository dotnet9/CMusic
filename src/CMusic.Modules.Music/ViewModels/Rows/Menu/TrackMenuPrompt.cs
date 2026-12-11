namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>菜单里点了要先问一句的项,问什么、确认键写什么。</summary>
public sealed record TrackMenuPrompt(string Placeholder, string OkText);
