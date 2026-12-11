using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TKCode.Arc;

namespace CMusic.Modules.Music.Views.Ai;

/// <summary>
/// 让 Arc Markdown 像 CSS 的 max-width 气泡那样「内容多宽就多宽,到上限为止」:Markdown 控件量出来的宽度永远是可用宽度
/// (里面的排版是撑满的),气泡于是不管正文多短都撑满;原型 .bubble 是贴着内容的。
/// 做法:正文排好(DocumentReady)后先解除旧的宽度限制,等这一帧排版走完,把正文块的自然宽度写成 Markdown 的 MaxWidth。
/// 不要走 LayoutUpdated:它只在有点击、滚动这类触发了排版的时候才轮到,回调里改布局会让随后的点击落在过期坐标上。
/// </summary>
public static class HugMarkdown
{
    public static readonly AttachedProperty<bool> ContentProperty =
        AvaloniaProperty.RegisterAttached<Markdown, bool>("Content", typeof(HugMarkdown));

    static HugMarkdown()
    {
        ContentProperty.Changed.AddClassHandler<Markdown>((markdown, change) =>
        {
            markdown.DocumentReady -= OnDocumentReady;
            if (change.NewValue is true)
            {
                markdown.DocumentReady += OnDocumentReady;
            }
        });
    }

    public static bool GetContent(Markdown markdown) => markdown.GetValue(ContentProperty);

    public static void SetContent(Markdown markdown, bool value) => markdown.SetValue(ContentProperty, value);

    private static void OnDocumentReady(object? sender, EventArgs e)
    {
        var markdown = (Markdown)sender!;
        markdown.ClearValue(Layoutable.MaxWidthProperty); // 新正文按不设限排,量出来的才是它的自然宽度
        Dispatcher.UIThread.Post(() => Apply(markdown), DispatcherPriority.Background); // 排在渲染(排版)之后
    }

    private static void Apply(Markdown markdown)
    {
        var natural = NaturalWidth(markdown);
        if (natural > 0)
        {
            markdown.SetValue(Layoutable.MaxWidthProperty, natural + 1); // 留 1px 余量,免得刚好压线折行
        }
    }

    /// <summary>
    /// Markdown 的可视树自上而下是「撑满的容器 → 正文块」:容器量出来永远是可用宽度,正文块才是各自的自然宽度。
    /// 所以顺着深度优先的顺序往下走,走到第一个比父节点窄的节点,它和它的兄弟(同一个父节点下的各个正文块)里最宽的就是正文宽度;
    /// 一路都一样宽,说明正文长到折行了,宽度就是可用宽度。正文是 StreamMark 自己画的(不是 TextBlock),所以只认形状不认类型。
    /// </summary>
    private static double NaturalWidth(Control markdown)
    {
        var blocksParent = markdown;
        foreach (var node in markdown.GetVisualDescendants().OfType<Control>())
        {
            if (node.DesiredSize.Width < blocksParent.DesiredSize.Width - 0.5)
            {
                break; // 到了正文块这一层
            }

            blocksParent = node;
        }

        var blocks = blocksParent.GetVisualChildren().OfType<Control>().ToList();
        return blocks.Count == 0
            ? blocksParent.DesiredSize.Width
            : blocks.Max(block => block.DesiredSize.Width);
    }
}
