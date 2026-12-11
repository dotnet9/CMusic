namespace CMusic.Modules.Music.ViewModels.Shell.TabBar;

/// <summary>底部 Tab 条的一枚(原型 .mobile-tabs button):键 + 图标 + 名字(名字按当前语言现取)。</summary>
public sealed record MusicTabItem(string Key, string Icon, Func<string> Name);
