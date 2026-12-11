using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.ViewModels.Settings.Cards;
using CMusic.Shell.Theming;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings.Cards;

/// <summary>
/// 设置页「外观」卡(原型定稿:主题 / 语言两行单选,即点即效):
/// 单选与偏好/外壳双通道互通(别的入口切了,键面跟着变;Dispose 后不再监听)。
/// </summary>
public sealed class AppearanceCardTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"cmusic-appearance-card-{Guid.NewGuid():N}");
    private readonly SettingsStore _settings;
    private readonly AppearancePreference _appearance;

    public AppearanceCardTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _appearance = new AppearancePreference(_settings, ShellAppearance.Dark, apply: _ => { });
        _appearance.Initialize();
    }

    [Fact]
    public void Radios_ReflectTheCurrentTheme_AndSelectingLight_AppliesAndSaves()
    {
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, _ => { });
        Assert.True(card.IsDarkTheme);
        Assert.False(card.IsLightTheme);

        card.SetThemeCommand.Execute("light");

        Assert.Equal(ShellAppearance.Light, _appearance.Value);
        Assert.Equal("light", _settings.Load().Appearance);
        Assert.False(card.IsDarkTheme);
        Assert.True(card.IsLightTheme);
    }

    [Fact]
    public void SetTheme_SameValue_IsANoOp()
    {
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, _ => { });

        card.SetThemeCommand.Execute("dark"); // 已是深色:不重复落盘(AppearancePreference 同值不写)

        Assert.Equal(ShellAppearance.Dark, _appearance.Value); // 值保持深色
    }

    [Fact]
    public void Radios_FollowAChangeMadeByAnotherEntrance()
    {
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, _ => { });

        _appearance.Set(ShellAppearance.Light); // 标题栏 / 其它入口走的就是这条路

        Assert.False(card.IsDarkTheme);
        Assert.True(card.IsLightTheme);
    }

    [Fact]
    public void AfterDispose_TheRadiosNoLongerListen()
    {
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, _ => { });
        var raised = 0;
        card.PropertyChanged += (_, _) => raised++;

        card.Dispose();
        _appearance.Set(ShellAppearance.Light);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void LanguageRadios_HandTheNewLanguageToTheShell()
    {
        var current = AppearanceCard.Chinese;
        var applied = new List<string>();
        var card = new AppearanceCard(_appearance, () => current, language =>
        {
            current = language;
            applied.Add(language);
        });
        Assert.True(card.IsChinese);
        Assert.False(card.IsEnglish);

        card.SetLanguageCommand.Execute(AppearanceCard.English);

        Assert.Equal([AppearanceCard.English], applied);
        Assert.False(card.IsChinese);
        Assert.True(card.IsEnglish);

        card.SetLanguageCommand.Execute(AppearanceCard.Chinese);

        Assert.Equal([AppearanceCard.English, AppearanceCard.Chinese], applied);
        Assert.True(card.IsChinese);
    }

    [Fact]
    public void SetLanguage_SameValue_DoesNotCallTheShell()
    {
        var applied = new List<string>();
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, applied.Add);

        card.SetLanguageCommand.Execute(AppearanceCard.Chinese); // 已是中文:不动外壳

        Assert.Empty(applied);
    }

    [Fact]
    public void SetTheme_UnknownValue_IsIgnored()
    {
        var card = new AppearanceCard(_appearance, () => AppearanceCard.Chinese, _ => { });

        card.SetThemeCommand.Execute("sepia");

        Assert.Equal(ShellAppearance.Dark, _appearance.Value); // 未知取值:原样不动
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
