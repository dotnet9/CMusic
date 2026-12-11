using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Shell.Theming;
using TKCode.Arc;
using Xunit;

namespace CMusic.Modules.Music.UiTests.Theming;

/// <summary>
/// 外观偏好接在真 Arc 主题管理器上的往返(无头会话里跑的是真主题):偏好能套到主题;
/// 设置页切换钮那条路(直接改主题状态)会把偏好回写并落盘——两边始终一致。
/// </summary>
public sealed class AppearancePreferenceUiTests : MusicUiTests
{
    [Fact]
    public Task PreferenceAndArcTheme_StayInSync() => Ui(() =>
    {
        var manager = ArcThemeManager.Current!;
        var before = manager.State;
        var dir = Path.Combine(Path.GetTempPath(), $"cmusic-appearance-ui-{Guid.NewGuid():N}");
        var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
        try
        {
            using var preference = new AppearancePreference(settings, ShellAppearance.Dark);

            preference.Initialize(); // 没存过 → 产品默认(原型深色)套到主题

            Assert.True(manager.IsDark);
            Assert.Equal(ShellAppearance.Dark, preference.Value);

            manager.Apply(t => t.Appearance(ArcAppearance.Light)); // 设置页 ThemeSwitcher 走的就是这条路

            Assert.Equal(ShellAppearance.Light, preference.Value);
            Assert.Equal("light", settings.Load().Appearance);

            preference.Set(ShellAppearance.Dark); // 标题栏月亮钮走偏好,主题跟着变

            Assert.True(manager.IsDark);
            Assert.Equal("dark", settings.Load().Appearance);
        }
        finally
        {
            manager.Apply(before); // 全局主题还原,别的用例仍在产品默认的深色下跑
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        return Task.CompletedTask;
    });
}
