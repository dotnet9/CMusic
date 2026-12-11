namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>音乐源在线状态(原型「已连接 / 上次拉取失败」;探测与拉取结果共用一个状态面)。</summary>
public enum MusicSourceStatus
{
    /// <summary>本会话还没探测/拉取过(只显灰点,不显文字)。</summary>
    Unknown,

    /// <summary>探测中。</summary>
    Checking,

    /// <summary>可达(探测有应答或最近一次拉取成功)。</summary>
    Online,

    /// <summary>不可达(探测失败或最近一次拉取失败;此时出「重拉」键)。</summary>
    Failed,
}
