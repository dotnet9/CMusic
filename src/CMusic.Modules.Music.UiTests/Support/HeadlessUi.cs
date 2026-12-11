using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia;
using ArcButton = TKCode.Arc.Button;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>
/// 无头界面操作:鼠标点击 / 键盘输入走真实输入管线(RawInput → 控件事件 → 命令),
/// 每步之后跑完调度队列并留一拍给绑定与异步装载。
/// </summary>
public static class HeadlessUi
{
    /// <summary>跑完调度队列并等一小会儿(绑定、模板实例化、fire-and-forget 的起播)。</summary>
    public static async Task SettleAsync(int pauseMs = 150)
    {
        Dispatcher.UIThread.RunJobs();
        await Task.Delay(pauseMs);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>轮询到条件成立或超时(期间持续泵调度队列);超时不抛,由调用方断言实况。</summary>
    public static async Task WaitUntilAsync(Func<bool> done, int timeoutMs = 5000)
    {
        var start = Environment.TickCount64;
        while (!done() && Environment.TickCount64 - start < timeoutMs)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(30);
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>在目标控件中心按下并抬起左键。</summary>
    public static Task ClickAsync(TopLevel window, Visual target) =>
        ClickAtAsync(window, target, new Point(target.Bounds.Width / 2, target.Bounds.Height / 2));

    /// <summary>先把目标滚进视口再点(长页面里折叠在视口外的键:合成点击点不到视口外)。</summary>
    public static async Task ClickIntoViewAsync(TopLevel window, Control target)
    {
        target.BringIntoView();
        await SettleAsync();
        await ClickAsync(window, target);
    }

    /// <summary>在目标上相对左上角的指定位置按下并抬起左键(细进度条按落点取值)。</summary>
    public static async Task ClickAtAsync(TopLevel window, Visual target, Point relative)
    {
        Dispatcher.UIThread.RunJobs();
        var point = relative.Transform(target.TransformToVisual(window) ?? Matrix.Identity);
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        await SettleAsync();
    }

    /// <summary>在目标上按下右键并抬起(行右键菜单:Arc 的 ContextMenu 附件在指针处开)。</summary>
    public static async Task RightClickAsync(TopLevel window, Visual target)
    {
        Dispatcher.UIThread.RunJobs();
        var matrix = target.TransformToVisual(window) ?? Matrix.Identity;
        var center = new Point(target.Bounds.Width / 2, target.Bounds.Height / 2).Transform(matrix);
        window.MouseMove(center);
        window.MouseDown(center, MouseButton.Right);
        window.MouseUp(center, MouseButton.Right);
        await SettleAsync();
    }

    /// <summary>聚焦输入框、逐字输入文本。</summary>
    public static async Task TypeIntoAsync(TopLevel window, TextBox box, string text)
    {
        box.Focus();
        await SettleAsync(30);
        window.KeyTextInput(text);
        await SettleAsync();
    }

    /// <summary>按一次回车。</summary>
    public static async Task PressEnterAsync(TopLevel window)
    {
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "Enter");
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "Enter");
        await SettleAsync();
    }

    /// <summary>窗口里实际可见(在可视树上且 IsEffectivelyVisible)的某类控件。</summary>
    public static IEnumerable<T> Visible<T>(TopLevel window) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);

    /// <summary>按钮上显示的文字:字符串内容,或内容里第一个文本块。</summary>
    public static string? TextOf(ContentControl button) => button.Content switch
    {
        string text => text,
        TextBlock block => block.Text, // 内容本身就是文本块(如 Hero 主键)
        Control content => content.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text,
        _ => null,
    };

    /// <summary>某一行芯片(按行自己的点击命令认:来源行 / 历史行 / 推荐行),按版面顺序。</summary>
    public static List<ArcButton> ChipRow(TopLevel window, ICommand rowCommand) =>
        window.GetVisualDescendants().OfType<ArcButton>()
            .Where(b => b.IsEffectivelyVisible && b.Classes.Contains("chip") && ReferenceEquals(b.Command, rowCommand))
            .ToList();

    /// <summary>某一行芯片里文字为 <paramref name="text" /> 的那一枚。</summary>
    public static ArcButton ChipRow(TopLevel window, ICommand rowCommand, string text) =>
        ChipRow(window, rowCommand).Single(b => TextOf(b) == text);

    /// <summary>芯片是否处于当前选中态(模板按 IsCurrent 挂 chipcur 类)。</summary>
    public static bool IsCurrentChip(ArcButton chip) => chip.Classes.Contains("chipcur");
}
