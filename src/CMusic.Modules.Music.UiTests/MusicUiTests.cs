using CMusic.Modules.Music.UiTests.Support;

namespace CMusic.Modules.Music.UiTests;

/// <summary>界面自动化用例的基类:用例体整体投递到无头 UI 线程执行(见 <see cref="HeadlessSession" />)。</summary>
public abstract class MusicUiTests
{
    protected static Task Ui(Func<Task> body) => HeadlessSession.RunAsync(body);
}
