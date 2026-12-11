using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Application.Search;

/// <summary>一次搜歌的结果:本地曲库命中 + 范围内各搜歌源的应答(按源分组成败)。</summary>
public sealed record SongSearchResult(IReadOnlyList<MusicTrack> Local, IReadOnlyList<SourceAnswer> Online)
{
    /// <summary>有应答的源数。</summary>
    public int RespondedSources => Online.Count(answer => answer.Songs is not null);

    /// <summary>失败 / 超时的源数。</summary>
    public int FailedSources => Online.Count - RespondedSources;

    /// <summary>范围内有搜歌源、却没有一个应答(页面落错误态,可重试)。</summary>
    public bool AllSourcesFailed => Online.Count > 0 && RespondedSources == 0;

    /// <summary>第一个失败源的原因(错误态文案用;没有失败的源为空串)。</summary>
    public string FirstError => Online.FirstOrDefault(answer => answer.Songs is null)?.Error ?? string.Empty;
}
