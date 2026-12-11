using System.Collections.Concurrent;
using CMusic.Modules.Music.Domain.Sources;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>音乐源提供者注册表:kind → 提供者实例(无状态,进程内复用)。</summary>
public static class MusicSourceProviders
{
    private static readonly ConcurrentDictionary<string, IMusicSourceProvider> Providers = new(
        new Dictionary<string, IMusicSourceProvider>(StringComparer.Ordinal)
        {
            [MusicSourceKinds.M3u] = M3uSourceProvider.Instance,
            [MusicSourceKinds.RadioBrowser] = RadioBrowserProvider.Instance,
            [MusicSourceKinds.GdMusic] = GdMusicProvider.Instance,
            [MusicSourceKinds.MusicApi] = MusicApiProvider.Instance,
        });

    /// <summary>按 kind 解析提供者;未知类型返回 null(调用方跳过并回报)。</summary>
    public static IMusicSourceProvider? Resolve(string? kind) =>
        kind is not null && Providers.TryGetValue(kind.ToLowerInvariant(), out var provider)
            ? provider
            : null;

    /// <summary>是否受支持的源类型。</summary>
    public static bool IsSupported(string? kind) => Resolve(kind) is not null;
}
