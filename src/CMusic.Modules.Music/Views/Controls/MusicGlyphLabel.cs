using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 「字形 + 文字」的键面(原型 .detail-actions:▶ 播放全部 / ♡ 收藏 / ⬇ 导出 M3U / 🗑 删除歌单)。
/// 字形是版面不是文案——不写进语言资源(同一个词还会当弹窗标题用),在这里和文字拼到一起。
/// </summary>
public sealed class MusicGlyphLabel : StackPanel
{
    public static readonly StyledProperty<string?> GlyphProperty =
        AvaloniaProperty.Register<MusicGlyphLabel, string?>(nameof(Glyph));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<MusicGlyphLabel, string?>(nameof(Text));

    /// <summary>字形的字号;不给(NaN)就跟键面文字一样大(▶ 这类几何字形要比文字小一号才齐)。</summary>
    public static readonly StyledProperty<double> GlyphFontSizeProperty =
        AvaloniaProperty.Register<MusicGlyphLabel, double>(nameof(GlyphFontSize), double.NaN);

    private readonly TextBlock _glyph = new() { VerticalAlignment = VerticalAlignment.Center };

    private readonly TextBlock _text = new() { VerticalAlignment = VerticalAlignment.Center };

    public MusicGlyphLabel()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        Children.Add(_glyph);
        Children.Add(_text);
    }

    public string? Glyph
    {
        get => GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public double GlyphFontSize
    {
        get => GetValue(GlyphFontSizeProperty);
        set => SetValue(GlyphFontSizeProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GlyphProperty)
        {
            _glyph.Text = change.GetNewValue<string?>();
        }
        else if (change.Property == TextProperty)
        {
            _text.Text = change.GetNewValue<string?>();
        }
        else if (change.Property == GlyphFontSizeProperty)
        {
            _glyph.FontSize = change.GetNewValue<double>();
        }
    }
}
