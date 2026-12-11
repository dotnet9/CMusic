using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>
/// 主区左右内边距(原型 main 的 padding 左右):把版式状态算好的留白数摊成只有左右两边的 Thickness。
/// 留白多少、按哪一档算在 <see cref="ViewModels.Shell.ShellLayoutState" />,这里只管数 → 边距。
/// </summary>
public sealed class HorizontalPaddingConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double padding ? new Thickness(padding, 0, padding, 0) : default(Thickness);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
