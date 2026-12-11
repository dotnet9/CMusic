using System.Net.Http;
using CMusic.Content.Iptv;
using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>M3U 拉取源(iptv-org 音乐台等):URL 即 M3U 清单,解析后直接入库。</summary>
public sealed class M3uSourceProvider : IMusicSourceProvider
{
    public static readonly M3uSourceProvider Instance = new();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public string Kind => MusicSourceKinds.M3u;

    public bool SupportsStationPull => true;

    public async Task<IReadOnlyList<MusicStationEntry>> PullStationsAsync(
        MusicSourceConfig source, CancellationToken cancellationToken = default)
    {
        string text;
        if (Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            // 本地 M3U 清单(导出的歌单/离线台单):直接读文件,零网络。
            text = await File.ReadAllTextAsync(uri.LocalPath, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            using var response = await Http.GetAsync(source.Url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new MusicSourceException(Tr.F(Lang.Provider.FetchFailedFormat, (int)response.StatusCode, source.Url));
            }

            text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        return M3UPlaylist.Parse(text)
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Url))
            .Select(entry => new MusicStationEntry(
                string.IsNullOrWhiteSpace(entry.Name) ? entry.Url : entry.Name,
                entry.Url,
                string.IsNullOrWhiteSpace(entry.GroupTitle) ? "radio" : entry.GroupTitle))
            .ToList();
    }
}
