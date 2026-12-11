using CMusic.Modules.Music.Views.Controls;
using Xunit;

namespace CMusic.Modules.Music.Tests.Views;

/// <summary>细进度条的落点换算:按比例落在量程内,两端钳制,宽度未定回落到最小值。</summary>
public sealed class ThinBarTests
{
    [Theory]
    [InlineData(0, 100, 0, 1000, 0)] // 轨道最左 = 最小值
    [InlineData(50, 100, 0, 1000, 500)]
    [InlineData(25, 100, 20, 40, 25)] // 非零起点按量程比例
    [InlineData(100, 100, 0, 1000, 1000)]
    [InlineData(140, 100, 0, 1000, 1000)] // 超出右端钳到最大值
    [InlineData(-8, 100, 0, 1000, 0)] // 超出左端钳到最小值
    [InlineData(60, 0, 0, 1000, 0)] // 宽度未定
    public void ValueAt_MapsThePointIntoTheRange(double x, double width, double minimum, double maximum, double expected)
    {
        Assert.Equal(expected, ThinBar.ValueAt(x, width, minimum, maximum), 6);
    }
}
