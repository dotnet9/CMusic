using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Pages;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages;

/// <summary>最近播放页(原型定稿:排序键与播放明细已移除,列表恒按最近播放):近 7 天摘要与列表装载。</summary>
public sealed class MusicRecentViewModelTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public MusicRecentViewModelTests() => _lib.SeedThreeTracks();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void RecentEmpty_WhenNothingPlayed()
    {
        using var silent = new MusicTestLibrary();
        silent.Database.UpsertTracks([TrackSeed.Create("a.mp3", "歌A", "歌手", "专辑")]);

        silent.Page.Category = MusicPageState.Recent;

        Assert.True(silent.Recent.Tracks.IsEmpty);
        Assert.Equal(string.Empty, silent.Recent.Summary);
    }

    [Fact]
    public void Load_ListsPlayedTracksWithSummary()
    {
        _lib.Page.Category = MusicPageState.Recent;

        Assert.True(_lib.Page.ShowRecent);
        Assert.Equal(2, _lib.Recent.TrackCount);
        Assert.Equal(["a.mp3", "c.mp3"], _lib.Recent.Tracks.Rows.Select(r => r.Track.FilePath).Order().ToList());
        Assert.StartsWith("Localization.CMusic_Music.Summary.RecentSummaryFormat", _lib.Recent.Summary);
    }
}
