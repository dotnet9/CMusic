using System.Globalization;
using CMusic.Modules.Music.Views.Converters;
using Xunit;

namespace CMusic.Modules.Music.Tests.Views;

/// <summary>比例转换器:尺寸乘以参数比例(正方形卡片里定内圆 / 唱盘)。</summary>
public sealed class RatioConverterTests
{
    private readonly RatioConverter _converter = new();

    [Theory]
    [InlineData(447.0, "0.74", 330.78)]
    [InlineData(447.0, "0.9", 402.3)]
    [InlineData(200.0, "1", 200)]
    [InlineData(0.0, "0.4", 0)]
    public void Convert_MultipliesByTheRatio(double size, string ratio, double expected)
    {
        Assert.Equal(expected, (double)_converter.Convert(size, typeof(double), ratio, CultureInfo.InvariantCulture)!, 2);
    }

    [Theory]
    [InlineData(447.0, "abc")]
    [InlineData(447.0, null)]
    [InlineData("wide", "0.5")]
    public void Convert_BadInput_FallsBackToZero(object? value, object? parameter)
    {
        Assert.Equal(0.0, _converter.Convert(value, typeof(double), parameter, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ConvertBack_IsNotSupported()
    {
        Assert.Throws<NotSupportedException>(() =>
            _converter.ConvertBack(10.0, typeof(double), "0.5", CultureInfo.InvariantCulture));
    }
}
