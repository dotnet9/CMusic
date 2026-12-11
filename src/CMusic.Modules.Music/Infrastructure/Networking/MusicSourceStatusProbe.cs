using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;

namespace CMusic.Modules.Music.Infrastructure.Networking;

/// <summary>
/// <see cref="IMusicSourceStatusProbe" /> 的 HTTP 实现。轻量可达性探测:本地清单看文件在不在;
/// 网络源只看「有没有 HTTP 应答」——API 根路径回 4xx 也说明服务在,超时/连接失败才算断。只取响应头,不下载正文。
/// </summary>
public sealed class MusicSourceStatusProbe : IMusicSourceStatusProbe
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CMusic/1.0");
        return client;
    }

    public async Task<bool> IsReachableAsync(MusicSource source, CancellationToken cancellationToken = default)
    {
        try
        {
            if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                return File.Exists(uri.LocalPath);
            }

            using var response = await Http.GetAsync(source.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return true;
        }
        catch (HttpRequestException ex)
        {
            return ex.StatusCode is not null; // 有状态码 = 服务在(只是没给 2xx)。
        }
        catch (Exception ex) when (ex is IOException or TaskCanceledException
            or UriFormatException or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }
}
