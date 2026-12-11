using CMusic.Modules.Music.ViewModels.Player;

namespace CMusic.Modules.Music.ViewModels.Player.Ai;

/// <summary>
/// 播放中心给 AI 助手工具用的数据面与动作(M95):队列概览、切上 / 下一首并回报。
/// 工具层只认这里,不碰播放中心内部;播放中心未就绪时给固定话术。
/// </summary>
public static class PlayerQueueTools
{
    public const string NotReady = "播放中心未就绪。";

    /// <summary>队列概览:条数、当前第几首、逐行曲目;当前条目带 ◀ 标记。</summary>
    public static string QueueInfo(NowPlayingViewModel? player)
    {
        if (player is null)
        {
            return NotReady;
        }

        if (player.Queue.Count == 0)
        {
            return "队列为空";
        }

        var lines = player.Queue.Select((row, index) =>
        {
            var current = index == player.CurrentIndex ? "  ◀ 正在播放" : string.Empty;
            return $"{index + 1}. {row.Title} - {row.Artist}{current}";
        });
        return $"队列 {player.Queue.Count} 首,当前第 {player.CurrentIndex + 1} 首:\n" + string.Join("\n", lines);
    }

    /// <summary>切下一首(queue_next 工具)并回报新曲目。</summary>
    public static async Task<string> SkipNextAsync(NowPlayingViewModel? player)
    {
        if (player is null)
        {
            return NotReady;
        }

        if (player.Queue.Count == 0)
        {
            return "队列为空,没有下一首";
        }

        await player.NextAsync();
        return player.CurrentItem is { } item ? $"已切到下一首:{item.Title} - {item.Artist}" : "已切下一首";
    }

    /// <summary>切上一首(queue_previous 工具)并回报新曲目。</summary>
    public static async Task<string> SkipPreviousAsync(NowPlayingViewModel? player)
    {
        if (player is null)
        {
            return NotReady;
        }

        if (player.Queue.Count == 0)
        {
            return "队列为空,没有上一首";
        }

        await player.PreviousAsync();
        return player.CurrentItem is { } item ? $"已切到上一首:{item.Title} - {item.Artist}" : "已切上一首";
    }
}
