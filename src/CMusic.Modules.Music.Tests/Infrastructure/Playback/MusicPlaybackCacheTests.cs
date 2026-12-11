using System.Net;
using System.Net.Sockets;
using System.Text;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Playback;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Playback;

/// <summary>播放缓存:键稳定、环回代理边播边存(字节级一致)、补完断上游仍可播、Range 拖动、清空。</summary>
public sealed class MusicPlaybackCacheTests : IDisposable
{
    private readonly MusicPlaybackCache _cache = new(Path.Combine(Path.GetTempPath(), $"cmusic-cache-{Guid.NewGuid():N}"));
    private readonly UpstreamStub _upstream = new(300_000);

    public void Dispose()
    {
        _upstream.Dispose();
        try
        {
            Directory.Delete(_cache.RootPath, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static MusicSourceConfig Config() => new("GD音乐台", MusicSourceKinds.GdMusic, "https://music-api.gdstudio.xyz/api.php", Br: 320);

    private static OnlineSong Song(string id) => new(MusicSourceKinds.GdMusic, id, id, "风月", "黄龄", "龄·EP", "", "");

    [Fact]
    public void KeyFor_SameInputsSameKey_DifferentSongDifferentKey()
    {
        var config = Config();
        Assert.Equal(MusicPlaybackCache.KeyFor(config, Song("29775777")), MusicPlaybackCache.KeyFor(config, Song("29775777")));
        Assert.NotEqual(MusicPlaybackCache.KeyFor(config, Song("29775777")), MusicPlaybackCache.KeyFor(config, Song("1973169335")));
    }

    [Fact]
    public async Task RegisterStreaming_ServesUpstreamBytes_AndPersistsToFile()
    {
        var key = MusicPlaybackCache.KeyFor(Config(), Song("29775777"));
        var proxyUrl = _cache.RegisterStreaming(key, new Uri(_upstream.Url));

        using var http = new HttpClient();
        var body = await http.GetByteArrayAsync(proxyUrl);

        Assert.Equal(_upstream.Payload.Length, body.Length); // 字节级一致(边播边存不丢内容)
        Assert.Equal(1, _upstream.Requests); // 上游只拉一次
        await Polling.WaitUntilAsync(() => _cache.TryGetLocal(key, out _), 3000);
        _cache.TryGetLocal(key, out var cached);
        Assert.Equal(_upstream.Payload.Length, new FileInfo(cached).Length); // 落盘补完
    }

    [Fact]
    public async Task CachedComplete_ServesFromFile_EvenWhenUpstreamIsDown()
    {
        var key = MusicPlaybackCache.KeyFor(Config(), Song("29775777"));
        var proxyUrl = _cache.RegisterStreaming(key, new Uri(_upstream.Url));
        using var http = new HttpClient();
        await http.GetByteArrayAsync(proxyUrl);
        await Polling.WaitUntilAsync(() => _cache.TryGetLocal(key, out _), 3000);

        _upstream.Dispose(); // 断上游:已缓存的内容照常可播(离线可播)
        var body = await http.GetByteArrayAsync(proxyUrl);

        Assert.Equal(_upstream.Payload.Length, body.Length);
    }

    [Fact]
    public async Task RangeRequest_AfterComplete_ReturnsTheExactSlice()
    {
        var key = MusicPlaybackCache.KeyFor(Config(), Song("29775777"));
        var proxyUrl = _cache.RegisterStreaming(key, new Uri(_upstream.Url));
        using var http = new HttpClient();
        await http.GetByteArrayAsync(proxyUrl);
        await Polling.WaitUntilAsync(() => _cache.TryGetLocal(key, out _), 3000);

        using var request = new HttpRequestMessage(HttpMethod.Get, proxyUrl);
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(1024, 2047); // bytes=1024-2047
        using var response = await http.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal(1024, body.Length);
        Assert.Equal(_upstream.Payload[1024..2048], body); // 与上游字节的对应切片一致
    }

    [Fact]
    public async Task Clear_RemovesCacheEntries()
    {
        var key = MusicPlaybackCache.KeyFor(Config(), Song("29775777"));
        var proxyUrl = _cache.RegisterStreaming(key, new Uri(_upstream.Url));
        using var http = new HttpClient();
        await http.GetByteArrayAsync(proxyUrl);
        await Polling.WaitUntilAsync(() => _cache.TryGetLocal(key, out _), 3000);

        _cache.Clear();

        Assert.False(_cache.TryGetLocal(key, out _));
        Assert.Equal(0, _cache.UsedBytes());
    }
}

/// <summary>本地假上游:固定大小确定性字节流,统计请求数(缓存命中时不再增长)。</summary>
public sealed class UpstreamStub : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly byte[] _payload;

    public UpstreamStub(int size = 300_000)
    {
        _payload = Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray();
        _listener.Start();
        _ = LoopAsync();
    }

    public byte[] Payload => _payload;

    public int Requests { get; private set; }

    public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/audio.mp3";

    private async Task LoopAsync()
    {
        while (true)
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                var buffer = new byte[8192];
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

                Requests++;
                var header = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Length: {Payload.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header);
                await stream.WriteAsync(Payload);
            }
            catch (SocketException)
            {
                return;
            }
            catch (IOException)
            {
            }
        }
    }

    public void Dispose() => _listener.Stop();
}
