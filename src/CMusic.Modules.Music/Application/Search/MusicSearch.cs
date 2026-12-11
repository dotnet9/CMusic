using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Application.Search;

/// <summary>
/// 搜歌用例:本地曲库即时命中 + 范围内的搜歌源并发检索。
/// 单源有等待上限(「全部来源」时不让一个挂掉的源拖住整页):超时 / 失败的源带着原因返回,由页面按源计数。
/// 「新搜索取代在飞请求」的纪元判断属于页面状态,不在这里。
/// </summary>
public sealed class MusicSearch(
    ITrackLibrary library,
    IStationDirectory directory,
    IOnlineSongSearch online,
    TimeSpan? onlineCap = null) : IMusicSearch
{
    /// <summary>仅本地曲库的范围键(与来源芯片的「本地曲库」键一致)。</summary>
    public const string LocalScope = "local";

    /// <summary>单源在线检索的等待上限(超时的源按失败计)。</summary>
    public static readonly TimeSpan DefaultOnlineCap = TimeSpan.FromSeconds(8);

    private const int LocalHitLimit = 50;

    private readonly TimeSpan _onlineCap = onlineCap ?? DefaultOnlineCap;

    public IReadOnlyList<MusicSource> SearchSources() =>
        directory.Sources().Where(source => MusicSourceKinds.IsSearchKind(source.Kind)).ToList();

    public async Task<SongSearchResult> SearchAsync(string keyword, string? scope, string? gdSource = null)
    {
        var localHits = scope is null or LocalScope
            ? await Task.Run(() => library.Search(keyword, LocalHitLimit))
            : [];

        var pending = SourcesInScope(scope)
            .Select(source => (Source: source, Task: AnswerAsync(source, keyword, gdSource)))
            .ToList();
        foreach (var entry in pending)
        {
            // 超时后不再等待的任务若以异常收尾,在此观察掉,免得冒成 UnobservedTaskException。
            _ = entry.Task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }

        if (pending.Count > 0)
        {
            await Task.WhenAny(Task.WhenAll(pending.Select(p => p.Task)), Task.Delay(_onlineCap));
        }

        return new SongSearchResult(localHits, pending.Select(AnswerOf).ToList());
    }

    /// <summary>范围内的搜歌源:全部来源 = 所有搜歌源;本地曲库 = 无;其余 = 该 id 的搜歌源。</summary>
    private IReadOnlyList<MusicSource> SourcesInScope(string? scope) => scope switch
    {
        LocalScope => [],
        null => SearchSources(),
        _ => SearchSources().Where(source => source.Id.ToString() == scope).ToList(),
    };

    /// <summary>单源检索:异常转成带原因的应答,不向外抛。</summary>
    private async Task<SourceAnswer> AnswerAsync(MusicSource source, string keyword, string? gdSource)
    {
        try
        {
            return new SourceAnswer(source, await online.SearchAsync(source, keyword, gdSource), string.Empty);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or MusicSourceException or TaskCanceledException)
        {
            return new SourceAnswer(source, null, ex.Message);
        }
    }

    /// <summary>等到上限还没完的源按超时计;以意外异常收尾的取其根因。</summary>
    private SourceAnswer AnswerOf((MusicSource Source, Task<SourceAnswer> Task) entry)
    {
        if (entry.Task.IsCompletedSuccessfully)
        {
            return entry.Task.Result;
        }

        var error = entry.Task.IsFaulted
            ? entry.Task.Exception?.GetBaseException().Message ?? Tr.R(Lang.Search.Timeout)
            : Tr.R(Lang.Search.Timeout);
        return new SourceAnswer(entry.Source, null, error);
    }
}
