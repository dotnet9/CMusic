using CMusic.Modules.Music.Domain.Playback;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Playback;

/// <summary>播放顺序:列表循环环形走;随机以当前曲为头洗出序列,一轮里每首都走到、走完重洗;只看不走的预览不推进序列。</summary>
public sealed class PlaySequenceTests
{
    [Fact]
    public void EmptyQueue_HasNoNext()
    {
        var sequence = new PlaySequence(new Random(1));

        Assert.Equal(-1, sequence.Next(MusicPlayMode.Loop, 0, -1, +1));
        Assert.Equal(-1, sequence.Peek(MusicPlayMode.Shuffle, 0, -1, +1));
    }

    [Theory]
    [InlineData(3, +1, 0)] // 队尾接队头
    [InlineData(0, -1, 3)] // 队头接队尾
    [InlineData(1, +1, 2)]
    [InlineData(1, -1, 0)]
    public void Loop_WrapsAroundTheQueue(int current, int direction, int expected)
    {
        var sequence = new PlaySequence(new Random(1));

        Assert.Equal(expected, sequence.Next(MusicPlayMode.Loop, 4, current, direction));
        Assert.Equal(expected, sequence.Peek(MusicPlayMode.OneLoop, 4, current, direction));
    }

    [Fact]
    public void Shuffle_WalksEveryOtherItemOncePerRound()
    {
        var sequence = new PlaySequence(new Random(7));
        const int count = 6;
        const int anchor = 3;
        sequence.Rebuild(count, anchor);

        var walked = Enumerable.Range(0, count - 1)
            .Select(_ => sequence.Next(MusicPlayMode.Shuffle, count, anchor, +1)).ToList();

        Assert.Equal(count - 1, walked.Distinct().Count());
        Assert.DoesNotContain(anchor, walked); // 一轮从当前曲出发,当前曲不在这一轮里
    }

    [Fact]
    public void Shuffle_AfterAFullRound_ReshufflesAndContinuesFromTheNewHead()
    {
        var sequence = new PlaySequence(new Random(7));
        const int count = 5;
        sequence.Rebuild(count, 0);

        var firstRound = Enumerable.Range(0, count - 1)
            .Select(_ => sequence.Next(MusicPlayMode.Shuffle, count, 0, +1)).ToList();
        var secondRound = Enumerable.Range(0, count - 1)
            .Select(_ => sequence.Next(MusicPlayMode.Shuffle, count, 0, +1)).ToList();

        Assert.Equal(count - 1, firstRound.Distinct().Count());
        Assert.Equal(count - 1, secondRound.Distinct().Count());
        Assert.DoesNotContain(0, firstRound);
        Assert.DoesNotContain(0, secondRound); // 走完一轮重洗:当前曲作新序列头,从第二首继续
    }

    [Fact]
    public void Shuffle_StepsBackwardThroughTheSameSequence()
    {
        var sequence = new PlaySequence(new Random(3));
        const int count = 5;
        const int anchor = 2;
        sequence.Rebuild(count, anchor);

        var forward = Enumerable.Range(0, count - 1)
            .Select(_ => sequence.Next(MusicPlayMode.Shuffle, count, anchor, +1)).ToList();
        var back = Enumerable.Range(0, count - 1)
            .Select(_ => sequence.Next(MusicPlayMode.Shuffle, count, anchor, -1)).ToList();

        Assert.Equal(new[] { forward[2], forward[1], forward[0], anchor }, back); // 原路退回,最后回到序列头
    }

    [Fact]
    public void Peek_DoesNotAdvance_AndMatchesTheNextStep()
    {
        var sequence = new PlaySequence(new Random(9));
        sequence.Rebuild(6, 1);

        var peeked = sequence.Peek(MusicPlayMode.Shuffle, 6, 1, +1);

        Assert.Equal(peeked, sequence.Peek(MusicPlayMode.Shuffle, 6, 1, +1)); // 看几次都一样
        Assert.Equal(peeked, sequence.Next(MusicPlayMode.Shuffle, 6, 1, +1)); // 真走一步到的就是它
        Assert.NotEqual(peeked, sequence.Peek(MusicPlayMode.Shuffle, 6, 1, +1)); // 走过之后预览随之推进
    }

    [Fact]
    public void SyncTo_AlignsTheSequenceWithAJump()
    {
        var sequence = new PlaySequence(new Random(9));
        sequence.Rebuild(5, 0);
        var second = sequence.Peek(MusicPlayMode.Shuffle, 5, 0, +1);
        var third = sequence.Peek(MusicPlayMode.Shuffle, 5, 0, +2);

        sequence.SyncTo(second); // 点选跳到序列里的第二首

        Assert.Equal(0, sequence.Peek(MusicPlayMode.Shuffle, 5, second, -1)); // 往回一步是序列头(刚才的当前曲)
        Assert.Equal(third, sequence.Peek(MusicPlayMode.Shuffle, 5, second, +1)); // 往前一步仍是序列里的第三首
    }

    [Fact]
    public void Shuffle_WithAStaleSequence_FallsBackToLooping()
    {
        var sequence = new PlaySequence(new Random(1));
        sequence.Rebuild(3, 0); // 之后队列变长了但还没重建序列

        Assert.Equal(1, sequence.Next(MusicPlayMode.Shuffle, 4, 0, +1));
        Assert.Equal(3, sequence.Peek(MusicPlayMode.Shuffle, 4, 0, -1));
    }

    [Fact]
    public void Shuffle_WithASingleItem_StaysOnIt()
    {
        var sequence = new PlaySequence(new Random(1));
        sequence.Rebuild(1, 0);

        Assert.Equal(0, sequence.Next(MusicPlayMode.Shuffle, 1, 0, +1));
        Assert.Equal(0, sequence.Next(MusicPlayMode.Shuffle, 1, 0, +1));
        Assert.Equal(0, sequence.Peek(MusicPlayMode.Shuffle, 1, 0, -1));
    }

    [Fact]
    public void Rebuild_OnEmptyQueue_ClearsTheSequence()
    {
        var sequence = new PlaySequence(new Random(1));
        sequence.Rebuild(4, 0);
        sequence.Rebuild(0, -1);

        Assert.Equal(-1, sequence.Next(MusicPlayMode.Shuffle, 0, -1, +1));
    }
}
