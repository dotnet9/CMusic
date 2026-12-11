using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>把「离底多少」摊成只有下边的 Thickness(Thickness 里不能混字面量与绑定,所以边距里绑着数的那一边走这里)。</summary>
public sealed class BottomMarginConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double bottom ? new Thickness(0, 0, 0, bottom) : default(Thickness);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
