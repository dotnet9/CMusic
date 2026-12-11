using CMusic.Infrastructure.Platform;
using CMusic.Infrastructure.Playback;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Playback.Engine;
using CMusic.Shell.ViewModels;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Player;

/// <summary>当前曲目收藏(M92):本地条目写库回显换歌联动;在线/电台条目弱化只给提示。</summary>
public sealed class NowPlayingFavoriteTests : IDisposable
{
    private readonly string _dir;
    private readonly SettingsStore _settings;
    private readonly PlaybackProgressStore _playback;

    public NowPlayingFavoriteTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"cmusic-npfav-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
        _settings = new SettingsStore(Path.Combine(_dir, "settings.json"));
        _playback = new PlaybackProgressStore(Path.Combine(_dir, "playback.db"));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private NowPlayingViewModel CreateVm() =>
        new((() => null!), _settings, _playback,
            opener: (item, uri, isLive) => Task.FromResult(
                new PlayerViewModel(new FakePlaybackSession(lengthMs: 100_000), item.Title, uri, isLive: isLive)));

    private sealed class FakeFavorites
    {
        public Dictionary<string, bool> State { get; } = new();
        public List<(string Path, bool Favorite)> Writes { get; } = [];

        public bool Get(string path) => State.TryGetValue(path, out var value) && value;

        public void Set(string path, bool favorite)
        {
            Writes.Add((path, favorite));
            State[path] = favorite;
        }
    }

    [Fact]
    public async Task Toggle_Local_WritesAndFlipsGlyph()
    {
        var favs = new FakeFavorites();
        var vm = CreateVm();
        vm.ConfigureTrackFavorites(favs.Get, favs.Set);

        await vm.PlayQueueAsync(
        [
            new("歌一", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
            new("歌二", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/2.mp3"),
        ], 0);

        Assert.True(vm.Favorite.CanFavorite);
        Assert.Equal("♡", vm.Favorite.Glyph);

        vm.ToggleCurrentFavoriteCommand.Execute(null);

        Assert.Single(favs.Writes);
        Assert.Equal(("http://test/1.mp3", true), favs.Writes[0]);
        Assert.Equal("♥", vm.Favorite.Glyph);

        vm.ToggleCurrentFavoriteCommand.Execute(null);

        Assert.Equal(2, favs.Writes.Count);
        Assert.Equal(("http://test/1.mp3", false), favs.Writes[1]);
        Assert.Equal("♡", vm.Favorite.Glyph);
    }

    [Fact]
    public async Task SwitchTracks_GlyphFollowsEachTrackState()
    {
        var favs = new FakeFavorites();
        favs.Set("http://test/2.mp3", true); // 第二首已收藏
        var vm = CreateVm();
        vm.ConfigureTrackFavorites(favs.Get, favs.Set);

        await vm.PlayQueueAsync(
        [
            new("歌一", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
            new("歌二", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/2.mp3"),
        ], 0);

        Assert.Equal("♡", vm.Favorite.Glyph);
        await vm.NextAsync();
        Assert.Equal("♥", vm.Favorite.Glyph); // 换歌联动
    }

    [Fact]
    public async Task AskAi_RaisesCurrentTrackContext()
    {
        var vm = CreateVm();
        string? raised = null;
        vm.AskAiRequested += (_, prompt) => raised = prompt;

        await vm.PlayQueueAsync(
        [
            new("歌一", "歌手A", Kind: NowPlayingKinds.Local, PlayTarget: "http://test/1.mp3"),
        ], 0);
        vm.AskAiCommand.Execute(null);

        Assert.NotNull(raised);
        Assert.Contains("歌一", raised);
        Assert.Contains("歌手A", raised);
    }

    [Fact]
    public async Task Toggle_Online_ShowsHintAndSkipsWrite()
    {
        var favs = new FakeFavorites();
        var vm = CreateVm();
        vm.ConfigureTrackFavorites(favs.Get, favs.Set);

        await vm.PlayQueueAsync(
        [
            new("在线歌", Kind: NowPlayingKinds.Online, PlayTarget: "http://test/online.mp3"),
        ], 0);

        Assert.False(vm.Favorite.CanFavorite);
        Assert.True(vm.Favorite.IsDim);
        Assert.Equal("♡", vm.Favorite.Glyph);

        vm.ToggleCurrentFavoriteCommand.Execute(null);

        Assert.Empty(favs.Writes); // 不写库
        Assert.Equal("Localization.CMusic_Music.Player.FavUnavailable", vm.Hint); // 测试态 Tr 返回键名(套件既有行为)
    }
}
