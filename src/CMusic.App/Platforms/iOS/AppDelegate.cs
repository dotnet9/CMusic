using Avalonia;
using Avalonia.iOS;
using Foundation;

namespace CMusic.App.Platforms.iOS;

/// <summary>iOS 入口:单视图生命周期由 App(ISingleViewApplicationLifetime)挂 ShellView。</summary>
[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        global::CMusic.Shell.ShellProgram.ConfigureApp(builder).LogToTrace();
}
