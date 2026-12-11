using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Actions;

/// <summary>
/// 曲目行「⋯」菜单动作:播放类(下一首播放)与换页类(查看专辑/歌手)发总线事件,
/// 歌单类直接找歌单模块;自己不认识播放中心与详情页。
/// </summary>
public sealed class MusicTrackRowActions : IMusicTrackRowActions
{
    private readonly MusicLibraryRoot _root;
    private readonly MusicPlaylistViewModel _playlists;
    private readonly MusicPageState _page;
    private readonly IEventBus _eventBus;

    public MusicTrackRowActions(MusicLibraryRoot root, MusicPlaylistViewModel playlists,
        MusicPageState page, IEventBus eventBus)
    {
        _root = root;
        _playlists = playlists;
        _page = page;
        _eventBus = eventBus;
    }

    public IReadOnlyList<PlaylistCardViewModel> Playlists => _playlists.Snapshot();

    public bool CanEditPlaylist => _page.ShowPlaylistDetail;

    public void QueueNext(MusicTrackRowViewModel row)
    {
        _eventBus.Publish(new MusicInsertNextRequestedEvent(MusicQueueItems.FromTrack(_root, row.Track)));
        _eventBus.Publish(new MusicStatusEvent(Tr.F(Lang.Status.PlayNextFormat, row.Title)));
    }

    public void ViewAlbum(MusicTrackRowViewModel row) =>
        _eventBus.Publish(new MusicOpenAlbumRequestedEvent(row.Track.AlbumKey));

    public void ViewArtist(MusicTrackRowViewModel row) =>
        _eventBus.Publish(new MusicOpenArtistRequestedEvent(row.Track.Artist));

    public Task AddToPlaylistAsync(MusicTrackRowViewModel row, long playlistId) =>
        _playlists.AddTrackAsync(playlistId, row.Track.FilePath);

    public Task RemoveFromPlaylistAsync(MusicTrackRowViewModel row) =>
        _page.PlaylistId is { } id
            ? _playlists.RemoveTrackAsync(id, row.Track.FilePath)
            : Task.CompletedTask;

    public Task MoveInPlaylistAsync(MusicTrackRowViewModel row, int direction) =>
        _page.PlaylistId is { } id
            ? _playlists.MoveTrackAsync(id, row.Track.FilePath, direction)
            : Task.CompletedTask;

    public async Task CreatePlaylistAndAddAsync(MusicTrackRowViewModel row, string name)
    {
        var id = await _playlists.CreatePlaylistNamedAsync(name);
        await _playlists.AddTrackAsync(id, row.Track.FilePath);
    }
}
