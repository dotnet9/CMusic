using Avalonia;
using CMusic.Modules.Music.Views.Converters;
using Xunit;

namespace CMusic.Modules.Music.Tests.Views;

/// <summary>两个只管「数 → 边距」的换算器:留白数摊到左右两边、离底数摊到下边(Thickness 里不能混字面量与绑定)。</summary>
public sealed class LayoutMarginConverterTests
{
    [Fact]
    public void HorizontalPadding_PutsTheNumberOnBothSides()
    {
        var converter = new HorizontalPaddingConverter();

        Assert.Equal(new Thickness(16, 0, 16, 0), converter.Convert(16.0, typeof(Thickness), null!, null!));
    }

    [Fact]
    public void HorizontalPadding_WithoutANumber_GivesNoMargin()
    {
        var converter = new HorizontalPaddingConverter();

        Assert.Equal(default(Thickness), converter.Convert(AvaloniaProperty.UnsetValue, typeof(Thickness), null!, null!));
    }

    [Fact]
    public void BottomMargin_PutsTheNumberUnderneath()
    {
        var converter = new BottomMarginConverter();

        Assert.Equal(new Thickness(0, 0, 0, 142), converter.Convert(142.0, typeof(Thickness), null!, null!));
    }

    [Fact]
    public void BottomMargin_WithoutANumber_GivesNoMargin()
    {
        var converter = new BottomMarginConverter();

        Assert.Equal(default(Thickness), converter.Convert(AvaloniaProperty.UnsetValue, typeof(Thickness), null!, null!));
    }
}
