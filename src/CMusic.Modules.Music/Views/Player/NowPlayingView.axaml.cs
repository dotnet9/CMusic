using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.Views.Controls;
using CMusic.Shell.ViewModels;

namespace CMusic.Modules.Music.Views.Player;

/// <summary>播放页:队列行点击跳播;歌词当前行滚动到内容区中部(行已生成按真实几何取中线)。</summary>
public partial class NowPlayingView : UserControl
{
    /// <summary>行容器还没生成时的估计行距(14px 字 + 17px 行距)。</summary>
    private const double EstimatedLinePitch = 36;

    /// <summary>宽档:版心 1120、两栏 0.9fr/1.1fr、海报 480、词/队列面板 260。</summary>
    private const string WideColumns = "0.9*,1.1*";

    private const double WideRootWidth = 1120;

    private const double WideArtWidth = 480;

    private const double WidePaneHeight = 290;

    /// <summary>紧凑档(原型 @media(max-width:950px) 折进档位级联):单列、版心 620、海报 300、面板 210、行距 20。</summary>
    private const string CompactColumns = "*";

    private const double CompactRootWidth = 620;

    private const double CompactArtWidth = 300;

    private const double CompactPaneHeight = 220;

    private PlayerViewModel? _hookedSession;

    static NowPlayingView()
    {
        // 档位沿可视树继承(挂在页面区上的附加属性);本页挂在产品壳的主区里,同样收得到。
        MusicTiers.IsPlayerCompactProperty.Changed.AddClassHandler<NowPlayingView>((view, _) => view.ApplyTier());
    }

    public NowPlayingView()
    {
        InitializeComponent();
        ApplyTier(); // 实化时先取一次现值(列表滚动新实化的页面同样落对)
        HookQueueDrag(); // 队列拖动排序(原型 queue-item 拖拽)
        DataContextChanged += (_, _) =>
        {
            if (DataContext is NowPlayingViewModel vm)
            {
                vm.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(NowPlayingViewModel.Session))
                    {
                        HookSession(vm.Session);
                    }
                };
                HookSession(vm.Session);
            }
        };
    }

    /// <summary>紧凑档与宽档的两套版面:单列(海报在上、详情在下)、版心收窄、海报 300、词/队列面板 210。</summary>
    private void ApplyTier()
    {
        var compact = GetValue(MusicTiers.IsPlayerCompactProperty);
        LayoutGrid.ColumnDefinitions = new ColumnDefinitions(compact ? CompactColumns : WideColumns);
        LayoutGrid.RowDefinitions = new RowDefinitions(compact ? "Auto,Auto" : "Auto");
        LayoutGrid.RowSpacing = compact ? 20 : 0;
        RootGrid.MaxWidth = compact ? CompactRootWidth : WideRootWidth;
        Art.MaxWidth = compact ? CompactArtWidth : WideArtWidth;
        Grid.SetRow(Art, 0);
        Grid.SetColumn(Art, 0);
        Grid.SetRow(Detail, compact ? 1 : 0);
        Grid.SetColumn(Detail, compact ? 0 : 1);
        LyricsScroller.Height = compact ? CompactPaneHeight : WidePaneHeight;
        QueueScroller.Height = compact ? CompactPaneHeight : WidePaneHeight;
    }

    private NowPlayingViewModel? Vm => DataContext as NowPlayingViewModel;

    /// <summary>会话随连播整体替换:退订旧的,订阅新会话的歌词高亮推进。</summary>
    private void HookSession(PlayerViewModel? session)
    {
        if (ReferenceEquals(_hookedSession, session))
        {
            return;
        }

        if (_hookedSession is { } old)
        {
            old.PropertyChanged -= OnSessionPropertyChanged;
        }

        _hookedSession = session;
        if (session is not null)
        {
            session.PropertyChanged += OnSessionPropertyChanged;
            Dispatcher.UIThread.Post(CenterLyrics);
        }
    }

    private void OnSessionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.LyricCurrentIndex))
        {
            Dispatcher.UIThread.Post(CenterLyrics);
        }
    }

    /// <summary>当前歌词行滚到内容区中部;没有当前行回到顶部。</summary>
    private void CenterLyrics()
    {
        var index = Vm?.Session?.LyricCurrentIndex ?? -1;
        if (index < 0)
        {
            LyricsScroller.Offset = default;
            return;
        }

        var target = Math.Max(0, MiddleOfLine(index) - LyricsScroller.Bounds.Height / 2);
        LyricsScroller.Offset = new Vector(0, target);
    }

    /// <summary>当前行中线在滚动内容里的纵向位置:行容器已生成按真实几何取,没生成按估计行距估。</summary>
    private double MiddleOfLine(int index)
    {
        if (LyricsList.ContainerFromIndex(index) is { } line
            && line.TranslatePoint(new Point(0, line.Bounds.Height / 2), LyricsStack) is { } middle)
        {
            return middle.Y;
        }

        return index * EstimatedLinePitch + EstimatedLinePitch / 2;
    }

    /// <summary>队列行点击 = 跳播该条(行的 Tag 即队列行 VM;宿主按它在队列里的即时位次起播)。</summary>
    private void OnQueueRowClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (Vm is { } vm && e.Source is Control { Tag: QueueRowViewModel row })
        {
            var index = vm.Queue.IndexOf(row);
            if (index >= 0 && index != vm.CurrentIndex)
            {
                _ = vm.PlayAtAsync(index);
            }
        }
    }

    // —— 队列拖动排序(原型 queue-item 的拖拽;↑/↓ 键的等价增强):按下记起点,竖向超 6px 进入拖拽并捕获指针,
    //    越过别的行当场换位(MoveAt),松手收工。捕获后行的 Click 不会再触发,拖完不跳播。 ——

    private int? _dragFrom;
    private bool _dragging;
    private Point _dragStart;

    /// <summary>把拖拽事件挂到队列列表上(隧道接按下,气泡接移动与松手)。</summary>
    private void HookQueueDrag()
    {
        QueueList.AddHandler(PointerPressedEvent, OnQueuePointerPressed, RoutingStrategies.Tunnel);
        QueueList.PointerMoved += OnQueuePointerMoved;
        QueueList.PointerReleased += OnQueuePointerReleased;
    }

    private void OnQueuePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(QueueList).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var source = e.Source as Visual;
        if (source?.FindAncestorOfType<TKCode.Arc.Button>() is not null)
        {
            return; // ↑/↓/✕ 动作键:不拖
        }

        if (source?.FindAncestorOfType<Button>() is not { } rowButton || rowButton.Tag is not QueueRowViewModel row || Vm is not { } vm)
        {
            return;
        }

        var from = vm.Queue.IndexOf(row);
        if (from < 0)
        {
            return;
        }

        _dragFrom = from;
        _dragStart = e.GetPosition(QueueList);
        _dragging = false;
    }

    private void OnQueuePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragFrom is not int from || Vm is not { } vm)
        {
            return;
        }

        var pos = e.GetPosition(QueueList);
        if (!_dragging)
        {
            if (Math.Abs(pos.Y - _dragStart.Y) < 6)
            {
                return; // 竖向超过 6px 才算拖(原型同款);水平晃动不算
            }

            _dragging = true;
            e.Pointer.Capture(QueueList);
        }

        var to = HitRowIndex(pos);
        if (to >= 0 && to != from)
        {
            vm.MoveAt(from, to);
            _dragFrom = to; // 拖着的行已经换到位,接着从新位子继续算
        }
    }

    private void OnQueuePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragging)
        {
            e.Handled = true; // 拖完松手:不再触发行点击跳播
        }

        _dragFrom = null;
        _dragging = false;
    }

    /// <summary>指针落在第几行(按 qrowsep 容器的可视顺序,即队列顺序;不在任何行上返回 -1)。</summary>
    private int HitRowIndex(Point posInList)
    {
        var index = 0;
        foreach (var border in QueueList.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("qrowsep")))
        {
            if (border.TranslatePoint(new Point(0, 0), QueueList) is { } top
                && posInList.Y >= top.Y && posInList.Y < top.Y + border.Bounds.Height)
            {
                return index;
            }

            index++;
        }

        return -1;
    }
}
