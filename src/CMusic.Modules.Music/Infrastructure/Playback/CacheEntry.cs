namespace CMusic.Modules.Music.Infrastructure.Playback;

/// <summary>一条在途下载:远端地址、落盘 .part 路径、已下载量与总长、取消源。</summary>
internal sealed class CacheEntry(Uri remote, string partPath)
{
    public string Key { get; } = Path.GetFileNameWithoutExtension(partPath);
    public Uri Remote { get; } = remote;
    public string PartPath { get; } = partPath;
    public long Downloaded { get; set; }
    public long? Total { get; set; }
    public bool IsCompleted { get; private set; }
    public CancellationTokenSource Cancellation { get; } = new();

    public void MarkCompleted() => IsCompleted = true;

    public void Cancel() => Cancellation.Cancel();

    /// <summary>等响应头给出总长(或已出首字节):最多等 ~3 秒,取不到也放行(总长可空,流式收尾)。</summary>
    public async Task<long?> WaitTotalAsync()
    {
        for (var i = 0; i < 150 && Total is null && Downloaded == 0 && !IsCompleted; i++)
        {
            await Task.Delay(20).ConfigureAwait(false);
        }

        return Total;
    }
}
