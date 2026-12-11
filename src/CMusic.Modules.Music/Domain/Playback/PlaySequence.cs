namespace CMusic.Modules.Music.Domain.Playback;

/// <summary>
/// 播放顺序(领域服务,纯逻辑):列表循环 / 单曲循环下按队列环形走;随机下沿一条洗牌序列走,
/// 序列以当前曲为头、其余洗乱,走完一轮重洗(当前曲作新序列头,从第二首继续)。
/// 队列长度变了要调 <see cref="Rebuild" />,否则随机模式临时按环形走。
/// </summary>
public sealed class PlaySequence
{
    private readonly Random _random;
    private readonly List<int> _shuffleOrder = [];
    private int _shufflePos = -1;

    public PlaySequence(Random? random = null) => _random = random ?? Random.Shared;

    /// <summary>洗牌序列是否对得上当前队列长度。</summary>
    private bool MatchesQueue(int count) => _shuffleOrder.Count == count && count > 0;

    /// <summary>队列变了(入队 / 移除 / 模式切换 / 走完一轮):随机序列以当前曲为头重建。</summary>
    public void Rebuild(int count, int current)
    {
        _shuffleOrder.Clear();
        _shufflePos = -1;
        if (count <= 0)
        {
            return;
        }

        var anchor = current < 0 ? 0 : current;
        var rest = Enumerable.Range(0, count).Where(i => i != anchor).ToList();
        for (var i = rest.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (rest[i], rest[j]) = (rest[j], rest[i]);
        }

        _shuffleOrder.Add(anchor);
        _shuffleOrder.AddRange(rest);
        _shufflePos = 0;
    }

    /// <summary>沿方向下一个该播的索引(队列空返回 -1)。随机模式会推进序列位置,走到头重洗。</summary>
    public int Next(MusicPlayMode mode, int count, int current, int direction)
    {
        if (count <= 0)
        {
            return -1;
        }

        if (mode != MusicPlayMode.Shuffle || !MatchesQueue(count))
        {
            return Wrap(current + direction, count);
        }

        var position = _shufflePos + direction;
        if (position < 0)
        {
            position = count - 1;
        }
        else if (position >= count)
        {
            Rebuild(count, current); // 走完一轮:当前曲作新序列头,从第二首继续。
            position = Math.Min(1, count - 1);
        }

        _shufflePos = position;
        return _shuffleOrder[position];
    }

    /// <summary>沿方向「下一首」的索引,只看不走(连播挂接处预览歌名用)。</summary>
    public int Peek(MusicPlayMode mode, int count, int current, int direction)
    {
        if (count <= 0)
        {
            return -1;
        }

        if (mode != MusicPlayMode.Shuffle || !MatchesQueue(count))
        {
            return Wrap(current + direction, count);
        }

        return _shuffleOrder[Wrap(_shufflePos + direction, count)];
    }

    /// <summary>游标落到指定条目(点选跳播):随机序列里的位置跟着对齐。</summary>
    public void SyncTo(int index)
    {
        var position = _shuffleOrder.IndexOf(index);
        if (position >= 0)
        {
            _shufflePos = position;
        }
    }

    private static int Wrap(int index, int count) => ((index % count) + count) % count;
}
