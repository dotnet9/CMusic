using CMusic.Modules.Music.Domain.Playlists;
using CMusic.Modules.Music.Infrastructure.Persistence;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Persistence;

/// <summary>歌单端口适配器:建/改名/删、收歌移歌、歌内排序。</summary>
public sealed class PlaylistRepositoryTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();
    private readonly IPlaylistRepository _playlists;

    public PlaylistRepositoryTests()
    {
        _lib.SeedThreeTracks();
        _playlists = new PlaylistRepository(_lib.Database);
    }

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void CreateRenameDelete_RoundTrip()
    {
        var created = _playlists.Create(" 夜跑 ");
        Assert.Equal("夜跑", created.Name);
        Assert.Single(_playlists.All());

        _playlists.Rename(created.Id, "晨跑");
        Assert.Equal("晨跑", Assert.Single(_playlists.All()).Name);

        _playlists.Delete(created.Id);
        Assert.Empty(_playlists.All());
    }

    [Fact]
    public void AddRemoveTracks_KeepsInsertOrder()
    {
        var id = _playlists.Create("单").Id;

        _playlists.AddTracks(id, ["b.mp3", "a.mp3", "c.mp3"]);
        Assert.Equal(["b.mp3", "a.mp3", "c.mp3"], _playlists.Tracks(id).Select(t => t.FilePath).ToList());

        _playlists.RemoveTrack(id, "a.mp3");
        Assert.Equal(["b.mp3", "c.mp3"], _playlists.Tracks(id).Select(t => t.FilePath).ToList());
    }

    [Fact]
    public void MoveTrack_ReportsBoundaryAndReorders()
    {
        var id = _playlists.Create("单").Id;
        _playlists.AddTracks(id, ["a.mp3", "b.mp3", "c.mp3"]);

        Assert.True(_playlists.MoveTrack(id, "c.mp3", -1));
        Assert.Equal(["a.mp3", "c.mp3", "b.mp3"], _playlists.Tracks(id).Select(t => t.FilePath).ToList());

        Assert.False(_playlists.MoveTrack(id, "a.mp3", -1)); // 已在首位
        Assert.False(_playlists.MoveTrack(id, "b.mp3", 1)); // 已在末位
        Assert.False(_playlists.MoveTrack(id, "missing.mp3", 1));
    }
}
