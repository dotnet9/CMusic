using Avalonia;
using Avalonia.Controls;

namespace CMusic.Modules.Music.Views.Settings.Controls;

/// <summary>
/// 设置网格(原型 .settings-grid:grid-template-columns:repeat(2,minmax(0,1fr));gap:14px)。
/// 定列数,从左到右、从上到下排;每一行的高度取该行最高的那张卡,卡在自己的格里撑满——与 CSS Grid 一致。
/// 不用 UniformGrid:它的格子尺寸取全部子项的最大值,一张高卡会把每一行都撑到一样高,小卡底下留一大截空白。
/// 不可见的子项不占格(随库的卡没开库时不留洞)。
/// </summary>
public sealed class SettingsGrid : Panel
{
    public static readonly StyledProperty<int> ColumnsProperty =
        AvaloniaProperty.Register<SettingsGrid, int>(nameof(Columns), 2);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<SettingsGrid, double>(nameof(Spacing), 14);

    // 列数 / 间距一变,整块网格要重新量排(窗口变窄落单列就靠它)。
    static SettingsGrid()
    {
        AffectsMeasure<SettingsGrid>(ColumnsProperty, SpacingProperty);
    }

    /// <summary>列数(原型:窗口宽不超过 1050 落单列,否则两列)。</summary>
    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    /// <summary>列间距与行间距(原型 gap)。</summary>
    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = Math.Max(1, Columns);
        var spacing = Spacing;
        var children = VisibleChildren().ToList();
        var unlimited = double.IsInfinity(availableSize.Width);
        var cellWidth = unlimited ? double.PositiveInfinity : CellWidth(availableSize.Width, columns, spacing);

        // 按格宽量:窄了文字会折行、卡会变高,量的时候就得按将来的格宽算。
        var cell = new Size(cellWidth, double.PositiveInfinity);
        double height = 0;
        double rowHeight = 0;
        var column = 0;
        var rows = 0;
        foreach (var child in children)
        {
            child.Measure(cell);
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            if (++column == columns)
            {
                height += rowHeight;
                rowHeight = 0;
                column = 0;
                rows++;
            }
        }

        if (column > 0)
        {
            height += rowHeight; // 最后一行没排满
            rows++;
        }

        height += spacing * Math.Max(0, rows - 1);
        var width = !unlimited ? availableSize.Width
            : children.Count == 0 ? 0 : children.Max(child => child.DesiredSize.Width) * columns + spacing * (columns - 1);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Math.Max(1, Columns);
        var spacing = Spacing;
        var children = VisibleChildren().ToList();
        var cellWidth = CellWidth(finalSize.Width, columns, spacing);
        var y = 0d;
        for (var start = 0; start < children.Count; start += columns)
        {
            var count = Math.Min(columns, children.Count - start);
            var rowHeight = 0d;
            for (var slot = 0; slot < count; slot++)
            {
                rowHeight = Math.Max(rowHeight, children[start + slot].DesiredSize.Height);
            }

            for (var slot = 0; slot < count; slot++)
            {
                children[start + slot].Arrange(new Rect(slot * (cellWidth + spacing), y, cellWidth, rowHeight));
            }

            y += rowHeight + spacing;
        }

        return new Size(finalSize.Width, children.Count == 0 ? 0 : y - spacing);
    }

    private IEnumerable<Control> VisibleChildren() => Children.Where(child => child.IsVisible);

    /// <summary>格宽:可用宽度平分(扣掉列间距)。</summary>
    private static double CellWidth(double availableWidth, int columns, double spacing) =>
        Math.Max(0, (availableWidth - spacing * (columns - 1)) / columns);
}
