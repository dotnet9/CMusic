namespace CMusic.Modules.Music.TestSupport;

/// <summary>轮询等待:异步装载(起播/拉取/探测)完成或超时;超时不抛,由调用方的断言报出实况。</summary>
public static class Polling
{
    public static async Task WaitUntilAsync(Func<bool> done, int timeoutMs = 5000)
    {
        var start = Environment.TickCount64;
        while (!done() && Environment.TickCount64 - start < timeoutMs)
        {
            await Task.Delay(30);
        }
    }
}
