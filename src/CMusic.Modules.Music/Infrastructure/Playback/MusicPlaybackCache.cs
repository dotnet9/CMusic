using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Infrastructure.Sources;

namespace CMusic.Modules.Music.Infrastructure.Playback;

/// <summary>
/// 在线播放缓存(正规播放器同款「播放缓存」):边播边落盘 + 环回代理。
/// 命中缓存 = 不解析直链、不联网,直接播本地文件(离线可播,上游抽风无关);
/// 未命中 = 播放器经环回代理流播远端内容,数据顺带落盘,播完(或中途停止后)后台下载补完,下次离线可播。
/// 缓存键 = kind|源入口|源ID|歌曲ID|音质的散列,与直链解耦(直链有时效)。
/// 拖动进度:已落盘前缀由代理喂,未落盘的 seek 从远端 Range 直拉(这段不落盘,后台顺序下载照常补完)。
/// </summary>
public sealed class MusicPlaybackCache
{
    /// <summary>应用全局单例(根目录由宿主按产品数据目录配置一次)。</summary>
    public static MusicPlaybackCache Instance { get; } = new();

    /// <summary>缓存占用上限(字节;超过按最旧完整文件清)。</summary>
    public long CapacityBytes { get; set; } = 2L * 1024 * 1024 * 1024;

    private string _root;
    private readonly object _lock = new();
    private readonly Dictionary<string, CacheEntry> _entries = new();
    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private TcpListener? _listener;
    private int _port;

    /// <summary>测试/宿主用:指定缓存根目录并立即建目录。</summary>
    public MusicPlaybackCache(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    private MusicPlaybackCache()
    {
        _root = Path.Combine(Path.GetTempPath(), "cmusic-playback-cache");
    }

    /// <summary>应用单例的缓存根目录(应用数据目录/cache/music);宿主在模块构建时配置一次。</summary>
    public void ConfigureRoot(string root)
    {
        Directory.CreateDirectory(root);
        _root = root;
    }

    /// <summary>当前缓存根目录(宿主/测试读取用)。</summary>
    public string RootPath => _root;

    /// <summary>缓存键:kind|源入口|源ID|歌曲ID|音质 的散列——与直链解耦(直链有时效,重播不重新解析)。</summary>
    public static string KeyFor(MusicSourceConfig config, OnlineSong song)
    {
        var raw = $"{config.Kind}|{config.Url}|{song.SourceId}|{song.SongId}|{config.Br}/{config.Quality}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))[..16];
    }

    /// <summary>已完整缓存的本地文件(离线可播);未完整返回 false。</summary>
    public bool TryGetLocal(string key, out string path)
    {
        path = Path.Combine(_root, key + ".audio");
        return File.Exists(path);
    }

    /// <summary>
    /// 注册一条「边播边缓存」:确保后台下载在跑,并返回环回地址给播放器
    /// (播放器拉环回地址,代理从已落盘前缀喂流,下载前沿推进后继续喂,直到补完)。
    /// </summary>
    public string RegisterStreaming(string key, Uri remote)
    {
        EnsureServer();
        lock (_lock)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = new CacheEntry(remote, Path.Combine(_root, key + ".part"));
                _entries[key] = entry;
                _ = Task.Run(() => DownloadAsync(entry));
            }
        }

        return $"http://127.0.0.1:{_port}/mcache/{key}";
    }

    /// <summary>当前缓存占用(完整 + 未完成的 part)。</summary>
    public long UsedBytes()
    {
        long total = 0;
        foreach (var file in Directory.EnumerateFiles(_root))
        {
            try
            {
                total += new FileInfo(file).Length;
            }
            catch (IOException)
            {
                // 文件正好被清理:忽略。
            }
        }

        return total;
    }

    /// <summary>清空缓存:取消在途下载并删除所有缓存文件(下次播放重新在线拉)。</summary>
    public void Clear()
    {
        lock (_lock)
        {
            foreach (var entry in _entries.Values)
            {
                entry.Cancel();
            }

            _entries.Clear();
        }

        foreach (var file in Directory.EnumerateFiles(_root))
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // 被在途写句柄占着:留下次清理。
            }
        }
    }

    // —— 后台下载(顺序拉满,播中途停止也继续补完) ——

    private async Task DownloadAsync(CacheEntry entry)
    {
        // 先开 .part 文件流再发请求:代理泵会立刻来读这个文件,晚开就是一场「文件不存在」的竞态。
        await using var file = new FileStream(entry.PartPath, FileMode.Append, FileAccess.Write, FileShare.Read);
        try
        {
            using var response = await _http.GetAsync(
                entry.Remote, HttpCompletionOption.ResponseHeadersRead, entry.Cancellation.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            entry.Total = response.Content.Headers.ContentLength;
            await using var remote = await response.Content.ReadAsStreamAsync(entry.Cancellation.Token).ConfigureAwait(false);
            var buffer = new byte[128 * 1024];
            int read;
            while ((read = await remote.ReadAsync(buffer, entry.Cancellation.Token).ConfigureAwait(false)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), entry.Cancellation.Token).ConfigureAwait(false);
                entry.Downloaded += read;
            }

            entry.MarkCompleted();
        }
        catch (OperationCanceledException)
        {
            // 清缓存/停服务:静默退出。
        }
        catch (Exception)
        {
            // 上游失败:留 .part,下次播放注册时续写(FileMode.Append)。
            return;
        }

        // 文件流已关才能改名(Windows 对打开中的文件 Move 必失败):.part → .audio,顺带容量清理。
        Finish(entry);
        lock (_lock)
        {
            _entries.Remove(entry.Key);
        }
    }

    private void Finish(CacheEntry entry)
    {
        var done = Path.Combine(_root, entry.Key + ".audio");
        if (File.Exists(done))
        {
            try
            {
                File.Delete(entry.PartPath);
            }
            catch (IOException)
            {
                // 代理泵还在读:留着,下次清理。
            }

            return;
        }

        try
        {
            File.Move(entry.PartPath, done);
        }
        catch (IOException)
        {
            // 代理泵还握着 .part(客户端仍在收尾):复制补位,.part 留给下次清理。
            File.Copy(entry.PartPath, done, overwrite: true);
            try
            {
                File.Delete(entry.PartPath);
            }
            catch (IOException)
            {
            }
        }

        EvictIfNeeded(entry.Key);
    }

    private void EvictIfNeeded(string justFinishedKey)
    {
        while (UsedBytes() > CapacityBytes)
        {
            var oldest = Directory.EnumerateFiles(_root, "*.audio")
                .Where(f => !Path.GetFileNameWithoutExtension(f).Equals(justFinishedKey, StringComparison.Ordinal))
                .Select(f => (File: f, Time: File.GetLastWriteTimeUtc(f)))
                .OrderBy(x => x.Time)
                .FirstOrDefault();
            if (oldest == default)
            {
                return;
            }

            try
            {
                File.Delete(oldest.File);
            }
            catch (IOException)
            {
                return; // 正被播放:下次清理。
            }
        }
    }

    // —— 环回代理(播放器连这里,代理喂已落盘前缀/远端流) ——

    private void EnsureServer()
    {
        if (_listener is not null)
        {
            return;
        }

        lock (_lock)
        {
            if (_listener is null)
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _ = AcceptLoopAsync(_listener);
            }
        }
    }

    private async Task AcceptLoopAsync(TcpListener listener)
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                return; // 监听停了:退出循环。
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await ServeClientAsync(client).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // 客户端断开(暂停/停止/seek 重建连接):正常,收尾即可。
                }
                finally
                {
                    client.Dispose();
                }
            });
        }
    }

    private async Task ServeClientAsync(TcpClient client)
    {
        using var clientStream = client.GetStream();
        var head = new StringBuilder();
        var buffer = new byte[8192];
        while (!head.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
        {
            var read = await clientStream.ReadAsync(buffer).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            head.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }

        var path = head.ToString().Split("\r\n")[0].Split(' ')[1];
        if (!path.StartsWith("/mcache/", StringComparison.Ordinal))
        {
            return;
        }

        var key = path["/mcache/".Length..];
        var range = FindRange(head.ToString());
        await ServeKeyAsync(key, range, clientStream).ConfigureAwait(false);
    }

    private static string? FindRange(string head)
    {
        foreach (var line in head.Split("\r\n"))
        {
            if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase))
            {
                return line["Range:".Length..].Trim();
            }
        }

        return null;
    }

    private async Task ServeKeyAsync(string key, string? range, NetworkStream client)
    {
        var done = Path.Combine(_root, key + ".audio");
        if (File.Exists(done))
        {
            await ServeFileWithRange(done, range, client).ConfigureAwait(false);
            return;
        }

        CacheEntry? entry;
        lock (_lock)
        {
            _entries.TryGetValue(key, out entry);
        }

        if (entry is null)
        {
            var notFound = Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await client.WriteAsync(notFound).ConfigureAwait(false);
            return;
        }

        var total = await entry.WaitTotalAsync().ConfigureAwait(false);
        var (hasRange, rangeStart, rangeEnd) = ParseRange(range);

        if (hasRange && rangeStart > entry.Downloaded)
        {
            // 拖到还没下载的位置:直接从远端 Range 拉,不经缓存(后台顺序下载照常补完)。
            await ServeRemoteRange(entry, rangeStart, total, client).ConfigureAwait(false);
            return;
        }

        var pos = rangeStart;
        var stopAt = hasRange && rangeEnd != long.MaxValue
            ? Math.Min(rangeEnd + 1, total ?? long.MaxValue)
            : total ?? long.MaxValue;
        var head = total is { } size
            ? hasRange
                ? $"HTTP/1.1 206 Partial Content\r\nContent-Range: bytes {rangeStart}-{stopAt - 1}/{size}\r\nContent-Length: {stopAt - rangeStart}\r\nConnection: close\r\n\r\n"
                : $"HTTP/1.1 200 OK\r\nContent-Length: {size}\r\nConnection: close\r\n\r\n"
            : "HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n";
        await client.WriteAsync(Encoding.ASCII.GetBytes(head)).ConfigureAwait(false);
        await using var file = new FileStream(entry.PartPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        file.Position = pos;
        var buf = new byte[128 * 1024];
        while (pos < stopAt)
        {
            var available = Math.Min(entry.Downloaded, stopAt) - file.Position;
            if (available <= 0)
            {
                if (entry.IsCompleted || entry.Cancellation.IsCancellationRequested)
                {
                    break; // 下载补完到头了(或已取消)。
                }

                await Task.Delay(50).ConfigureAwait(false); // 等下载前沿推进。
                continue;
            }

            var chunk = (int)Math.Min(buf.Length, available);
            var read = await file.ReadAsync(buf.AsMemory(0, chunk)).ConfigureAwait(false);
            if (read == 0)
            {
                continue;
            }

            await client.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(false);
            pos += read;
        }
    }


    /// <summary>完整文件按 Range 服务:标准 206/200 文件流。</summary>
    private static async Task ServeFileWithRange(string path, string? range, NetworkStream client)
    {
        var length = new FileInfo(path).Length;
        var (hasRange, start, end) = ParseRange(range);
        if (hasRange && start >= length)
        {
            var bad = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */{length}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await client.WriteAsync(bad).ConfigureAwait(false);
            return;
        }

        var servedEnd = Math.Min(end, length - 1);
        var serveLength = servedEnd - start + 1;
        var head = hasRange
            ? $"HTTP/1.1 206 Partial Content\r\nContent-Range: bytes {start}-{servedEnd}/{length}\r\nContent-Length: {serveLength}\r\nConnection: close\r\n\r\n"
            : $"HTTP/1.1 200 OK\r\nContent-Length: {length}\r\nConnection: close\r\n\r\n";
        await client.WriteAsync(Encoding.ASCII.GetBytes(head)).ConfigureAwait(false);
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        file.Position = start;
        var buf = new byte[128 * 1024];
        var remaining = serveLength;
        while (remaining > 0)
        {
            var chunk = (int)Math.Min(buf.Length, remaining);
            var read = await file.ReadAsync(buf.AsMemory(0, chunk)).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            await client.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(false);
            remaining -= read;
        }
    }

    /// <summary>拖到未下载位置:从远端 Range 直拉喂给播放器(这段不落盘,后台顺序下载照常)。</summary>
    private async Task ServeRemoteRange(CacheEntry entry, long start, long? total, NetworkStream client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, entry.Remote);
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(start, null);
        using var response = await _http.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, entry.Cancellation.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var length = response.Content.Headers.ContentLength;
        var head = total is { } size
            ? $"HTTP/1.1 206 Partial Content\r\nContent-Range: bytes {start}-{size - 1}/{size}\r\nContent-Length: {length ?? size - start}\r\nConnection: close\r\n\r\n"
            : "HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n";
        await client.WriteAsync(Encoding.ASCII.GetBytes(head)).ConfigureAwait(false);
        await using var remote = await response.Content.ReadAsStreamAsync(entry.Cancellation.Token).ConfigureAwait(false);
        var buf = new byte[128 * 1024];
        int read;
        while ((read = await remote.ReadAsync(buf, entry.Cancellation.Token).ConfigureAwait(false)) > 0)
        {
            await client.WriteAsync(buf.AsMemory(0, read)).ConfigureAwait(false);
        }
    }

    /// <summary>解析 Range 头(bytes=start-end):无头 = (false, 0, MaxValue);无端点 = 播到尾。</summary>
    private static (bool HasRange, long Start, long End) ParseRange(string? range)
    {
        if (range is null || !range.StartsWith("bytes=", StringComparison.Ordinal))
        {
            return (false, 0, long.MaxValue);
        }

        var parts = range["bytes=".Length..].Split('-');
        if (!long.TryParse(parts[0], out var start))
        {
            return (false, 0, long.MaxValue);
        }

        var end = parts.Length > 1 && long.TryParse(parts[1], out var e) ? e : long.MaxValue;
        return (true, start, end);
    }
}
