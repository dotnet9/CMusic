using CMusic.Modules.Music.ViewModels.Settings;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings;

/// <summary>「从哪进的设置」:返回键回进设置前最后待过的模块;没待过别处回音乐。</summary>
public sealed class SettingsReturnTests
{
    [Fact]
    public void WithoutHistory_ReturnsToMusic()
    {
        Assert.Equal("music", new SettingsReturn().Target);
    }

    [Fact]
    public void Track_RemembersTheLastNonSettingsModule()
    {
        var target = new SettingsReturn();

        target.Track("ai");

        Assert.Equal("ai", target.Target);
    }

    [Fact]
    public void BeingInSettings_DoesNotOverwriteTheTarget()
    {
        var target = new SettingsReturn();
        target.Track("ai");

        target.Track(SettingsReturn.SettingsModule);

        Assert.Equal("ai", target.Target);
    }

    [Fact]
    public void LatestModuleWins()
    {
        var target = new SettingsReturn();
        target.Track("ai");
        target.Track("music");

        Assert.Equal("music", target.Target);
    }
}
