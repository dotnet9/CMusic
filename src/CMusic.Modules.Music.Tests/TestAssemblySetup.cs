using System.Runtime.CompilerServices;
using CMusic.Modules.Music.TestSupport;

namespace CMusic.Modules.Music.Tests;

/// <summary>测试程序集一加载就认领界面调度器(见 <see cref="TestUiThread" />):抢在任何测试线程之前。</summary>
internal static class TestAssemblySetup
{
    [ModuleInitializer]
    internal static void ClaimUiThread() => TestUiThread.EnsureStarted();
}
