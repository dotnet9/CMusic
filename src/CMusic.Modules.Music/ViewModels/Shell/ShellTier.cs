namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 外壳版式档位。原型的三档是按宽度分的媒体查询:@media(max-width:1050px) 落中档、@media(max-width:700px) 落窄档,
/// 各档只改尺寸与可见性(侧栏多宽、主区留白多少、谁收起),不改功能。
/// </summary>
public enum ShellTier
{
    /// <summary>宽(&gt;1050):侧栏 208、主区左右留白 clamp(24px, 3.4vw, 48px)、底部不出 Tab 条。</summary>
    Wide,

    /// <summary>中(701–1050):侧栏 190、主区左右留白 24。</summary>
    Medium,

    /// <summary>窄(≤700):侧栏收起、底部五 Tab 条、主区左右留白 16、播放条让出底部 50。</summary>
    Narrow,
}
