using Avalonia.Threading;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests;

/// <summary>
/// 测试进程的界面线程:调度器归属固定在专用线程上,测试线程池线程不归属;
/// 用例体投过去执行时才在归属线程上,抛出的异常原样回到调用线程。
/// </summary>
public sealed class TestUiThreadTests
{
    [Fact]
    public void Dispatcher_IsOwnedByTheDedicatedThread_NotByTheTestThread()
    {
        Assert.False(Dispatcher.UIThread.CheckAccess());
        Assert.True(TestUiThread.Run(() => Dispatcher.UIThread.CheckAccess()));
    }

    [Fact]
    public void Run_ReturnsValue_FromTheOwningThread()
    {
        var owner = TestUiThread.Run(() => Environment.CurrentManagedThreadId);

        Assert.NotEqual(Environment.CurrentManagedThreadId, owner);
        Assert.Equal(owner, TestUiThread.Run(() => Environment.CurrentManagedThreadId)); // 同一条线程
    }

    [Fact]
    public void Run_PropagatesTheExceptionThrownByTheBody()
    {
        var error = Assert.Throws<InvalidOperationException>(() => TestUiThread.Run<int>(() =>
            throw new InvalidOperationException("boom")));

        Assert.Equal("boom", error.Message);
    }
}
