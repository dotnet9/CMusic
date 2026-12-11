using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Search;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>应答可控的假搜歌:每次搜索先挂起,等测试点名放行(复现「先发的请求后回」)。</summary>
public sealed class GatedSearch : IMusicSearch
{
    private readonly Dictionary<string, TaskCompletionSource<SongSearchResult>> _pending = new(StringComparer.Ordinal);

    /// <summary>没有搜歌源(范围芯片只剩全部来源 / 本地曲库)。</summary>
    public IReadOnlyList<MusicSource> SearchSources() => [];

    public Task<SongSearchResult> SearchAsync(string keyword, string? scope, string? gdSource = null)
    {
        var answer = new TaskCompletionSource<SongSearchResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending.Add(keyword, answer); // 每个词只搜一次;重复即测试写错了
        return answer.Task;
    }

    /// <summary>放行某个词的那次搜索(空结果:用它复现时序的用例只关心搜索词与高亮)。</summary>
    public void Answer(string keyword) => _pending[keyword].SetResult(new SongSearchResult([], []));
}
