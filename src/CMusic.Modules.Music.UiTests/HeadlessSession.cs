using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using CMusic.App.Themes;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Shell;
using CMusic.Shell.Theming;
using TKCode.Arc;

namespace CMusic.Modules.Music.UiTests;

/// <summary>
/// 无头界面会话:一条专用 UI 线程启动无头平台(Arc 主题 / 字体 / 多语言引导与产品宿主同一套)并常驻调度循环,
/// 用例体经 <see cref="RunAsync" /> 投递到这条线程执行——控件创建、输入、绑定都在 UI 线程上,await 之后也回到 UI 线程。
/// 用例体之间串行(一次只跑一个),窗口互不干扰。
/// </summary>
public static class HeadlessSession
{
    private static readonly TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly CancellationTokenSource Stop = new();
    private static int _started;

    public static async Task<T> RunAsync<T>(Func<Task<T>> body)
    {
        Start();
        await Ready.Task.ConfigureAwait(false);
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Dispatcher.UIThread.InvokeAsync(body).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    public static Task RunAsync(Func<Task> body) => RunAsync(async () =>
    {
        await body().ConfigureAwait(true);
        return true;
    });

    private static void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        var thread = new Thread(() =>
        {
            try
            {
                // 主题与产品宿主同一套:原型令牌预设 + 珊瑚种子 + 默认深色(断言像素/颜色时才有可比性)。
                ShellProgram.ConfigureApp(AppBuilder.Configure<MusicUiApp>()
                        .UseSkia()
                        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }),
                        CMusicThemePreset.AccentHex, "cmusic",
                        CMusicThemePreset.Create(), ArcAppearance.Dark)
                    .SetupWithoutStarting();
                Ready.SetResult();
                Dispatcher.UIThread.MainLoop(Stop.Token);
            }
            catch (Exception ex)
            {
                Ready.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "CMusic UI tests (Avalonia headless)",
        };
        thread.Start();
    }
}
