using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Actions;

/// <summary>
/// 卡片点击进详情(专辑墙 / 歌手墙 / 歌单墙 / 首页精选共用):只往总线发「打开某详情」的请求,
/// 由详情页订阅处理——卡片所在的页面与详情页互不认识,歌单页 → 详情页也不会绕成循环依赖。
/// </summary>
public sealed class MusicCardActions : IMusicCardActions
{
    public MusicCardActions(IEventBus eventBus)
    {
        OpenAlbumCommand = new RelayCommand<AlbumCardViewModel?>(album =>
        {
            if (album is not null)
            {
                eventBus.Publish(new MusicOpenAlbumRequestedEvent(album.Key));
            }
        });
        OpenArtistCommand = new RelayCommand<ArtistCardViewModel?>(artist =>
        {
            if (artist is not null)
            {
                eventBus.Publish(new MusicOpenArtistRequestedEvent(artist.Name));
            }
        });
        OpenPlaylistCommand = new RelayCommand<PlaylistCardViewModel?>(playlist =>
        {
            if (playlist is not null)
            {
                eventBus.Publish(new MusicOpenPlaylistRequestedEvent(playlist.Id));
            }
        });
    }

    public IRelayCommand<AlbumCardViewModel?> OpenAlbumCommand { get; }

    public IRelayCommand<ArtistCardViewModel?> OpenArtistCommand { get; }

    public IRelayCommand<PlaylistCardViewModel?> OpenPlaylistCommand { get; }
}
