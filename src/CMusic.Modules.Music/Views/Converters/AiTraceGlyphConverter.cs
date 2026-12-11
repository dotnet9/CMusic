using System.Globalization;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>执行轨迹开关的字形:收起 ▸、展开 ▾。</summary>
public sealed class AiTraceGlyphConverter : IValueConverter
{
    public static readonly AiTraceGlyphConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? "▾" : "▸";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
