using CodeWF.Toolkit.EventBus;
using CMusic.Infrastructure.Music;
using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.Domain.Favorites;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Playlists;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using CMusic.Playback;
using Microsoft.Extensions.DependencyInjection;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>
/// 一棵完整的音乐模块测试对象图:临时库目录 + SQLite 库 + 播放中心(假会话)+ 独立事件总线 + 组合根建的容器。
/// 每个测试类实例各自一棵,总线互不串台;Dispose 时整棵销毁(总线订阅随之解除)。
/// </summary>
public sealed class MusicTestLibrary : IDisposable
{
    /// <param name="musicFolder">模块看到的曲库根目录(缺省 = 临时目录;传一个不存在的路径可测缺目录分支)。</param>
    public MusicTestLibrary(string? musicFolder = null)
    {
        Root = Path.Combine(Path.GetTempPath(), $"cmusic-music-{Guid.NewGuid():N}");
        MusicFolder = musicFolder ?? Root;
        Directory.CreateDirectory(Root);
        Database = new MusicDatabase(Path.Combine(Root, "library.db"));
        Settings = new SettingsStore(Path.Combine(Root, "settings.json"));
        Playback = new PlaybackProgressStore(Path.Combine(Root, "playback.db"));
        Bus = new EventBus();
        NowPlaying = new NowPlayingViewModel(() => null!, Settings, Playback, opener: OpenFakeSession, eventBus: Bus);
        Services = MusicModuleServices.Build(Database, MusicFolder, NowPlaying, Bus);
        Module = Services.GetRequiredService<MusicViewModel>();
    }

    /// <summary>库根目录(库内相对路径的基准)。</summary>
    public string Root { get; }

    /// <summary>模块的曲库根目录(库内相对路径的基准;测试里与 <see cref="Root" /> 相同,除非另行指定)。</summary>
    public string MusicFolder { get; }

    public MusicDatabase Database { get; }

    public SettingsStore Settings { get; }

    public PlaybackProgressStore Playback { get; }

    /// <summary>本棵对象图专用的总线(测试可直接订阅/发布,断言事件协作)。</summary>
    public IEventBus Bus { get; }

    public NowPlayingViewModel NowPlaying { get; }

    public ServiceProvider Services { get; }

    public MusicViewModel Module { get; }

    public MusicPageState Page => Module.Page;

    public MusicHomeViewModel Home => Module.Home;

    public MusicLibraryViewModel Library => Module.Library;

    public MusicFavoritesViewModel Favorites => Module.Favorites;

    public MusicSearchViewModel Search => Module.Search;

    public MusicRadioViewModel Radio => Module.Radio;

    public MusicSourceListViewModel SourceList => Module.SourceList;

    public MusicPlaylistViewModel Playlists => Module.Playlists;

    public MusicRecentViewModel Recent => Module.Recent;

    public MusicDetailViewModel Detail => Module.Detail;

    public T Service<T>() where T : class => Services.GetRequiredService<T>();

    /// <summary>标准三首(两个歌手、两张专辑),a、c 各播一次:最近在听、专辑墙、统计都有内容。</summary>
    public IReadOnlyList<MusicTrack> SeedThreeTracks()
    {
        var tracks = new[]
        {
            TrackSeed.Create("a.mp3", "歌A", "歌手一", "专辑一"),
            TrackSeed.Create("b.mp3", "歌B", "歌手一", "专辑一", 200_000, 200),
            TrackSeed.Create("c.mp3", "歌C", "歌手二", "专辑二", 190_000, 300),
        };
        Database.UpsertTracks(tracks);
        Database.BumpPlay("a.mp3");
        Database.BumpPlay("c.mp3");
        return tracks;
    }

    /// <summary>两个站点源:源A 两个台(Jazz/Pop)、源B 一个台(Rock)。</summary>
    public (MusicSource A, MusicSource B) SeedTwoStationSources()
    {
        var a = Database.AddSource("源A", "http://a.example/list.m3u");
        var b = Database.AddSource("源B", "http://b.example/list.m3u");
        Database.UpsertStations(
        [
            ("Jazz FM", "http://jazz.example/stream", "jazz", a.Id),
            ("Pop FM", "http://pop.example/stream", "pop", a.Id),
            ("Rock FM", "http://rock.example/stream", "rock", b.Id),
        ]);
        return (a, b);
    }

    private static Task<PlayerViewModel> OpenFakeSession(NowPlayingItem item, Uri uri, bool isLive) =>
        Task.FromResult(new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive));

    public void Dispose()
    {
        Services.Dispose();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // 文件被占用(Windows 时序):留临时文件,不污染断言。
        }
    }
}
