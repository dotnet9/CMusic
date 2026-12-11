using CMusic.Modules.Music.Domain.Search;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Infrastructure.Sources;

/// <summary>
/// 音乐源提供者契约:每类源一个实现。电台清单源实现 <see cref="PullStationsAsync" />,
/// 搜歌源实现 <see cref="SearchAsync" /> 与 <see cref="ResolvePlayUrlAsync" />;
/// 不支持的能力走接口默认实现,调用方按 Supports* 分发。
/// </summary>
public interface IMusicSourceProvider
{
    string Kind { get; }

    /// <summary>能否拉取电台/站点清单。</summary>
    bool SupportsStationPull => false;

    /// <summary>能否在线搜歌(歌曲级检索 + 播放地址解析)。</summary>
    bool SupportsSearch => false;

    /// <summary>拉取电台/站点清单。</summary>
    Task<IReadOnlyList<MusicStationEntry>> PullStationsAsync(
        MusicSourceConfig source, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MusicStationEntry>>([]);

    /// <summary>按关键词搜歌。</summary>
    Task<IReadOnlyList<OnlineSong>> SearchAsync(
        MusicSourceConfig source, string keyword, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OnlineSong>>([]);

    /// <summary>解析一首歌的播放地址。</summary>
    Task<string> ResolvePlayUrlAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException(Tr.F(Lang.Provider.ResolveNotSupportedFormat, source.Name));

    /// <summary>取一首歌的歌词文本(LRC 或纯文本;不支持返回 null,接口默认实现即 null)。</summary>
    Task<string?> FetchLyricAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    /// <summary>取一首歌的封面图 URL(不支持返回 null,接口默认实现即 null)。</summary>
    Task<string?> FetchCoverUrlAsync(
        MusicSourceConfig source, OnlineSong song, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);
}
