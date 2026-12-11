using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 原型式细进度条(.player .bar 与音量滑条):3px 轨道 + 品牌色已播段,可选圆点滑块。
/// 按下即写值、拖动持续写值(走 <see cref="RangeBase.Value" /> 的双向绑定);
/// 拖动起止各抛一个路由事件,宿主用它暂停 / 恢复播放进度回写(拖动期间不让播放进度把条拽回去)。
/// 版面只占轨道的 3px,命中区仍是上下各留手的 16px。
/// </summary>
public sealed class ThinBar : RangeBase
{
    private const double TrackHeight = 3;
    private const double ThumbSize = 10;
    private const double HitHeight = 16;

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<ThinBar, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> FillBrushProperty =
        AvaloniaProperty.Register<ThinBar, IBrush?>(nameof(FillBrush));

    public static readonly StyledProperty<bool> ShowThumbProperty =
        AvaloniaProperty.Register<ThinBar, bool>(nameof(ShowThumb));

    /// <summary>滑块底色;不设则沿用 <see cref="FillBrush" />(播放进度条用:原型 = 文字色圆点)。</summary>
    public static readonly StyledProperty<IBrush?> ThumbBrushProperty =
        AvaloniaProperty.Register<ThinBar, IBrush?>(nameof(ThumbBrush));

    /// <summary>滑块描边色(原型 = 品牌色 2px 环);不设则无描边(音量条同款纯色圆点)。</summary>
    public static readonly StyledProperty<IBrush?> ThumbStrokeBrushProperty =
        AvaloniaProperty.Register<ThinBar, IBrush?>(nameof(ThumbStrokeBrush));

    public static readonly RoutedEvent<RoutedEventArgs> DragStartedEvent =
        RoutedEvent.Register<ThinBar, RoutedEventArgs>(nameof(DragStarted), RoutingStrategies.Bubble);

    public static readonly RoutedEvent<RoutedEventArgs> DragCompletedEvent =
        RoutedEvent.Register<ThinBar, RoutedEventArgs>(nameof(DragCompleted), RoutingStrategies.Bubble);

    private readonly Border _track = new()
    {
        Height = TrackHeight,
        CornerRadius = new CornerRadius(TrackHeight),
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    private readonly Border _fill = new()
    {
        Height = TrackHeight,
        CornerRadius = new CornerRadius(TrackHeight),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    private readonly Border _thumb = new()
    {
        Width = ThumbSize,
        Height = ThumbSize,
        CornerRadius = new CornerRadius(ThumbSize / 2),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
    };

    private readonly Grid _root;
    private bool _dragging;

    public ThinBar()
    {
        // 命中区要「画得出来」才点得到:近乎全透明的底只为了让这层进入命中测试。
        _root = new Grid
        {
            Height = HitHeight,
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            Children = { _track, _fill, _thumb },
        };
        LogicalChildren.Add(_root);
        VisualChildren.Add(_root);
        Cursor = new Cursor(StandardCursorType.Hand);
        Focusable = true; // 进度条键盘(原型 role=slider):聚焦后 ←→/PageUp/Down/Home/End 走宿主挂的 KeyDown;音量条显式关掉

        // 滑块淡入淡出(原型 .bar i:after transition .16s):进度条悬停/拖动浮出,音量条常显。
        _thumb.Transitions = new Transitions
        {
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) },
        };

        PropertyChanged += OnPartChanged;
        PointerPressed += OnPressed;
        PointerMoved += OnMoved;
        PointerReleased += OnReleased;
        PointerCaptureLost += (_, _) => EndDrag();
        SyncBrushes();
        UpdateThumb();
    }

    /// <summary>轨道底色(原型 --bar-track)。</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>已播段与滑块的颜色(原型品牌色)。</summary>
    public IBrush? FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>是否显示圆点滑块(音量条显示;播放进度条原型只有色段,悬停才浮出滑块)。</summary>
    public bool ShowThumb
    {
        get => GetValue(ShowThumbProperty);
        set => SetValue(ShowThumbProperty, value);
    }

    /// <summary>滑块底色(不设沿用已播段色)。</summary>
    public IBrush? ThumbBrush
    {
        get => GetValue(ThumbBrushProperty);
        set => SetValue(ThumbBrushProperty, value);
    }

    /// <summary>滑块描边色(不设无描边)。</summary>
    public IBrush? ThumbStrokeBrush
    {
        get => GetValue(ThumbStrokeBrushProperty);
        set => SetValue(ThumbStrokeBrushProperty, value);
    }

    /// <summary>按下开始拖动(之后写入的值都算用户拖动)。</summary>
    public event EventHandler<RoutedEventArgs> DragStarted
    {
        add => AddHandler(DragStartedEvent, value);
        remove => RemoveHandler(DragStartedEvent, value);
    }

    /// <summary>松手结束拖动(把落点提交给播放器由宿主决定)。</summary>
    public event EventHandler<RoutedEventArgs> DragCompleted
    {
        add => AddHandler(DragCompletedEvent, value);
        remove => RemoveHandler(DragCompletedEvent, value);
    }

    /// <summary>横向落点换算成刻度值:钳到轨道两端,宽度未定 / 除零安全。</summary>
    public static double ValueAt(double x, double width, double minimum, double maximum)
    {
        if (width <= 0)
        {
            return minimum;
        }

        var ratio = Math.Clamp(x / width, 0, 1);
        return minimum + (maximum - minimum) * ratio;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _root.Measure(availableSize);
        return new Size(_root.DesiredSize.Width, TrackHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // 版面只报轨道高度:命中区以轨道为中线向上下外扩(容器不裁剪,照样点得到)。
        _root.Arrange(new Rect(0, (finalSize.Height - HitHeight) / 2, finalSize.Width, HitHeight));
        ArrangeParts(finalSize.Width);
        return finalSize;
    }

    private void OnPartChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        switch (change.Property)
        {
            case var property when property == TrackBrushProperty || property == FillBrushProperty
                                 || property == ThumbBrushProperty || property == ThumbStrokeBrushProperty:
                SyncBrushes();
                break;
            case var property when property == ShowThumbProperty || property == IsPointerOverProperty:
                UpdateThumb();
                break;
            case var property when property == ValueProperty || property == MinimumProperty
                                 || property == MaximumProperty:
                ArrangeParts(Bounds.Width);
                break;
        }
    }

    private void SyncBrushes()
    {
        _track.Background = TrackBrush;
        _fill.Background = FillBrush;
        _thumb.Background = ThumbBrush ?? FillBrush;
        _thumb.BorderBrush = ThumbStrokeBrush;
        _thumb.BorderThickness = ThumbStrokeBrush is null ? new Thickness(0) : new Thickness(2);
    }

    /// <summary>滑块显隐:音量条(ShowThumb)常显;进度条悬停 / 拖动时淡入,移开淡出(原型 .bar:hover i:after)。</summary>
    private void UpdateThumb()
    {
        _thumb.IsVisible = ShowThumb || IsPointerOver || _dragging;
        _thumb.Opacity = ShowThumb || IsPointerOver || _dragging ? 1 : 0;
    }

    /// <summary>已播段宽度与滑块位置按「值在量程里的比例」铺;量程为 0 时整条不铺色。</summary>
    private void ArrangeParts(double width)
    {
        var span = Math.Max(0, Maximum - Minimum);
        var ratio = span > 0 ? Math.Clamp((Value - Minimum) / span, 0, 1) : 0;
        _fill.Width = width * ratio;
        var thumbLeft = Math.Clamp(width * ratio - ThumbSize / 2, 0, Math.Max(0, width - ThumbSize));
        _thumb.Margin = new Thickness(thumbLeft, 0, 0, 0);
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _dragging = true;
        e.Pointer.Capture(this);
        UpdateFrom(e);
        UpdateThumb();
        RaiseEvent(new RoutedEventArgs(DragStartedEvent));
        e.Handled = true;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging)
        {
            UpdateFrom(e);
            e.Handled = true;
        }
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        UpdateFrom(e);
        EndDrag();
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void EndDrag()
    {
        if (_dragging)
        {
            _dragging = false;
            UpdateThumb();
            RaiseEvent(new RoutedEventArgs(DragCompletedEvent));
        }
    }

    private void UpdateFrom(PointerEventArgs e) =>
        Value = ValueAt(e.GetPosition(this).X, Bounds.Width, Minimum, Maximum);
}
