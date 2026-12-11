using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Avalonia.Threading;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>
/// 单测进程的界面线程。Avalonia 的 <see cref="Dispatcher.UIThread" /> 全进程只有一份,哪个线程先碰就归谁;
/// xunit 的各测试类并行、各自跑在一条线程池线程上,归属并不固定——在别的线程上直接泵调度队列会抛
/// 「The calling thread cannot access this object because a different thread owns it」。
/// 这里用一条专用线程认领调度器,要泵调度队列的用例把测试体投到这条线程上执行(<see cref="Run(Action)" />)。
/// 测试程序集应在 module initializer 里先调一次 <see cref="EnsureStarted" />,抢在任何测试线程之前认领。
/// </summary>
public static class TestUiThread
{
    private static readonly BlockingCollection<Action> Actions = new();
    private static readonly ManualResetEventSlim Owned = new(false);
    private static int _started;

    /// <summary>起界面线程并等它认领调度器;重复调用无副作用。</summary>
    public static void EnsureStarted()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        new Thread(Loop)
        {
            IsBackground = true,
            Name = "CMusic unit tests (Avalonia dispatcher)",
        }.Start();
        Owned.Wait();
    }

    /// <summary>在界面线程上执行一段同步测试体,执行完返回。</summary>
    public static void Run(Action body) => Run(() =>
    {
        body();
        return true;
    });

    /// <summary>在界面线程上执行一段同步测试体并带回结果;测试体抛的异常原样转抛到调用线程。</summary>
    public static T Run<T>(Func<T> body)
    {
        EnsureStarted();

        T result = default!;
        Exception? error = null;
        using var done = new ManualResetEventSlim(false);
        Actions.Add(() =>
        {
            try
            {
                result = body();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                done.Set();
            }
        });

        // 界面线程卡死(测试体里同步等一个要回到本线程的东西)不能把整个测试运行挂住。
        if (!done.Wait(TimeSpan.FromSeconds(60)))
        {
            throw new TimeoutException("界面线程 60 秒内没有跑完测试体(测试体里是否有同步等待回到界面线程的异步工作?)。");
        }

        if (error is not null)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }

        return result;
    }

    private static void Loop()
    {
        // 认领:本线程第一个访问调度器,之后投来的测试体全在这条线程上执行。
        _ = Dispatcher.UIThread;
        Owned.Set();
        foreach (var action in Actions.GetConsumingEnumerable())
        {
            action();
        }
    }
}
