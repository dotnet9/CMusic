using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Rows.Cards;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>库动作口的假实现:只记调用,不做实事(搜歌行菜单的路由用例)。</summary>
internal sealed class RecordingLibraryActions : IMusicLibraryActions
{
    public List<string> Calls { get; } = [];

    public IReadOnlyList<PlaylistCardViewModel> Playlists { get; } = [new PlaylistCardViewModel(7, "夜听", 0, null)];

    public void OpenAlbumOf(MusicTrack track) => Calls.Add($"专辑:{track.FilePath}");

    public void OpenArtistOf(string artist) => Calls.Add($"歌手:{artist}");

    public Task AddTrackToPlaylistAsync(long playlistId, string filePath)
    {
        Calls.Add($"加进歌单:{playlistId} {filePath}");
        return Task.CompletedTask;
    }

    public Task CreatePlaylistAndAddAsync(string name, string filePath)
    {
        Calls.Add($"新建歌单:{name} {filePath}");
        return Task.CompletedTask;
    }
}
