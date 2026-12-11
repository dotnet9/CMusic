using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Infrastructure.Sources;
using System.Net.Sockets;
using System.Net;
using System.Text;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>本地假 GD 服务:回环端口应答 search/pic/lyric/url 四类请求,全程无外网依赖。</summary>
public sealed class GdStub : IDisposable
{
    private readonly TcpListener _listener;

    public GdStub()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _ = AcceptLoopAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>已应答的请求数(证明搜索确实打到了假服务,而非缓存静默通过)。</summary>
    public int Requests { get; private set; }

    /// <summary>已应答请求的路径(带查询串;按序追加,断言 source/br 等参数用)。</summary>
    public System.Collections.Generic.List<string> Paths { get; } = [];

    /// <summary>故障注入:>0 时接下来 N 个请求先回 <see cref="FailStatusCode"/>(测 Provider 的短退避重试),回完恢复正常。</summary>
    public int FailFirst { get; set; }

    /// <summary>故障注入的状态码(默认 503;配 FailFirst 测 429 重试与 404 不重试)。</summary>
    public int FailStatusCode { get; set; } = 503;

    /// <summary>上游下架模拟:凡带该 source 参数的请求回 400「source not supported」(2026-12 上游实测语义)。</summary>
    public string? RejectSource { get; set; }

    /// <summary>响应延迟:用于稳定覆盖首页骨架态等加载中 UI。</summary>
    public TimeSpan ResponseDelay { get; set; }

    /// <summary>响应体覆盖(默认 search 回两首、其余回 {"url":null}):测歌词/封面接口的解析。</summary>
    public string? BodyOverride { get; set; }

    /// <summary>建一条指向本假服务的 GD 搜歌源。</summary>
    public MusicSource AddSource(MusicDatabase database, string name = "GD") =>
        database.AddSource(name, $"http://127.0.0.1:{Port}/", "gdmusic");

    /// <summary>指向本假服务的 GD 源配置(provider 直连层用;SourceId 缺省 QQ 音乐)。</summary>
    public MusicSourceConfig Config(string sourceId = "tencent") =>
        new("GD", "gdmusic", $"http://127.0.0.1:{Port}/", SourceId: sourceId);

    private async Task AcceptLoopAsync()
    {
        while (true)
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                var buffer = new byte[4096];
                var head = new StringBuilder();
                while (!head.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                {
                    var read = await stream.ReadAsync(buffer);
                    if (read == 0)
                    {
                        return;
                    }

                    head.Append(Encoding.ASCII.GetString(buffer, 0, read));
                }

                var path = head.ToString().Split(' ')[1];
                Paths.Add(path);
                if (ResponseDelay > TimeSpan.Zero)
                {
                    await Task.Delay(ResponseDelay);
                }
                if (RejectSource is { } rejected && path.Contains($"source={rejected}", StringComparison.Ordinal))
                {
                    Requests++;
                    var refused = Encoding.UTF8.GetBytes("""{"detail":"Value of `source` is not supported."}""");
                    var badRequest = Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 400 Bad Request\r\nContent-Type: application/json\r\nContent-Length: {refused.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(badRequest);
                    await stream.WriteAsync(refused);
                    continue;
                }

                if (FailFirst > 0)
                {
                    FailFirst--;
                    Requests++;
                    var gone = Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 {FailStatusCode} {(FailStatusCode == 503 ? "Service Unavailable" : FailStatusCode == 429 ? "Too Many Requests" : "Not Found")}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(gone);
                    continue;
                }

                var body = BodyOverride ?? (path.Contains("types=search", StringComparison.Ordinal)
                    ? SearchBody.Replace("\"source\": \"netease\"", $"\"source\": \"{RequestedSource(path)}\"")
                    : """{"url":null}""");
                var payload = Encoding.UTF8.GetBytes(body);
                var header = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header);
                await stream.WriteAsync(payload);
                Requests++;
            }
            catch (SocketException)
            {
                return; // 监听已停:退出循环。
            }
            catch (IOException)
            {
                // 客户端提前断开:继续下一次接受。
            }
        }
    }

    private const string SearchBody = """
        [
          { "id": "1", "url_id": "1u", "name": "晴天", "artist": ["周杰伦"], "album": "叶惠美", "pic_id": "p1", "lyric_id": "1", "source": "netease" },
          { "id": "2", "url_id": "2u", "name": "七里香", "artist": ["周杰伦"], "album": "七里香", "pic_id": "p2", "lyric_id": "2", "source": "netease" }
        ]
        """;

    /// <summary>取请求查询串里的 source 值(搜索响应行回显它,建模真实上游)。</summary>
    private static string RequestedSource(string path)
    {
        var query = path[(path.IndexOf('?') + 1)..];
        foreach (var pair in query.Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && kv[0] == "source")
            {
                return kv[1];
            }
        }

        return "netease";
    }

    public void Dispose() => _listener.Stop();
}
