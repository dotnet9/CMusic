using System.Globalization;
using CMusic.Modules.Music.Views.Converters;
using Xunit;

namespace CMusic.Modules.Music.Tests.Views;

/// <summary>网格列数跟随原型断点切换,避免固定列数挤压窄窗。</summary>
public sealed class ResponsiveColumnsConverterTests
{
    private readonly ResponsiveColumnsConverter _converter = new();

    [Theory]
    [InlineData(1400, "4,2,2|1050,700", 4)]
    [InlineData(1000, "4,2,2|1050,700", 2)]
    [InlineData(700, "4,2,2|1050,700", 2)]
    [InlineData(680, "5,3,2|1050,700", 2)]
    [InlineData(980, "4,2,2|950,700", 4)]
    [InlineData(940, "4,2,2|950,700", 2)]
    [InlineData(680, "4,4,2|1050,700", 2)]
    public void Convert_UsesResponsiveBreakpoints(double width, string parameter, int expected)
    {
        Assert.Equal(expected, _converter.Convert(width, typeof(int), parameter, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(1400, "4,2|1050,700")]
    [InlineData(1400, "4,2,0|1050,700")]
    [InlineData(1400, "4,2,2|700,1050")]
    [InlineData("wide", "4,2,2|1050,700")]
    [InlineData(1400, null)]
    public void Convert_InvalidInput_FallsBackToOneColumn(object? value, object? parameter)
    {
        Assert.Equal(1, _converter.Convert(value, typeof(int), parameter, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ConvertBack_IsNotSupported()
    {
        Assert.Throws<NotSupportedException>(() =>
            _converter.ConvertBack(4, typeof(double), "4,2,2|1050,700", CultureInfo.InvariantCulture));
    }
}
