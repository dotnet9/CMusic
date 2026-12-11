using System.Globalization;
using CMusic.Modules.Music.Views.Converters;
using Xunit;

namespace CMusic.Modules.Music.Tests.Views;

/// <summary>流式字号 = clamp(下限, 窗口宽 × 比例, 上限),对应原型的 clamp(min, Nvw, max)。</summary>
public sealed class ClampSizeConverterTests
{
    private readonly ClampSizeConverter _converter = new();

    [Theory]
    [InlineData(900, 28)] // 窄窗取下限
    [InlineData(1100, 33)]
    [InlineData(1200, 36)]
    [InlineData(1400, 40)] // 宽窗取上限
    [InlineData(1920, 40)]
    public void Convert_ClampsTheViewportRatio(double width, double expected)
    {
        var size = Assert.IsType<double>(_converter.Convert(width, typeof(double), "28,0.03,40", CultureInfo.InvariantCulture));

        Assert.Equal(expected, size, 3);
    }

    [Theory]
    [InlineData(1400.0, "28,0.03")] // 少一段
    [InlineData(1400.0, "28,abc,40")]
    [InlineData(1400.0, null)]
    [InlineData("wide", "28,0.03,40")]
    public void Convert_BadInput_FallsBackToInheritedSize(object? value, object? parameter)
    {
        Assert.True(double.IsNaN(Assert.IsType<double>(_converter.Convert(value, typeof(double), parameter, CultureInfo.InvariantCulture))));
    }

    [Fact]
    public void ConvertBack_IsNotSupported()
    {
        Assert.Throws<NotSupportedException>(() =>
            _converter.ConvertBack(10.0, typeof(double), "28,0.03,40", CultureInfo.InvariantCulture));
    }
}
