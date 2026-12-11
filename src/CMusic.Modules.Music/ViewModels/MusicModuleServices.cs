using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Favorites;
using CMusic.Modules.Music.Application.Library;
using CMusic.Modules.Music.Application.Search;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Playlists;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Networking;
using CMusic.Modules.Music.Infrastructure.Persistence;
using CMusic.Modules.Music.Infrastructure.Scanning;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Actions;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CodeWF.Toolkit.EventBus;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace CMusic.Modules.Music.ViewModels;

/// <summary>
/// 音乐模块的组合根:每个打开的音乐库建一棵对象图(领域端口 → 基础设施适配器 → 应用服务 → 页面 VM → 门面),
/// 全部构造注入;换库时整棵 Dispose——总线订阅随之解除。
/// 分层依赖只朝一个方向:展示层 → 应用层 → 领域层;基础设施层实现领域的端口。
/// </summary>
public static class MusicModuleServices
{
    /// <summary>
    /// 建一棵音乐模块对象图。库句柄 / 播放中心 / 总线由宿主拥有并传入(容器不负责销毁它们),
    /// 容器只销毁自己创建的对象。
    /// </summary>
    public static ServiceProvider Build(MusicDatabase database, string musicFolder,
        NowPlayingViewModel nowPlaying, IEventBus eventBus)
    {
        var services = new ServiceCollection();
        AddMusicModule(services, database, musicFolder, nowPlaying, eventBus);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    public static IServiceCollection AddMusicModule(this IServiceCollection services,
        MusicDatabase database, string musicFolder, NowPlayingViewModel nowPlaying, IEventBus eventBus)
    {
        // 宿主拥有的实例。
        services.AddSingleton(database);
        services.AddSingleton(nowPlaying);
        services.AddSingleton(eventBus);
        services.AddSingleton(new MusicLibraryRoot(musicFolder));

        // 基础设施:SQLite 适配器、TagLib 重扫、HTTP 探测 —— 实现领域/应用层声明的端口。
        services.TryAddSingleton<ITrackLibrary, TrackLibrary>();
        services.TryAddSingleton<IPlaylistRepository, PlaylistRepository>();
        services.TryAddSingleton<IStationDirectory, StationDirectory>();
        services.TryAddSingleton<ISearchHistory, SearchHistory>();
        services.TryAddSingleton<IRadioSearchHistory, RadioSearchHistory>();
        services.TryAddSingleton<ICatalogSourceMemory, CatalogSourceMemory>();
        services.TryAddSingleton<IMusicSourceStatusProbe, MusicSourceStatusProbe>();
        services.TryAddSingleton<IMusicLibraryRescanner, MusicLibraryRescanner>();
        services.TryAddSingleton<IOnlineSongSearch, OnlineSongSearch>();

        // 应用层。
        services.TryAddSingleton<IMusicFavorites, MusicFavorites>();
        services.TryAddSingleton<IMusicSearch, MusicSearch>();

        // 展示层:页面(同一实例既按自身类型解析,也登记为装载策略 IMusicPage)。
        services.AddMusicPage<MusicHomeViewModel>();
        services.AddMusicPage<MusicSearchViewModel>();
        services.AddMusicPage<MusicLibraryViewModel>();
        services.AddMusicPage<MusicRadioViewModel>();
        services.AddMusicPage<MusicPlaylistViewModel>();
        services.AddMusicPage<MusicFavoritesViewModel>();
        services.AddMusicPage<MusicRecentViewModel>();
        services.AddMusicPage<MusicDetailViewModel>();

        // 展示层:页面用到的状态与动作。
        services.TryAddSingleton<MusicPageState>();
        services.TryAddSingleton<MusicLibraryStats>();
        services.TryAddSingleton<MusicSourceListViewModel>();

        // 曲目行列表:每页各持一份(装自己的行、自己解除订阅),经工厂取新实例,页面之间互不串行。
        services.TryAddTransient<MusicTrackListViewModel>();
        services.TryAddSingleton<Func<MusicTrackListViewModel>>(sp => sp.GetRequiredService<MusicTrackListViewModel>);
        services.TryAddSingleton<IMusicTrackRowActions, MusicTrackRowActions>();
        services.TryAddSingleton<IMusicLibraryActions, MusicLibraryActions>();
        services.TryAddSingleton<IMusicCardActions, MusicCardActions>();

        services.TryAddSingleton<MusicViewModel>();
        return services;
    }

    private static void AddMusicPage<TPage>(this IServiceCollection services)
        where TPage : class, IMusicPage
    {
        services.AddSingleton<TPage>();
        services.AddSingleton<IMusicPage>(sp => sp.GetRequiredService<TPage>());
    }
}
