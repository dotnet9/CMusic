using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CMusic.Modules.Music.ViewModels;
using CMusic.Modules.Music.ViewModels.Pages;

namespace CMusic.Modules.Music.Views;

/// <summary>
/// 音乐页面区:按分类显隐各页面;交互都在各页面与行控件里。
/// 另负责页面入场动画(原型 .view.active{animation:view-enter .22s}):分类一变,
/// 对新可见的页面 Border 播一次 0.22s 淡入 + 4px 上移,模拟原型的视图切换手感。
/// </summary>
public partial class MusicView : UserControl
{
    private INotifyPropertyChanged? _pageSource;

    public MusicView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => HookPage();
        DetachedFromVisualTree += (_, _) => UnhookPage();
    }

    private void HookPage()
    {
        if (DataContext is MusicViewModel { Page: { } page } &&
            !ReferenceEquals(_pageSource, page))
        {
            UnhookPage();
            _pageSource = page;
            page.PropertyChanged += OnPagePropertyChanged;
        }
    }

    private void UnhookPage()
    {
        if (_pageSource is { } page)
        {
            page.PropertyChanged -= OnPagePropertyChanged;
            _pageSource = null;
        }
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MusicPageState.Category))
        {
            PlayViewEnter();
        }
    }

    /// <summary>对当前可见的页面 Border 播入场动画(原型 view-enter:.22s,透明 .55→1 + 上移 4px 归位)。</summary>
    private void PlayViewEnter()
    {
        var page = this.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(b => b.Classes.Contains("pageview") && b.IsEffectivelyVisible);
        if (page is null)
        {
            return;
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(220),
            Easing = new SplineEasing(0.25, 0.1, 0.25, 1),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0.0),
                    Setters =
                    {
                        new Setter { Property = Visual.OpacityProperty, Value = 0.55d },
                    },
                },
                new KeyFrame
                {
                    Cue = new Cue(1.0),
                    Setters =
                    {
                        new Setter { Property = Visual.OpacityProperty, Value = 1.0d },
                    },
                },
            },
        };
        _ = animation.RunAsync(page);
    }
}
