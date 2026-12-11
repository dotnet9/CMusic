using Avalonia.Media.Imaging;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 封面加载:在线地址下载 / 本地文件读取,产出位图;拿不到返回 null(界面回落图标)。
/// 防切歌竞态由调用方按「请求号 + 当前置次」判断,这里只管把图取回来。
/// </summary>
public sealed class CoverLoader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public async Task<Bitmap?> LoadAsync(NowPlayingItem item)
    {
        var source = item.CoverPath ?? item.CoverUrl;
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        try
        {
            if (Uri.TryCreate(source, UriKind.Absolute, out var parsed) && !parsed.IsFile)
            {
                await using var stream = await Http.GetStreamAsync(parsed, CancellationToken.None);
                return new Bitmap(stream);
            }

            if (File.Exists(source))
            {
                await using var stream = File.OpenRead(source);
                return new Bitmap(stream);
            }
        }
        catch (Exception)
        {
            // 封面加载失败回落图标。
        }

        return null;
    }
}
