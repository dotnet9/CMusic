using Avalonia;
using CMusic.App.Themes;
using CMusic.Shell;
using CMusic.Shell.Theming;

namespace CMusic.App;

public static class Program
{
#if !ANDROID && !IOS
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        // 卡带主题 = 原型令牌预设(CMusicThemePreset)+ 珊瑚种子 + 产品默认的深色(用户存的偏好启动时再套)。
        ShellProgram.ConfigureApp(AppBuilder.Configure<App>(), App.Product.AccentHex, App.Product.Id,
                CMusicThemePreset.Create(App.Product.AccentHex),
                ShellAppearance.Parse(App.Product.DefaultAppearance))
            .UsePlatformDetect()
            .LogToTrace();
#endif
}
