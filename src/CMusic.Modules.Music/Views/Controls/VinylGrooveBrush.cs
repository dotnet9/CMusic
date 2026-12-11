using Avalonia;
using Avalonia.Media;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 唱盘纹路画刷(原型的 repeating-radial-gradient:一圈 4px = 2px 暗纹 → 1px 过渡 → 1px 亮纹)。
/// Avalonia 没有重复渐变:按盘面半径把一圈圈色标铺满(半径取典型尺寸,盘面尺寸变了纹路随之等比缩放,看不出差别)。
/// </summary>
public static class VinylGrooveBrush
{
    /// <summary>播放页唱盘(.vinyl-disc,#141719 / #333a3a):封面圆芯盖住的中心区(约 0.42R 以内)不铺纹路。</summary>
    public static RadialGradientBrush Player { get; } = Build(radiusPx: 165, grooveStart: 0.42, dark: "#141719", light: "#333A3A");

    /// <summary>首页精选唱盘(.disc,定宽 180px,#15191a / #303638):纹路从圆心铺到边。</summary>
    public static RadialGradientBrush Feature { get; } = Build(radiusPx: 90, grooveStart: 0, dark: "#15191A", light: "#303638");

    private static RadialGradientBrush Build(double radiusPx, double grooveStart, string dark, string light)
    {
        var darkColor = Color.Parse(dark);
        var lightColor = Color.Parse(light);
        var period = 4.0 / radiusPx; // 一圈 4px 占盘面半径的比例
        var stops = new GradientStops();
        if (grooveStart > 0)
        {
            stops.Add(new GradientStop(darkColor, 0)); // 圆芯底下是暗底
        }

        for (var offset = grooveStart; offset < 1.0; offset += period)
        {
            var end = Math.Min(1.0, offset + period);
            stops.Add(new GradientStop(darkColor, offset));
            stops.Add(new GradientStop(darkColor, Math.Min(end, offset + period * 0.5)));
            stops.Add(new GradientStop(lightColor, Math.Min(end, offset + period * 0.75)));
            stops.Add(new GradientStop(lightColor, end));
        }

        return new RadialGradientBrush { GradientStops = stops };
    }
}
