using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CMusic.Modules.Music.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels;

/// <summary>组合根:整棵对象图可解析、页面策略对分类的认领不重叠、各页各持一份曲目行、销毁即解除订阅。</summary>
public sealed class MusicModuleServicesTests
{
    [Fact]
    public void EveryRegistration_Resolves()
    {
        using var lib = new MusicTestLibrary();
        var services = new ServiceCollection();
        services.AddMusicModule(lib.Database, lib.Root, lib.NowPlaying, lib.Bus);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        foreach (var descriptor in services)
        {
            Assert.NotNull(provider.GetRequiredService(descriptor.ServiceType));
        }

        Assert.Equal(8, services.Count(d => d.ServiceType == typeof(IMusicPage)));
        Assert.Equal(8, provider.GetServices<IMusicPage>().Count());
    }

    [Theory]
    [InlineData(MusicPageState.Home, typeof(MusicHomeViewModel))]
    [InlineData(MusicPageState.Search, typeof(MusicSearchViewModel))]
    [InlineData(MusicPageState.Recent, typeof(MusicRecentViewModel))]
    [InlineData(MusicPageState.Favorites, typeof(MusicFavoritesViewModel))]
    [InlineData(MusicPageState.Library, typeof(MusicLibraryViewModel))]
    [InlineData(MusicPageState.Albums, typeof(MusicLibraryViewModel))]
    [InlineData(MusicPageState.Artists, typeof(MusicLibraryViewModel))]
    [InlineData(MusicPageState.MostPlayed, typeof(MusicLibraryViewModel))]
    [InlineData(MusicPageState.Playlists, typeof(MusicPlaylistViewModel))]
    [InlineData(MusicPageState.Radio, typeof(MusicRadioViewModel))]
    [InlineData(MusicPageState.AlbumDetail, typeof(MusicDetailViewModel))]
    [InlineData(MusicPageState.ArtistDetail, typeof(MusicDetailViewModel))]
    [InlineData(MusicPageState.PlaylistDetailPrefix + "1", typeof(MusicDetailViewModel))]
    public void ExactlyOnePage_ClaimsEachCategory(string category, Type expected)
    {
        using var lib = new MusicTestLibrary();

        var claiming = lib.Services.GetServices<IMusicPage>().Where(p => p.Matches(category)).ToList();

        var page = Assert.Single(claiming);
        Assert.IsType(expected, page);
    }

    [Fact]
    public void EachPage_OwnsItsTrackList()
    {
        using var lib = new MusicTestLibrary();

        var lists = new object[] { lib.Home.Recent, lib.Library.Tracks, lib.Favorites.Tracks, lib.Recent.Tracks, lib.Detail.Tracks };

        Assert.Equal(5, lists.Distinct().Count());
        Assert.NotSame(lib.Library.Tracks, lib.Services.GetRequiredService<Func<MusicTrackListViewModel>>()());
    }

    [Fact]
    public void DisposingContainer_ReleasesBusSubscriptions()
    {
        var lib = new MusicTestLibrary();
        lib.Services.Dispose();

        // 已销毁的门面不该再被总线事件触碰(订阅已解除:状态行停在销毁前的值)。
        lib.Bus.Publish(new MusicStatusEvent("after-dispose"));
        lib.Bus.Publish(new NowPlayingChangedEvent("歌", string.Empty, NowPlayingKinds.Local));

        Assert.NotEqual("after-dispose", lib.Module.StatusLine);
    }
}
