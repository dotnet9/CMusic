using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CodeWF.Toolkit.EventBus;

namespace CMusic.Modules.Music.ViewModels.Actions;

/// <summary>搜歌页用的库动作:换页类(看专辑/歌手)发总线事件,歌单类直接找歌单模块。</summary>
public sealed class MusicLibraryActions : IMusicLibraryActions
{
    private readonly MusicPlaylistViewModel _playlists;
    private readonly IEventBus _eventBus;

    public MusicLibraryActions(MusicPlaylistViewModel playlists, IEventBus eventBus)
    {
        _playlists = playlists;
        _eventBus = eventBus;
    }

    public IReadOnlyList<PlaylistCardViewModel> Playlists => _playlists.Snapshot();

    public void OpenAlbumOf(MusicTrack track) =>
        _eventBus.Publish(new MusicOpenAlbumRequestedEvent(track.AlbumKey));

    public void OpenArtistOf(string artist) =>
        _eventBus.Publish(new MusicOpenArtistRequestedEvent(artist));

    public Task AddTrackToPlaylistAsync(long playlistId, string filePath) =>
        _playlists.AddTrackAsync(playlistId, filePath);

    public async Task CreatePlaylistAndAddAsync(string name, string filePath)
    {
        var id = await _playlists.CreatePlaylistNamedAsync(name);
        await _playlists.AddTrackAsync(id, filePath);
    }
}
