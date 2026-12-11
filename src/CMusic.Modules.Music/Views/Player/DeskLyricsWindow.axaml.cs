using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Player.Playback;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Views.Player;

/// <summary>
/// 桌面歌词悬浮窗:置顶/无边框/透明,半透明歌词条,悬停右上浮现关闭钮;
/// 整窗可拖动,位置记忆进设置(重开恢复上次位置)。
/// </summary>
public partial class DeskLyricsWindow : Window
{
    private readonly NowPlayingViewModel _vm;

    public DeskLyricsWindow(NowPlayingViewModel vm)
    {
        InitializeComponent();
        Opened += OnOpenedPosition;
        _vm = vm;
        DataContext = vm;
        Opened += (_, _) => ApplyLock(vm.DeskLyricsLocked); // 窗柄就绪后挂/摘穿透(M113)
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(NowPlayingViewModel.DeskLyricsLocked))
            {
                ApplyLock(vm.DeskLyricsLocked);
            }
        };
        var saved = vm.Settings.Load();
        if (saved.DeskLyricsX >= 0 && saved.DeskLyricsY >= 0)
        {
            Position = new PixelPoint((int)saved.DeskLyricsX, (int)saved.DeskLyricsY);
        }

        DragRoot.PointerPressed += (_, e) =>
        {
            if (_vm.DeskLyricsLocked)
            {
                return; // 锁定不拖动(非 Windows 平台无穿透,至少挡住误拖)
            }

            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginMoveDrag(e);
            }
        };
        // 歌词全空(没在放/纯音乐)时不占屏:自适应宽高,此处置零尺寸托底。
        var lyrics = vm.DeskLyrics;
        lyrics.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeskLyricsFeed.Line))
            {
                Opacity = string.IsNullOrEmpty(lyrics.Line) && string.IsNullOrEmpty(lyrics.NextLine)
                    ? 0.35 // 待播/无词:弱存在感(可拖走/关闭)
                    : 1;
            }
        };
    }

    /// <summary>恢复上次位置;首次打开(无记忆位置)落屏幕右下(QQ 音乐默认位)。</summary>
    private void OnOpenedPosition(object? sender, EventArgs e)
    {
        if (Position == default)
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                var work = screen.WorkingArea;
                Position = new PixelPoint(
                    work.X + work.Width - (int)(Bounds.Width + 60),
                    work.Y + work.Height - 140);
            }
        }
    }

    /// <summary>关闭钮:回写开关(宿主监听后统一关窗并存位置)。</summary>
    private void OnCloseClicked(object? sender, RoutedEventArgs e) => _vm.ShowDeskLyrics = false;

    /// <summary>锁定切换(M112/M113):锁定=点击穿透(WS_EX_TRANSPARENT),防误拖;悬停工具条或设置页均可切换。</summary>
    private void OnLockClicked(object? sender, RoutedEventArgs e) => _vm.DeskLyricsLocked = !_vm.DeskLyricsLocked;

    /// <summary>宿主(宿主平台层)原本就带 WS_EX_LAYERED;只有我们自己补挂的,解锁时才摘。</summary>
    private bool _layeredByHost = true;

    /// <summary>
    /// 锁定态同步(M113):工具条 🔒/🔓 + 左端弱提示;穿透仅 Windows 实现(其余平台只禁止拖动)。
    /// 穿透对分层窗才生效:宿主未置 WS_EX_LAYERED 时补挂并给满不透明度(否则分层窗不显示),解锁原样恢复。
    /// </summary>
    private void ApplyLock(bool locked)
    {
        LockBtn.Content = locked ? "🔒" : "🔓";
        ToolTip.SetTip(LockBtn,
            Tr.R(locked ? MusicLang.Player.DeskLyricsUnlockTip : MusicLang.Player.DeskLyricsLockTip));
        ToolTip.SetTip(CloseBtn, Tr.R(MusicLang.Player.DeskLyricsCloseTip));
        LockHint.Opacity = locked ? 0.55 : 0;
        if (!OperatingSystem.IsWindows() || TryGetPlatformHandle()?.Handle is not { } hwnd)
        {
            return;
        }

        const int GWL_EXSTYLE = -20;
        const int WS_EX_LAYERED = 0x00080000;
        const int WS_EX_TRANSPARENT = 0x00000020;
        var current = GetWindowLong(hwnd, GWL_EXSTYLE);
        if (locked)
        {
            _layeredByHost = (current & WS_EX_LAYERED) != 0;
            SetWindowLong(hwnd, GWL_EXSTYLE, current | WS_EX_LAYERED | WS_EX_TRANSPARENT);
            if (!_layeredByHost)
            {
                SetLayeredWindowAttributes(hwnd, 0, 255, 0x02); // LWA_ALPHA:补挂分层后保持满不透明
            }
        }
        else
        {
            SetWindowLong(hwnd, GWL_EXSTYLE, current & ~(WS_EX_TRANSPARENT | (_layeredByHost ? 0 : WS_EX_LAYERED)));
        }

        const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
            SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    // 原生 LONG 为 32 位:签名用 int(64 位下 long 会带回脏高位,写回样式即损坏)。
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, int crKey, byte bAlpha, uint dwFlags);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        SavePosition();
        base.OnClosing(e);
    }

    private void SavePosition()
    {
        try
        {
            _vm.Settings.Save(_vm.Settings.Load() with
            {
                DeskLyricsX = Position.X,
                DeskLyricsY = Position.Y,
            });
        }
        catch (Exception)
        {
            // 位置落盘失败不影响歌词展示。
        }
    }
}
