using TKCode.Arc;

namespace CMusic.App.Themes;

/// <summary>
/// 卡带视觉主题预设:把原型 design/CMusic.html 的 CSS 变量(:root 深色 / body.light 浅色)逐个映射到 Arc 设计令牌。
/// 只动令牌不改控件行为,Arc 控件家族自动跟随。数值一律是常量,与原型的一致性由 PrototypeThemeContractTests
/// 拿原型文件逐项比对——原型改了而这里没跟,测试即红。
/// </summary>
public static class CMusicThemePreset
{
    /// <summary>品牌强调色(原型 --accent;与 brand/cmusic/product.json 的 accentHex 同值)。</summary>
    public const string AccentHex = "#E85570";

    // —— 深色:原型 :root ——

    /// <summary>--bg</summary>
    public const string Background = "#101114";

    /// <summary>--panel</summary>
    public const string Surface = "#17191E";

    /// <summary>--panel2</summary>
    public const string SurfaceRaised = "#1D2026";

    /// <summary>--sidebar</summary>
    public const string SurfaceMuted = "#12151A";

    /// <summary>--bg-outer</summary>
    public const string BackgroundOuter = "#0B0D10";

    /// <summary>--text</summary>
    public const string Foreground = "#F2F3F5";

    /// <summary>--muted</summary>
    public const string TextSecondary = "#A3AAB5";

    /// <summary>--navlabel</summary>
    public const string TextMuted = "#858D99";

    /// <summary>--line</summary>
    public const string Border = "#303640";

    /// <summary>--trackline</summary>
    public const string BorderSubtle = "#252930";

    /// <summary>--frame-line</summary>
    public const string BorderStrong = "#3B414B";

    /// <summary>--accent-contrast:强调色底上的文字色(深浅主题同值)。</summary>
    public const string AccentContrast = "#2B0C13";

    /// <summary>--accent-soft 的不透明度(#e8557022 的 22)。</summary>
    public const string AccentSoftAlpha = "22";

    /// <summary>--hover(Avalonia 色序 #AARRGGBB;原型写作 #RRGGBBAA 的 #ffffff0a)。</summary>
    public const string Hover = "#0AFFFFFF";

    /// <summary>--ctrl</summary>
    public const string ControlGlyph = "#C8CBD0";

    /// <summary>--warm</summary>
    public const string Warm = "#E8A86B";

    // —— 浅色:原型 body.light(基线块 + warm-light refinement 块级联后的生效值,2026-12-06 暖调版)——

    /// <summary>--bg</summary>
    public const string LightBackground = "#F7F7F4";

    /// <summary>--panel</summary>
    public const string LightSurface = "#FFFEFA";

    /// <summary>--panel2</summary>
    public const string LightSurfaceRaised = "#F3F3EE";

    /// <summary>--titlebar</summary>
    public const string LightSurfaceMuted = "#F1F2EC";

    /// <summary>--bg-outer</summary>
    public const string LightBackgroundOuter = "#ECEEE9";

    /// <summary>--text</summary>
    public const string LightForeground = "#252923";

    /// <summary>--muted</summary>
    public const string LightTextSecondary = "#687067";

    /// <summary>--navlabel</summary>
    public const string LightTextMuted = "#899184";

    /// <summary>--line</summary>
    public const string LightBorder = "#E3E4DC";

    /// <summary>--trackline</summary>
    public const string LightBorderSubtle = "#ECEEE7";

    /// <summary>--frame-line</summary>
    public const string LightBorderStrong = "#D4D8CE";

    /// <summary>--accent-text:浅色下强调色的文字形态(白底上加深一档保证可读;两段令牌块都未覆盖,取基线块)。</summary>
    public const string LightAccentText = "#C92846";

    /// <summary>浅色 --accent-soft 的不透明度(#c9284614 的 14)。</summary>
    public const string LightAccentSoftAlpha = "14";

    /// <summary>--hover(Avalonia 色序;原型 #222b1a0a)。</summary>
    public const string LightHover = "#0A222B1A";

    /// <summary>--ctrl</summary>
    public const string LightControlGlyph = "#454C43";

    public static ArcThemePreset Create(string accentHex = AccentHex) => ArcThemePreset.Create("cmusic", b =>
    {
        // —— 自绘标题栏(原型 .window-titlebar,深浅同值):48 高、左内边距 16、品牌块间距 9、应用小图标 22、品牌名 13px;
        //    窗口键 46 宽、图标 15、键间无间距、右侧工具区与窗口键之间不画分隔线。 ——
        b.Token("TitleBar", "Height", "48")
            .Token("TitleBar", "Padding", "16,0,12,0")
            .Token("TitleBar", "ItemSpacing", "9")
            .Token("TitleBar", "ButtonSpacing", "0")
            .Token("TitleBar", "CaptionButtonSize", "46")
            .Token("TitleBar", "CaptionGlyphSize", "15")
            .Token("TitleBar", "IconSize", "22")
            .Token("TitleBar", "TitleFontSize", "13")
            .Token("TitleBar", "DividerHeight", "0")
            .Token("WindowCaptionButtons", "ButtonSize", "46")
            .Token("WindowCaptionButtons", "ButtonSpacing", "0")
            .Token("WindowCaptionButtons", "GlyphSize", "15");

        // —— 深色(默认外观):原型 :root 精确值 ——
        b.ForDark(x => x
            .Token("Background", Background)
            .Token("Surface", Surface)
            .Token("SurfaceRaised", SurfaceRaised)
            .Token("SurfaceMuted", SurfaceMuted)
            .Token("Scrim", "#AA" + BackgroundOuter.TrimStart('#'))
            .Token("Foreground", Foreground)
            .Token("TextSecondary", TextSecondary)
            .Token("TextMuted", TextMuted)
            .Token("Border", Border)
            .Token("BorderSubtle", BorderSubtle)
            .Token("BorderStrong", BorderStrong)
            .Token("Accent", accentHex)
            .Token("AccentStrong", accentHex)
            .Token("AccentSubtle", "#" + AccentSoftAlpha + accentHex.TrimStart('#'))
            .Token("AccentForeground", AccentContrast)
            .Token("ControlOn", AccentContrast)
            .Token("ControlOnSubtle", Foreground)
            .Token("ControlGlyph", ControlGlyph)
            .Token("ControlTrack", "#14FFFFFF")
            .Token("ControlTrackHover", "#1FFFFFFF")
            .Token("ControlThumb", Foreground)
            .Token("ControlThumbOn", accentHex)
            .Token("ControlFill", Hover)
            .Token("Success", "#34C759")
            .Token("Warning", "#FF9F0A")
            .Token("Danger", "#FF453A")
            .Token("SuccessSubtle", "#2434C759")
            .Token("WarningSubtle", "#24FF9F0A")
            .Token("DangerSubtle", "#24FF453A")
            .Token("FocusRing", accentHex)
            .Token("Series1", accentHex)
            .Token("Series2", Warm)
            .Token("Series3", "#5ED9FF")
            .Token("Series4", "#A88CFF")
            // 圆角阶:控件 8 / 卡 14 / 面板 18(原型 --radius)/ 胶囊 999。
            .Token("RadiusControl", "8")
            .Token("RadiusSurface", "14")
            .Token("RadiusPanel", "18")
            .Token("RadiusPill", "999")
            // 字阶:行 13 / 工具条 11.5 / 帮助 10.5 / 空态标题 15 / 页标题 21(Arc 控件用;页面标题各自在 XAML 里按原型定字号)。
            .Token("TypeXS", "10.5")
            .Token("TypeSM", "11.5")
            .Token("TypeBase", "13")
            .Token("TypeLG", "15")
            .Token("TypeXL", "18")
            .Token("Type2XL", "21"));

        // —— 浅色:原型 body.light(强调色文字加深为 --accent-text,软底随之) ——
        b.ForLight(x => x
            .Token("Background", LightBackground)
            .Token("Surface", LightSurface)
            .Token("SurfaceRaised", LightSurfaceRaised)
            .Token("SurfaceMuted", LightSurfaceMuted)
            .Token("Scrim", "#66" + LightBackgroundOuter.TrimStart('#'))
            .Token("Foreground", LightForeground)
            .Token("TextSecondary", LightTextSecondary)
            .Token("TextMuted", LightTextMuted)
            .Token("Border", LightBorder)
            .Token("BorderSubtle", LightBorderSubtle)
            .Token("BorderStrong", LightBorderStrong)
            .Token("Accent", accentHex)
            .Token("AccentStrong", accentHex)
            .Token("AccentSubtle", "#" + LightAccentSoftAlpha + LightAccentText.TrimStart('#'))
            .Token("AccentForeground", AccentContrast)
            .Token("ControlOn", AccentContrast)
            .Token("ControlOnSubtle", LightForeground)
            .Token("ControlGlyph", LightControlGlyph)
            .Token("ControlTrack", "#0F000000")
            .Token("ControlTrackHover", "#16000000")
            .Token("ControlThumb", "#FFFFFF")
            .Token("ControlThumbOn", accentHex)
            .Token("ControlFill", LightHover)
            .Token("Success", "#248A3D")
            .Token("Warning", "#B45309")
            .Token("Danger", "#B42318")
            .Token("SuccessSubtle", "#1F248A3D")
            .Token("WarningSubtle", "#1FB45309")
            .Token("DangerSubtle", "#1FB42318")
            .Token("FocusRing", accentHex)
            .Token("Series1", accentHex)
            .Token("Series2", "#0E7C99")
            .Token("Series3", "#7C5CE0")
            .Token("Series4", "#D63384")
            .Token("RadiusControl", "8")
            .Token("RadiusSurface", "14")
            .Token("RadiusPanel", "18")
            .Token("RadiusPill", "999")
            .Token("TypeXS", "10.5")
            .Token("TypeSM", "11.5")
            .Token("TypeBase", "13")
            .Token("TypeLG", "15")
            .Token("TypeXL", "18")
            .Token("Type2XL", "21"));
    });
}
