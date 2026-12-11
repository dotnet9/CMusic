using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Toast;

/// <summary>
/// toast(原型 .toast):一句话反馈,窗口底部居中、播放条之上,亮 1.7 秒淡出;新来的一句顶掉旧的并重新计时。
/// 「多久以后收起」由外面给(产品给界面时钟,单测给可控的假件),自己不碰调度器。
/// </summary>
public sealed partial class MusicToastViewModel : ObservableObject
{
    private readonly Func<Action, Action> _hideLater;
    private Action? _cancelHide;

    /// <summary>每亮一句加一:旧那句登记的「到点收起」晚到了也不收掉正在亮的这句。</summary>
    private int _ticket;

    /// <param name="hideLater">登记「到点收起」,返回「取消登记」。</param>
    public MusicToastViewModel(Func<Action, Action> hideLater) => _hideLater = hideLater;

    /// <summary>要显示的那句话。</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>亮着(原型 .toast.show)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Opacity))]
    public partial bool IsVisible { get; private set; }

    /// <summary>透明度跟着亮灭走(视图在它上面做 0.2 秒过渡);收起后留在可视树里但不响应鼠标。</summary>
    public double Opacity => IsVisible ? 1 : 0;

    /// <summary>亮一句:顶掉正在亮的那句,重新计时。</summary>
    public void Show(string text)
    {
        _cancelHide?.Invoke();
        Text = text;
        IsVisible = true;
        var ticket = ++_ticket;
        _cancelHide = _hideLater(() => Elapse(ticket));
    }

    /// <summary>立刻收起(没亮着时什么也不做)。</summary>
    public void Hide()
    {
        _cancelHide?.Invoke();
        _cancelHide = null;
        _ticket++;
        if (IsVisible)
        {
            IsVisible = false;
        }
    }

    private void Elapse(int ticket)
    {
        if (ticket != _ticket)
        {
            return; // 是被顶掉的旧那句的闹钟
        }

        var cancel = _cancelHide;
        _cancelHide = null;
        _ticket++;
        cancel?.Invoke();
        IsVisible = false;
    }
}
