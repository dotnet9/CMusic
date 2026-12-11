using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages.Search.Ai;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search.Ai;

/// <summary>AI play_online_music 的数据面:挑源(范围优先,回落首个)→ 搜 → 整列连播,并回报结果说明。</summary>
public sealed class KeywordPlayTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public KeywordPlayTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    private KeywordPlay Make() => new(_lib.Service<IMusicSearch>(), _lib.Bus);

    [Fact]
    public async Task PlayAsync_BlankKeyword_AsksForKeyword()
    {
        var message = await Make().PlayAsync("   ", null);

        Assert.Equal("先给一个歌名或歌手关键词。", message);
        Assert.Empty(_lib.NowPlaying.Queue);
    }

    [Fact]
    public async Task PlayAsync_WithoutSearchSources_ReportsNoSource()
    {
        var message = await Make().PlayAsync("随便", null);

        Assert.StartsWith("没有已配置的搜歌音源", message);
        Assert.Empty(_lib.NowPlaying.Queue);
    }

    [Fact]
    public async Task PlayAsync_SourceUnreachable_ReportsFailureReason()
    {
        _lib.Database.AddSource("GD", "http://127.0.0.1:9/api.php", MusicSourceKinds.GdMusic);

        var message = await Make().PlayAsync("周杰伦", null);

        Assert.StartsWith("在线搜歌失败:", message);
        Assert.Empty(_lib.NowPlaying.Queue);
    }

    [Fact]
    public async Task PlayAsync_EnqueuesWholeResult_AndPlaysFromFirst()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database);

        var message = await Make().PlayAsync("周杰伦", null);
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.StartsWith("已播放「晴天」", message);
        Assert.Contains("2 首全部入队连播(源:GD)", message);
        Assert.Equal<string>(["晴天", "七里香"], _lib.NowPlaying.Queue.Select(row => row.Title));
    }

    [Fact]
    public async Task PlayAsync_PrefersTheSourceInScope()
    {
        using var stub = new GdStub();
        var scoped = stub.AddSource(_lib.Database, "范围源");
        _lib.Database.AddSource("别的源", "http://127.0.0.1:9/api.php", MusicSourceKinds.GdMusic);

        var message = await Make().PlayAsync("周杰伦", scoped.Id.ToString());
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Contains("(源:范围源)", message);
    }

    [Fact]
    public async Task PlayAsync_ScopeWithoutSearchSource_FallsBackToFirstSource()
    {
        using var stub = new GdStub();
        stub.AddSource(_lib.Database, "首个");
        _lib.Database.AddSource("别的源", "http://127.0.0.1:9/api.php", MusicSourceKinds.GdMusic);

        var message = await Make().PlayAsync("周杰伦", "local"); // 仅本地曲库的范围:AI 点歌仍要在线源
        await Polling.WaitUntilAsync(() => _lib.NowPlaying.CurrentItem is not null);

        Assert.Contains("(源:首个)", message);
    }
}
