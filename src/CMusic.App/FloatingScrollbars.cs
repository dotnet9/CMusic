using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace CMusic.App;

/// <summary>
/// 滚动条浮出行为(原型 .sb-show 语义):滚动条默认隐藏,滚动中 / 鼠标移入容器时经
/// <c>sb-show</c> 类浮出,停止交互约 0.7 秒后收起(滑块样式在 App.axaml)。
/// <see cref="Attach" /> 挂在窗口根上一次即可:经 AttachedToVisualTree 路由事件捕获
/// 后来才挂进树的每一个 <see cref="ScrollViewer" />,视图切换不用逐处接线。
/// </summary>
public static class FloatingScrollbars
{
    private const string ShowClass = "sb-show";

    /// <summary>停止滚动 / 鼠标离开后,滑块保留多久再收起(原型 transition .2s + 手感余量)。</summary>
    private static readonly TimeSpan IdleFadeOut = TimeSpan.FromMilliseconds(700);

    /// <summary>标记一个 ScrollViewer 已接线(防止重复订阅;Loaded 每次挂回树都会再发一次)。</summary>
    private static readonly AttachedProperty<bool> HookedProperty =
        AvaloniaProperty.RegisterAttached<ScrollViewer, bool>("Hooked", typeof(FloatingScrollbars));

    /// <summary>在窗口根上挂一次:之后树上出现的每个 ScrollViewer 自动获得浮出行为
    /// (Loaded 路由事件冒泡到根,动态切出的视图也接得住)。</summary>
    public static void Attach(TopLevel root)
    {
        root.AddHandler(
            Control.LoadedEvent,
            (_, e) =>
            {
                if (e.Source is ScrollViewer viewer)
                {
                    Hook(viewer);
                }
            },
            RoutingStrategies.Bubble);
    }

    private static void Hook(ScrollViewer viewer)
    {
        if (viewer.GetValue(HookedProperty))
        {
            return;
        }

        viewer.SetValue(HookedProperty, true);

        var idle = new DispatcherTimer { Interval = IdleFadeOut };
        idle.Tick += (_, _) =>
        {
            idle.Stop();
            viewer.Classes.Remove(ShowClass);
        };
        viewer.PointerEntered += (_, _) =>
        {
            idle.Stop();
            viewer.Classes.Add(ShowClass); // 鼠标在容器内期间保持浮出
        };
        viewer.PointerExited += (_, _) => idle.Start();
        viewer.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.OffsetProperty)
            {
                viewer.Classes.Add(ShowClass); // 滚动中浮出
                idle.Stop();
                idle.Start();
            }
        };
    }
}
