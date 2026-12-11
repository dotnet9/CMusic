using System.Globalization;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>
/// 根据窗口宽度选择网格列数,对应 CMusic 原型的媒体查询断点。
/// 参数格式:宽档列数,中档列数,窄档列数|中档断点,窄档断点。
/// </summary>
public sealed class ResponsiveColumnsConverter : IValueConverter
{
    public const double DefaultMediumBreakpoint = 1050;
    public const double DefaultNarrowBreakpoint = 700;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not double width || parameter is not string text)
            return 1;

        var sections = text.Split('|', StringSplitOptions.TrimEntries);
        var columns = sections[0].Split(',', StringSplitOptions.TrimEntries);
        if (columns.Length != 3 ||
            !int.TryParse(columns[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var wide) ||
            !int.TryParse(columns[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var medium) ||
            !int.TryParse(columns[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var narrow) ||
            wide < 1 || medium < 1 || narrow < 1)
            return 1;

        var mediumBreakpoint = DefaultMediumBreakpoint;
        var narrowBreakpoint = DefaultNarrowBreakpoint;
        if (sections.Length > 1)
        {
            var thresholds = sections[1].Split(',', StringSplitOptions.TrimEntries);
            if (thresholds.Length != 2 ||
                !double.TryParse(thresholds[0], NumberStyles.Float, CultureInfo.InvariantCulture, out mediumBreakpoint) ||
                !double.TryParse(thresholds[1], NumberStyles.Float, CultureInfo.InvariantCulture, out narrowBreakpoint) ||
                mediumBreakpoint <= narrowBreakpoint)
                return 1;
        }

        return width <= narrowBreakpoint ? narrow :
            width <= mediumBreakpoint ? medium : wide;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
