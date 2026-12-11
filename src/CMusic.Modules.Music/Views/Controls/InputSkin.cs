using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Reactive;
using Avalonia.VisualTree;
using TKCode.Arc;

namespace CMusic.Modules.Music.Views.Controls;

/// <summary>
/// 给 Arc 输入框换上原型的皮(input{background:input;border:1px solid line;border-radius:11px},聚焦描边加深)。
/// 用法:<c>&lt;arc:Input controls:InputSkin.Apply="True" /&gt;</c>。
/// Arc 的框画在模板里层(FieldFrame 自己模板里的 Border#PART_Border)上,控件自身的 BorderThickness / Background 管不到它,
/// /template/ 选择器对它也不生效(它的主题是按精确类型设进去的),外面再包一层 Border 又成了双层框;
/// 所以等里层框生成后直接改那一层。画刷走资源 observable,深浅外观切换时跟着变。
/// </summary>
public static class InputSkin
{
    /// <summary>框的圆角(顶栏搜索框 12,AI 浮窗输入框 10,其余输入框 11)。</summary>
    public static readonly AttachedProperty<double> CornerRadiusProperty =
        AvaloniaProperty.RegisterAttached<Input, double>("CornerRadius", typeof(InputSkin), 11.0);

    /// <summary>框的描边资源键(缺省 line;AI 浮窗输入框按原型用 sugg-line)。聚焦时一律换聚焦描边。</summary>
    public static readonly AttachedProperty<string> BorderBrushKeyProperty =
        AvaloniaProperty.RegisterAttached<Input, string>("BorderBrushKey", typeof(InputSkin), "CMusicHairline");

    /// <summary>设为 true 即换皮。</summary>
    public static readonly AttachedProperty<bool> ApplyProperty =
        AvaloniaProperty.RegisterAttached<Input, bool>("Apply", typeof(InputSkin));

    private const string BackgroundKey = "CMusicInputFill";
    private const string FocusBorderKey = "CMusicFocusStroke";

    static InputSkin()
    {
        ApplyProperty.Changed.AddClassHandler<Input, bool>((input, change) =>
        {
            if (change.NewValue.GetValueOrDefault())
            {
                new Skin(input).Attach();
            }
        });
        CornerRadiusProperty.Changed.AddClassHandler<Input, double>((input, change) =>
        {
            if (FrameOf(input) is { } frame)
            {
                frame.CornerRadius = new CornerRadius(change.NewValue.GetValueOrDefault());
            }
        });
    }

    public static double GetCornerRadius(Input input) => input.GetValue(CornerRadiusProperty);

    public static void SetCornerRadius(Input input, double value) => input.SetValue(CornerRadiusProperty, value);

    public static string GetBorderBrushKey(Input input) => input.GetValue(BorderBrushKeyProperty);

    public static void SetBorderBrushKey(Input input, string value) => input.SetValue(BorderBrushKeyProperty, value);

    public static bool GetApply(Input input) => input.GetValue(ApplyProperty);

    public static void SetApply(Input input, bool value) => input.SetValue(ApplyProperty, value);

    /// <summary>输入框模板里真正画框的那一层(里层模板没套之前为空)。</summary>
    private static Border? FrameOf(Input input) =>
        input.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "PART_Border");

    /// <summary>一次换皮的现场:里层框、它的两个画刷绑定,以及「已装载」与焦点变化的订阅。</summary>
    private sealed class Skin
    {
        private readonly Input _input;
        private readonly List<IDisposable> _subscriptions = [];
        private Border? _frame;
        private IDisposable? _backgroundBinding;
        private IDisposable? _borderBinding;

        public Skin(Input input) => _input = input;

        public void Attach()
        {
            // 里层 FieldFrame 的模板要等首次排版后才套:等「已装载」再动手;焦点切换时换描边。
            _subscriptions.Add(_input.AddDisposableHandler(Control.LoadedEvent, (_, _) => Apply()));
            _subscriptions.Add(_input.GetObservable(InputElement.IsFocusedProperty)
                .Subscribe(new AnonymousObserver<bool>(_ => BindBorder())));
            Apply();
        }

        private void Apply()
        {
            var frame = FrameOf(_input);
            if (frame is null || ReferenceEquals(frame, _frame))
            {
                return;
            }

            _frame = frame;
            frame.CornerRadius = new CornerRadius(GetCornerRadius(_input));
            frame.BorderThickness = new Thickness(1);
            _backgroundBinding?.Dispose();
            _backgroundBinding = frame.Bind(
                Avalonia.Controls.Border.BackgroundProperty, _input.GetResourceObservable(BackgroundKey));
            BindBorder();
        }

        private void BindBorder()
        {
            if (_frame is not { } frame)
            {
                return;
            }

            _borderBinding?.Dispose();
            _borderBinding = frame.Bind(
                Avalonia.Controls.Border.BorderBrushProperty,
                _input.GetResourceObservable(_input.IsFocused
                    ? FocusBorderKey
                    : GetBorderBrushKey(_input)));
        }
    }
}
