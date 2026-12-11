using System.Globalization;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>
/// 设置网格的列数(原型 .settings-grid 两列;窗口宽不超过 1050px 时落成单列)。
/// </summary>
public sealed class SettingsColumnsConverter : IValueConverter
{
    /// <summary>原型的窄窗断点。</summary>
    public const double Breakpoint = 1050;

    public const int WideColumns = 2;

    public const int NarrowColumns = 1;

    /// <summary>某窗口宽度下的列数。</summary>
    public static int OfWidth(double windowWidth) => windowWidth > Breakpoint ? WideColumns : NarrowColumns;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        OfWidth(value is double width ? width : double.MaxValue);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
