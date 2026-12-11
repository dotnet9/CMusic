using System.Globalization;
using Avalonia.Data.Converters;

namespace CMusic.Modules.Music.Views.Converters;

/// <summary>
/// 流式字号(原型 clamp(min, Nvw, max)):参数写成「下限,比例,上限」,如 "28,0.03,40" = clamp(28px, 3vw, 40px);
/// 取值随窗口宽度变,窄窗不小于下限、宽窗不超过上限。
/// </summary>
public sealed class ClampSizeConverter : IValueConverter
{
    public static double Clamp(double width, double min, double ratio, double max) =>
        Math.Clamp(width * ratio, min, max);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var parts = (parameter as string)?.Split(',');
        if (value is not double width || parts is not { Length: 3 }
            || !TryNumber(parts[0], out var min)
            || !TryNumber(parts[1], out var ratio)
            || !TryNumber(parts[2], out var max))
        {
            return double.NaN; // 拿不到窗口宽度 / 参数不成形:字号回落到继承值
        }

        return Clamp(width, min, ratio, max);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static bool TryNumber(string text, out double number) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
}
