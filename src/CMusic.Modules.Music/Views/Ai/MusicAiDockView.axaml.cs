using System.Collections.Specialized;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CMusic.Shell.ViewModels.Ai;

namespace CMusic.Modules.Music.Views.Ai;

/// <summary>
/// AI 浮窗(原型 .ai-panel):卡带专用的紧凑对话面——单层头、气泡对话、建议键与输入行。
/// 对话、发送、审批都在共享的 <see cref="AiViewModel" />(DataContext);这里只有三件视图的事:
/// 回车发送、新消息滚到底、执行轨迹展开收起。关窗命令由宿主经 <see cref="CloseCommand" /> 接进来。
/// </summary>
public sealed partial class MusicAiDockView : UserControl
{
    /// <summary>关浮窗(宿主的收起命令;浮窗自己不知道谁是壳)。</summary>
    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<MusicAiDockView, ICommand?>(nameof(CloseCommand));

    public MusicAiDockView()
    {
        InitializeComponent();
        // 回车发送:隧道阶段截获(单行输入框自己会吞掉 Enter);Shift+Enter 透传。
        ChatInput.AddHandler(KeyDownEvent, OnChatInputKeyDown, RoutingStrategies.Tunnel);
        DataContextChanged += (_, _) => HookAutoScroll();
    }

    /// <summary>关浮窗的命令。</summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    private AiViewModel? _hookedChat;

    private void OnChatInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            if (DataContext is AiViewModel chat)
            {
                _ = chat.SendCommand.ExecuteAsync(null);
            }
        }
    }

    /// <summary>新消息进流自动滚到底(流式增量也跟到底部);助手随开库重建,换 VM 就重新挂。</summary>
    private void HookAutoScroll()
    {
        if (ReferenceEquals(DataContext, _hookedChat))
        {
            return;
        }

        if (_hookedChat is { } previous)
        {
            previous.Messages.CollectionChanged -= OnMessagesChanged;
            previous.ChatAppended -= OnChatAppended;
        }

        _hookedChat = DataContext as AiViewModel;
        if (_hookedChat is { } chat)
        {
            chat.Messages.CollectionChanged += OnMessagesChanged;
            chat.ChatAppended += OnChatAppended;
            ScrollToBottom();
        }
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e) => ScrollToBottom();

    private void OnChatAppended(object? sender, EventArgs e) => ScrollToBottom();

    private void ScrollToBottom() => Dispatcher.UIThread.Post(() => Body.ScrollToEnd());

    /// <summary>回复脚下「耗时 · 步数」:点一下展开 / 收起这一轮的执行轨迹。</summary>
    private void OnTraceToggleClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AiChatItemViewModel item })
        {
            item.IsTraceOpen = !item.IsTraceOpen;
        }
    }
}
