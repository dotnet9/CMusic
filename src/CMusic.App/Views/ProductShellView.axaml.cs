using System.IO;
using Avalonia;
using Avalonia.Controls;
using CMusic.Infrastructure.Messaging;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.Views.Player;
using CMusic.Shell.ViewModels;
using CMusic.Shell.Views;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.App.Views;

/// <summary>
/// CMusic 壳组装:数据驱动侧栏 + 产品模块面板。启动链路(载设置/恢复库/欢迎窗)
/// 与播放器就绪接线在这里。
/// </summary>
public partial class ProductShellView : UserControl
{
    private MusicAppViewModel Vm => (MusicAppViewModel)DataContext!;
    private DeskLyricsWindow? _deskLyrics;

    // 总线订阅夹:进可视树时挂接、离开时整包解除(总线持委托强引用,只订不退会让壳视图滞留)。
    private readonly EventBusSubscriptions _bus = new(InProcessEventBus.Instance);

    public ProductShellView()
    {
        InitializeComponent();

        // 版式跟窗口客户区的尺寸走(原型的三档是按宽度分的媒体查询):量到新尺寸就喂给版式状态。
        SizeChanged += (_, e) => FeedLayout(e.NewSize);

        // 窗口标题跟播(QQ 音乐任务栏形态):经进程内事件总线订阅播放中心的变化。
        // 顺带挂主题类镜像(M163):宿主窗口挂 themelight/themedark,分档投影的样式锚点——
        // 挂在壳视图上,Snaps/UiTests 的自建窗口宿主也一并覆盖。
        AttachedToVisualTree += (_, _) =>
        {
            _bus.Add<NowPlayingChangedEvent>(OnNowPlayingChangedForTitle);
            // 首页空态「选择音乐文件夹」(M170):侧栏精简后壳里没有开库入口,模块发意图,壳接选目录与开库。
            _bus.Add<MusicOpenLibraryRequestedEvent>(OnOpenLibraryRequested);
            if (TopLevel.GetTopLevel(this) is { } host)
            {
                ThemeVariantClasses.Attach(host);
            }
        };
        DetachedFromVisualTree += (_, _) => _bus.Dispose();

        Loaded += async (_, _) =>
        {
            Vm.LoadAppSettings();
            // 恢复上次库是尽力而为:库里任何坏数据都不该让启动链路崩掉。
            try
            {
                await Vm.OpenLastLibraryAsync();
            }
            catch (Exception ex)
            {
                // 堆栈落临时日志(状态行只留一句,方便定位启动期问题)。
                System.Diagnostics.Trace.WriteLine($"[CMusic] 恢复上次库失败:{ex}");
                try
                {
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), "cmusic-restore-error.log"), ex.ToString());
                }
                catch
                {
                    // 日志写不进去不拦启动。
                }

                Vm.StatusLine = $"恢复上次库失败:{ex.Message};可重新选择文件夹。";
            }

            if (!Vm.HasLibrary)
            {
                ShowWelcome();
            }
        };

        DataContextChanged += (_, _) =>
        {
            if (DataContext is MusicAppViewModel viewModel)
            {
                _vm = viewModel;
                FeedLayout(Bounds.Size); // 版式状态先落到此刻的尺寸上,不等下一次拖窗口
                // 播放器就绪收编进常驻播放条(QQ 音乐式),不再弹模态窗。
                viewModel.PlayerReady += (_, player) => _ = viewModel.AdoptPlayerAsync(player);
                // 播放页「问问 AI」(M96):草稿预填当前曲目上下文,不自动发送。
                viewModel.AskAiRequested = prompt =>
                {
                    viewModel.OpenAiDockDraft(prompt);
                };
                viewModel.RequestWelcome += (_, _) => ShowWelcome();
                // 电台页源行「×」移除(M163,原型 remove_radio_source 审批语义的产品形态):
                // 高危操作先确认再删,确认窗由壳层提供(测试态不注入即直接删)。
                if (viewModel.MusicModule?.SourceList is { } sources)
                {
                    sources.ConfirmRemove = async name => await CMusic.Shell.Views.ConfirmWindow.ShowAsync(
                        Tr.R(CMusic.Modules.Music.Localization.Language.Radio.RemoveSourceTitle),
                        Tr.F(CMusic.Modules.Music.Localization.Language.Radio.RemoveSourceConfirmFormat, name),
                        this);
                }
                // 桌面歌词:随播放中心的开关挂/摘悬浮窗(换库重建模块后重新挂钩)。
                viewModel.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(MusicAppViewModel.NowPlaying))
                    {
                        HookDeskLyrics(viewModel);
                    }
                };
                HookDeskLyrics(viewModel);
            }
        };
    }

    private MusicAppViewModel? _vm;

    /// <summary>把壳此刻的尺寸喂给版式状态(宽 / 中 / 窄档位、侧栏列宽、留白、浮窗几何都从它算);还没量过(0 × 0)不喂。</summary>
    private void FeedLayout(Size size)
    {
        if (size.Width > 0 && size.Height > 0 && DataContext is MusicAppViewModel viewModel)
        {
            viewModel.Layout.Update(size.Width, size.Height, viewModel.IsMobileShell);
        }
    }

    /// <summary>标题跟播:有曲目显示「歌名 - 歌手 · 产品名」,无曲目回落产品名。</summary>
    private void OnNowPlayingChangedForTitle(NowPlayingChangedEvent e)
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
        {
            return;
        }

        var baseTitle = _vm?.Title ?? "卡带";
        var song = e.Artist is { Length: > 0 } artist ? $"{e.Title} - {artist}" : e.Title;
        window.Title = string.IsNullOrWhiteSpace(song) ? baseTitle : $"{song} · {baseTitle}";
    }

    /// <summary>首页空态「选择音乐文件夹」(M170):文件夹选择器 + 开库走壳层同一管线(与欢迎窗的打开按钮同源)。</summary>
    private async void OnOpenLibraryRequested(MusicOpenLibraryRequestedEvent _)
    {
        if (DataContext is ShellViewModel shell)
        {
            await ShellNavigation.ChooseLibraryAsync(shell, this);
        }
    }

    /// <summary>桌面歌词开关 ↔ 悬浮窗单例;移动端无独立窗口模型,不挂(布局专项处理)。</summary>
    private void HookDeskLyrics(MusicAppViewModel viewModel)
    {
        if (viewModel.NowPlaying is not { } nowPlaying || CMusic.Shell.Views.AppDialogs.IsMobile)
        {
            return;
        }

        nowPlaying.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(NowPlayingViewModel.ShowDeskLyrics))
            {
                SyncDeskLyrics(nowPlaying);
            }
        };
        SyncDeskLyrics(nowPlaying);
    }

    private void SyncDeskLyrics(NowPlayingViewModel nowPlaying)
    {
        if (nowPlaying.ShowDeskLyrics && _deskLyrics is null)
        {
            _deskLyrics = new DeskLyricsWindow(nowPlaying);
            _deskLyrics.Closed += (_, _) => _deskLyrics = null;
            _deskLyrics.Show();
        }
        else if (!nowPlaying.ShowDeskLyrics && _deskLyrics is not null)
        {
            _deskLyrics.Close();
            _deskLyrics = null;
        }
    }

    /// <summary>欢迎窗:模态;库就绪(VM.LibraryOpened)后自动关闭。</summary>
    private async void ShowWelcome()
    {
        // 移动端(Android/iOS)无 Window 模型(new 即 NotSupportedException),欢迎页留待移动布局专项。
        if (AppDialogs.IsMobile)
        {
            return;
        }

        var welcome = new WelcomeWindow { DataContext = Vm };
        void ReadyHandler(object? s, EventArgs e)
        {
            if (s is ShellViewModel vm)
            {
                vm.LibraryOpened -= ReadyHandler;
            }

            welcome.Close();
        }

        Vm.LibraryOpened += ReadyHandler;
        await AppDialogs.ShowModalAsync(this, welcome);
    }
}
