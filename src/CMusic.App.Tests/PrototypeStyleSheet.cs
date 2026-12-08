using System.Text.RegularExpressions;
using Xunit;

namespace CMusic.App.Tests;

/// <summary>
/// 原型样式表(design/CMusic.html)的读取口:取某个选择器块里声明的 CSS 变量,
/// 并把 CSS 的 8 位色(#RRGGBBAA)换成 Avalonia 色序(#AARRGGBB)——主题与画刷的契约测试共用。
/// </summary>
internal static class PrototypeStyleSheet
{
    private static readonly Lazy<string> Html = new(
        () => File.ReadAllText(Path.Combine(ProductContractTests.FindRepoRoot(), "design", "CMusic.html")));

    /// <summary>原型 HTML 全文。</summary>
    public static string Markup => Html.Value;

    /// <summary>
    /// 某选择器块声明的 CSS 变量(变量名 → 色值原文)。
    /// 同名块可能有多个(原型 body.light 有基线令牌与 warm-light refinement 两段):
    /// 按文档序合并、后者逐键覆盖——与浏览器 CSS 级联一致,取的是实际渲染值。
    /// </summary>
    public static Dictionary<string, string> VariablesOf(string selector)
    {
        var blocks = Regex.Matches(Markup, selector + @"\s*\{(?<body>[^}]*)\}", RegexOptions.Singleline);
        Assert.True(blocks.Count > 0, $"原型里找不到样式块 {selector}");
        var variables = new Dictionary<string, string>();
        foreach (Match block in blocks)
        {
            foreach (Match m in Regex.Matches(block.Groups["body"].Value, @"(?<name>--[\w-]+)\s*:\s*(?<value>#[0-9a-fA-F]{3,8})"))
            {
                variables[m.Groups["name"].Value] = m.Groups["value"].Value;
            }
        }

        return variables;
    }

    /// <summary>CSS 色值 → Avalonia 色值:8 位色由 #RRGGBBAA 换成 #AARRGGBB,6 位与更短的原样。</summary>
    public static string Argb(string css) => css.Length == 9
        ? "#" + css.Substring(7, 2) + css.Substring(1, 6)
        : css;

    /// <summary><see cref="Argb"/> 的逆换:Avalonia #AARRGGBB → CSS #RRGGBBAA。</summary>
    public static string Rgba(string argb) => "#" + argb.Substring(3, 6) + argb.Substring(1, 2);
}
