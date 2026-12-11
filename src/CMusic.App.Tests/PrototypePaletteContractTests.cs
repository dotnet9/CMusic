using System.Text.RegularExpressions;
using System.Xml.Linq;
using CMusic.App.Themes;
using Xunit;

namespace CMusic.App.Tests;

/// <summary>
/// 品牌画刷字典(CMusicPalette.axaml)与原型的一致性契约:深浅两套里每个映射到原型变量的画刷,
/// 色值都必须等于 design/CMusic.html 里对应的 CSS 变量(深色取 :root,浅色取 body.light);
/// 原型写死的字面量(芯片当前态描边、搜索聚焦描边、toast 配色)按原型的深浅规则比。
/// </summary>
public sealed class PrototypePaletteContractTests
{
    private const string PalettePath = "src/CMusic.App/Themes/CMusicPalette.axaml";

    // 画刷键 → 取值来源:以 -- 开头的是原型变量名;以 # 开头的是原型写死的字面量(深浅同值);
    // "dark:…|light:…" 的是原型对深浅各写了一份的。
    private static readonly (string Brush, string Source)[] SolidBrushes =
    [
        ("CMusicSidebarFill", "--sidebar"),
        ("CMusicTitleBarFill", "--titlebar"),
        ("CMusicTitleBarLine", "--titlebar-line"),
        ("CMusicPanelFill", "--panel"),
        ("CMusicOverlayFill", "--overlay"),
        ("CMusicQuickFill", "--quickbg"),
        ("CMusicQuickStroke", "--quickline"),
        ("CMusicCoverFill", "--coverbg"),
        ("CMusicCoverGlyph", "--coverfg"),
        ("CMusicChipFill", "--chipbg"),
        ("CMusicChipFill2", "--chipbg2"),
        ("CMusicNavText", "--nav"),
        ("CMusicNavLabel", "--navlabel"),
        ("CMusicToolText", "--tool"),
        ("CMusicMutedText", "--muted"),
        ("CMusicOverlayStroke", "--overlay-line"),
        ("CMusicChipStroke", "--line"),
        ("CMusicInputFill", "--input"),
        ("CMusicSuggestFill", "--sugg"),
        ("CMusicSuggestStroke", "--sugg-line"), // .settings-row button 与 AI 浮窗输入框的描边
        ("CMusicSuggestHoverStroke", "#8d5b66"), // .suggestions button:hover 的描边(AI 浮窗建议键)
        ("CMusicGlassFill", "--bubble"),
        ("CMusicHairline", "--line"),
        ("CMusicTrackLine", "--trackline"),
        ("CMusicRowHover", "--hover"),
        ("CMusicRowSelectedFill", "--accent-soft"),
        ("CMusicPlayerBarFill", "--playerbg"),
        ("CMusicPlayerBarLine", "--player-line"),
        ("CMusicBarTrack", "--bar-track"),
        ("CMusicAccentSoft", "--accent-soft"),
        ("CMusicAccentBadgeSoft", "#e8557033"), // .track .thumb .eq 播放中徽标的底(深浅同值)
        ("CMusicAccentStroke", "#8d4a58"), // .chip.active 的描边
        ("CMusicRowSelectedStroke", "#8d4a58"),
        ("CMusicFocusStroke", "dark:#a04858|light:#c92846"), // .search input:focus 的描边(浅色原型改 var(--accent))
        ("CMusicNumFill", "dark:#777f8c|light:--navlabel"), // .track .num(浅色改为变量 navlabel)
        ("CMusicLyricMuted", "dark:#717986|light:--navlabel"), // .lyric-muted(浅色改为变量 navlabel)
        ("CMusicToastFill", "dark:#ffd7e0|light:#3a1220"), // .toast(浅色反过来)
        ("CMusicToastText", "dark:#3a1220|light:#ffd7e0"),
        ("CMusicChatUserFill", "#4a2c33"), // .bubble.user(浅色没有覆盖,深浅同值)
        ("CMusicChatUserText", "#fdeef1"), // .bubble.user 的字
        ("CMusicAccentContrast", "#2b0c13"), // accent 底上的字:发送键 / 结果卡的播放键(--accent-contrast,浅色没有覆盖)
        ("CMusicAiResultFill", "dark:#2b2026|light:#fdf1f4"), // .ai-result
        ("CMusicAiResultStroke", "dark:#46323a|light:#ecd2da"),
        ("CMusicAiResultArtText", "#f7e3ea"), // .result-art 的字形(浅色没有覆盖,深浅同值)
    ];

    // 渐变画刷:键 → 各渐变点的取值来源(原型写死的字面量,深浅同值)。
    private static readonly (string Brush, string[] Stops)[] GradientBrushes =
    [
        ("CMusicAiResultArt", ["#8b5b68", "#2e2529"]), // .result-art 的 135° 渐变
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
