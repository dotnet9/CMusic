using CMusic.Modules.Music.Domain.Playback;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Playback;

/// <summary>播放模式与设置文件里的稳定键互转;未知键回落列表循环(老配置 / 坏数据不丢)。</summary>
public sealed class PlayModeKeyTests
{
    [Theory]
    [InlineData(MusicPlayMode.Loop, "loop")]
    [InlineData(MusicPlayMode.OneLoop, "one-loop")]
    [InlineData(MusicPlayMode.Shuffle, "shuffle")]
    public void RoundTrip_StableKeys(MusicPlayMode mode, string key)
    {
        Assert.Equal(key, PlayModeKey.Of(mode));
        Assert.Equal(mode, PlayModeKey.Parse(key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("mystery")]
    [InlineData("LOOP")] // 键区分大小写,没登记的一律回落
    public void Parse_UnknownKey_FallsBackToLoop(string? key)
    {
        Assert.Equal(MusicPlayMode.Loop, PlayModeKey.Parse(key));
    }
}
