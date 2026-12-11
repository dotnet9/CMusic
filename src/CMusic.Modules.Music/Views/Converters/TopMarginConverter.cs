using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>把「离顶多少」摊成只有上边的 Thickness(分区标题的上间距随分区走,Thickness 里不能混字面量与绑定)。</summary>
public sealed class TopMarginConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double top ? new Thickness(10, top, 0, 0) : default(Thickness);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
