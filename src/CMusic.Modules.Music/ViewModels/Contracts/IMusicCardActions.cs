using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CommunityToolkit.Mvvm.Input;

namespace CMusic.Modules.Music.ViewModels.Contracts;

/// <summary>
/// 卡片点击进详情(专辑墙 / 歌手墙 / 歌单墙 / 首页精选共用;卡片所在的页面 VM 暴露给模板)。
/// 实现只往总线发打开详情的请求,不认识详情页。
/// </summary>
public interface IMusicCardActions
{
    IRelayCommand<AlbumCardViewModel?> OpenAlbumCommand { get; }

    IRelayCommand<ArtistCardViewModel?> OpenArtistCommand { get; }

    IRelayCommand<PlaylistCardViewModel?> OpenPlaylistCommand { get; }
}
