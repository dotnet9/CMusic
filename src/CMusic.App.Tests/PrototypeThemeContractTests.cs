using System.Text.RegularExpressions;
using CMusic.App.Themes;
using CMusic.Shell.Product;
using Xunit;

namespace CMusic.App.Tests;

/// <summary>
/// 主题与原型的一致性契约:CMusicThemePreset 的每个令牌常量都必须等于 design/CMusic.html 里对应的 CSS 变量
/// (深色取 :root,浅色取 body.light),产品的强调色与默认外观必须与原型一致——原型是唯一事实源。
/// </summary>
public sealed class PrototypeThemeContractTests
{
    [Fact]
    public void DarkTokens_MatchPrototypeRootVariables()
    {
        var root = PrototypeStyleSheet.VariablesOf(":root");

        Assert.Equal(PrototypeStyleSheet.Argb(root["--bg"]), CMusicThemePreset.Background, IgnoreCase);
        Assert.Equal(root["--panel"], CMusicThemePreset.Surface, IgnoreCase);
        Assert.Equal(root["--panel2"], CMusicThemePreset.SurfaceRaised, IgnoreCase);
        Assert.Equal(root["--sidebar"], CMusicThemePreset.SurfaceMuted, IgnoreCase);
        Assert.Equal(root["--bg-outer"], CMusicThemePreset.BackgroundOuter, IgnoreCase);
        Assert.Equal(root["--text"], CMusicThemePreset.Foreground, IgnoreCase);
        Assert.Equal(root["--muted"], CMusicThemePreset.TextSecondary, IgnoreCase);
        Assert.Equal(root["--navlabel"], CMusicThemePreset.TextMuted, IgnoreCase);
        Assert.Equal(root["--line"], CMusicThemePreset.Border, IgnoreCase);
        Assert.Equal(root["--trackline"], CMusicThemePreset.BorderSubtle, IgnoreCase);
        Assert.Equal(root["--frame-line"], CMusicThemePreset.BorderStrong, IgnoreCase);
        Assert.Equal(root["--accent-contrast"], CMusicThemePreset.AccentContrast, IgnoreCase);
        Assert.Equal(PrototypeStyleSheet.Argb(root["--hover"]), CMusicThemePreset.Hover, IgnoreCase);
        Assert.Equal(root["--ctrl"], CMusicThemePreset.ControlGlyph, IgnoreCase);
        Assert.Equal(root["--warm"], CMusicThemePreset.Warm, IgnoreCase);
        Assert.Equal(root["--accent-soft"],
            PrototypeStyleSheet.Rgba("#" + CMusicThemePreset.AccentSoftAlpha + CMusicThemePreset.AccentHex.TrimStart('#')),
            IgnoreCase);
    }

    [Fact]
    public void LightTokens_MatchPrototypeLightVariables()
    {
        var light = PrototypeStyleSheet.VariablesOf(@"body\.light");

        Assert.Equal(light["--bg"], CMusicThemePreset.LightBackground, IgnoreCase);
        Assert.Equal(light["--panel"], CMusicThemePreset.LightSurface, IgnoreCase);
        Assert.Equal(light["--panel2"], CMusicThemePreset.LightSurfaceRaised, IgnoreCase);
        Assert.Equal(light["--titlebar"], CMusicThemePreset.LightSurfaceMuted, IgnoreCase);
        Assert.Equal(light["--bg-outer"], CMusicThemePreset.LightBackgroundOuter, IgnoreCase);
        Assert.Equal(light["--text"], CMusicThemePreset.LightForeground, IgnoreCase);
        Assert.Equal(light["--muted"], CMusicThemePreset.LightTextSecondary, IgnoreCase);
        Assert.Equal(light["--navlabel"], CMusicThemePreset.LightTextMuted, IgnoreCase);
        Assert.Equal(light["--line"], CMusicThemePreset.LightBorder, IgnoreCase);
        Assert.Equal(light["--trackline"], CMusicThemePreset.LightBorderSubtle, IgnoreCase);
        Assert.Equal(light["--frame-line"], CMusicThemePreset.LightBorderStrong, IgnoreCase);
        Assert.Equal(light["--accent-text"], CMusicThemePreset.LightAccentText, IgnoreCase);
        Assert.Equal(PrototypeStyleSheet.Argb(light["--hover"]), CMusicThemePreset.LightHover, IgnoreCase);
        Assert.Equal(light["--ctrl"], CMusicThemePreset.LightControlGlyph, IgnoreCase);
        Assert.Equal(light["--accent-soft"],
            PrototypeStyleSheet.Rgba("#" + CMusicThemePreset.LightAccentSoftAlpha
                                     + CMusicThemePreset.LightAccentText.TrimStart('#')),
            IgnoreCase);
    }

    [Fact]
    public void Accent_MatchesProductManifestAndPrototype()
    {
        var product = Product();

        Assert.Equal(product.AccentHex, CMusicThemePreset.AccentHex, IgnoreCase);
        Assert.Equal(PrototypeStyleSheet.VariablesOf(":root")["--accent"], CMusicThemePreset.AccentHex, IgnoreCase);
    }

    [Fact]
    public void DefaultAppearance_FollowsPrototypeBody()
    {
        // 原型 <body> 不带 light 类 = 默认深色;主题只在设置页「外观」中切换,初始文案也是「深色」。
        var body = Regex.Match(PrototypeStyleSheet.Markup, "<body[^>]*>").Value;

        Assert.True(body.Length > 0, "原型里找不到 <body>");
        Assert.DoesNotContain("light", body);
        Assert.Equal("dark", Product().DefaultAppearance);
    }

    private static readonly StringComparer IgnoreCase = StringComparer.OrdinalIgnoreCase;

    private static CMusic.Shell.ViewModels.ShellProduct Product() => ShellProductFileLoader.FromJson(
        File.ReadAllText(Path.Combine(ProductContractTests.FindRepoRoot(), "brand", "cmusic", "product.json")));
}
