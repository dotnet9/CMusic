namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>标题栏联想层的最近关键词行:保留全词(ToolTip/点击提交),展示按原型截 4 字 + 「...」收尾。</summary>
public sealed class TitleSearchKeywordRow
{
    public TitleSearchKeywordRow(string keyword) => Keyword = keyword;

    /// <summary>完整关键词(ToolTip 显全,点击按它提交)。</summary>
    public string Keyword { get; }

    /// <summary>展示形态:超 4 字截 4 字 + 「...」收尾(原型定稿)。</summary>
    public string Display => Keyword.Length > 4 ? Keyword[..4] + "..." : Keyword;
}
