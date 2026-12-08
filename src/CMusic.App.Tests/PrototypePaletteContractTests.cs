using System.Text.RegularExpressions;
using System.Xml.Linq;
using CMusic.App.Themes;
using Xunit;

namespace CMusic.App.Tests;

/// <summary>
/// 品牌画刷字典(CViewPalette.axaml)与原型的一致性契约:深浅两套里每个映射到原型变量的画刷,
/// 色值都必须等于 design/CMusic.html 里对应的 CSS 变量(深色取 :root,浅色取 body.light);
/// 原型写死的字面量(芯片当前态描边、搜索聚焦描边、toast 配色)按原型的深浅规则比。
/// </summary>
public sealed class PrototypePaletteContractTests
{
    private const string PalettePath = "src/CMusic.App/Themes/CViewPalette.axaml";

    // 画刷键 → 取值来源:以 -- 开头的是原型变量名;以 # 开头的是原型写死的字面量(深浅同值);
    // "dark:…|light:…" 的是原型对深浅各写了一份的。
    private static readonly (string Brush, string Source)[] SolidBrushes =
    [
        ("CViewSidebarFill", "--sidebar"),
        ("CViewTitleBarFill", "--titlebar"),
        ("CViewTitleBarLine", "--titlebar-line"),
        ("CViewPanelFill", "--panel"),
        ("CViewOverlayFill", "--overlay"),
        ("CViewQuickFill", "--quickbg"),
        ("CViewQuickStroke", "--quickline"),
        ("CViewCoverFill", "--coverbg"),
        ("CViewCoverGlyph", "--coverfg"),
        ("CViewChipFill", "--chipbg"),
        ("CViewChipFill2", "--chipbg2"),
        ("CViewNavText", "--nav"),
        ("CViewNavLabel", "--navlabel"),
        ("CViewToolText", "--tool"),
        ("CViewMutedText", "--muted"),
        ("CViewOverlayStroke", "--overlay-line"),
        ("CViewChipStroke", "--line"),
        ("CViewInputFill", "--input"),
        ("CViewSuggestFill", "--sugg"),
        ("CViewSuggestStroke", "--sugg-line"), // .settings-row button 与 AI 浮窗输入框的描边
        ("CViewSuggestHoverStroke", "#8d5b66"), // .suggestions button:hover 的描边(AI 浮窗建议键)
        ("CViewGlassFill", "--bubble"),
        ("CViewHairline", "--line"),
        ("CViewTrackLine", "--trackline"),
        ("CViewRowHover", "--hover"),
        ("CViewRowSelectedFill", "--accent-soft"),
        ("CViewPlayerBarFill", "--playerbg"),
        ("CViewPlayerBarLine", "--player-line"),
        ("CViewBarTrack", "--bar-track"),
        ("CViewAccentSoft", "--accent-soft"),
        ("CViewAccentBadgeSoft", "#e8557033"), // .track .thumb .eq 播放中徽标的底(深浅同值)
        ("CViewAccentStroke", "#8d4a58"), // .chip.active 的描边
        ("CViewRowSelectedStroke", "#8d4a58"),
        ("CViewFocusStroke", "dark:#a04858|light:#c92846"), // .search input:focus 的描边(浅色原型改 var(--accent))
        ("CViewNumFill", "dark:#777f8c|light:--navlabel"), // .track .num(浅色改为变量 navlabel)
        ("CViewLyricMuted", "dark:#717986|light:--navlabel"), // .lyric-muted(浅色改为变量 navlabel)
        ("CViewToastFill", "dark:#ffd7e0|light:#3a1220"), // .toast(浅色反过来)
        ("CViewToastText", "dark:#3a1220|light:#ffd7e0"),
        ("CViewChatUserFill", "#4a2c33"), // .bubble.user(浅色没有覆盖,深浅同值)
        ("CViewChatUserText", "#fdeef1"), // .bubble.user 的字
        ("CViewAccentContrast", "#2b0c13"), // accent 底上的字:发送键 / 结果卡的播放键(--accent-contrast,浅色没有覆盖)
        ("CViewAiResultFill", "dark:#2b2026|light:#fdf1f4"), // .ai-result
        ("CViewAiResultStroke", "dark:#46323a|light:#ecd2da"),
        ("CViewAiResultArtText", "#f7e3ea"), // .result-art 的字形(浅色没有覆盖,深浅同值)
    ];

    // 渐变画刷:键 → 各渐变点的取值来源(原型写死的字面量,深浅同值)。
    private static readonly (string Brush, string[] Stops)[] GradientBrushes =
    [
        ("CViewAiResultArt", ["#8b5b68", "#2e2529"]), // .result-art 的 135° 渐变
    ];

    [Theory]
    [InlineData("Dark", ":root")]
    [InlineData("Light", @"body\.light")]
    public void SolidBrushes_MatchPrototype(string theme, string selector)
    {
        var palette = PaletteOf(theme);
        var variables = PrototypeStyleSheet.VariablesOf(selector);

        foreach (var (brush, source) in SolidBrushes)
        {
            Assert.True(palette.TryGetValue(brush, out var color), $"调色板 {theme} 里没有画刷 {brush}");
            Assert.Equal(Resolve(source, theme, variables), color, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public void GradientBrushes_MatchPrototype(string theme)
    {
        var palette = ThemeDictionary(theme).Elements(Avalonia + "LinearGradientBrush")
            .ToDictionary(
                brush => (string)brush.Attribute(Xml + "Key")!,
                brush => brush.Elements(Avalonia + "GradientStop")
                    .Select(stop => (string)stop.Attribute("Color")!).ToArray());

        foreach (var (brush, stops) in GradientBrushes)
        {
            Assert.True(palette.TryGetValue(brush, out var actual), $"调色板 {theme} 里没有渐变画刷 {brush}");
            Assert.Equal(stops.Select(PrototypeStyleSheet.Argb).Select(s => s.ToUpperInvariant()),
                actual.Select(c => c.ToUpperInvariant()));
        }
    }

    [Fact]
    public void DarkAndLight_DeclareTheSameKeys()
    {
        var dark = BrushKeys("Dark");
        var light = BrushKeys("Light");

        Assert.Equal(dark, light); // 切主题时不能有画刷一边有一边没有
    }

    /// <summary>画刷取值来源 → 期望色值(Avalonia 色序)。</summary>
    private static string Resolve(string source, string theme, Dictionary<string, string> variables)
    {
        var parts = source.Split('|');
        var part = parts.Length == 2 ? parts[theme == "Dark" ? 0 : 1] : source;
        var picked = part[(part.IndexOf(':') + 1)..];
        return PrototypeStyleSheet.Argb(picked.StartsWith("--") ? variables[picked] : picked);
    }

    private static readonly XNamespace Xml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Avalonia = "https://github.com/avaloniaui";

    /// <summary>调色板某套主题的字典。</summary>
    private static XElement ThemeDictionary(string theme) =>
        XDocument.Load(Path.Combine(ProductContractTests.FindRepoRoot(), PalettePath)).Descendants(Avalonia + "ResourceDictionary")
            .Single(d => (string?)d.Attribute(Xml + "Key") == theme);

    /// <summary>调色板某套主题里的 SolidColorBrush(键 → 色值文本)。</summary>
    private static Dictionary<string, string> PaletteOf(string theme) =>
        ThemeDictionary(theme).Elements(Avalonia + "SolidColorBrush")
            .ToDictionary(b => (string)b.Attribute(Xml + "Key")!, b => (string)b.Attribute("Color")!);

    /// <summary>调色板某套主题里全部画刷(纯色 / 线性渐变 / 径向渐变)的键,已排序。</summary>
    private static List<string> BrushKeys(string theme) =>
        ThemeDictionary(theme).Elements()
            .Where(e => e.Name.LocalName.EndsWith("Brush", StringComparison.Ordinal))
            .Select(e => (string)e.Attribute(Xml + "Key")!)
            .OrderBy(k => k)
            .ToList();
}
