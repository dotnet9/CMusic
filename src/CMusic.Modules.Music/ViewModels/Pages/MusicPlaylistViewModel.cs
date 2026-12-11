using System.Collections.ObjectModel;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.Domain.Playlists;
using CMusic.Modules.Music.ViewModels.Contracts;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Player;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Pages;

/// <summary>
/// 歌单:墙上的卡片、详情装载与全部增删改(建/改名/删/收歌/移歌/排序/M3U 导入)。
/// 只管歌单数据;变更发总线的重载事件,状态文案发状态事件。
/// </summary>
public sealed partial class MusicPlaylistViewModel : ObservableObject, IMusicPage
{
    private readonly IPlaylistRepository _playlists;
    private readonly ITrackLibrary _library;
    private readonly MusicLibraryRoot _root;
    private readonly IEventBus _eventBus;

    public MusicPlaylistViewModel(IPlaylistRepository playlists, ITrackLibrary library,
        MusicLibraryRoot root, IMusicCardActions cards, IEventBus eventBus)
    {
        _playlists = playlists;
        _library = library;
        Cards = cards;
        _root = root;
        _eventBus = eventBus;
    }

    public bool Matches(string category) => category == MusicPageState.Playlists;

    /// <summary>装歌单墙。</summary>
    public void Load(string category)
    {
        ReloadCards();
        Post(Tr.F(Lang.Status.PlaylistsFormat, PlaylistCards.Count), notify: false);
    }

    /// <summary>歌单卡点击进详情。</summary>
    public IMusicCardActions Cards { get; }

    /// <summary>歌单墙卡片(只数歌单)。</summary>
    public ObservableCollection<PlaylistCardViewModel> PlaylistCards { get; } = [];

    /// <summary>歌单墙要画的一格一格:各歌单卡 + 末格「新建歌单」。</summary>
    public ObservableCollection<PlaylistWallItem> Wall { get; } = [];

    /// <summary>歌单墙空态(墙上一张卡都没有)。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial int CardCount { get; private set; }

    public bool IsEmpty => CardCount == 0;

    [ObservableProperty]
    public partial string NewPlaylistName { get; set; } = string.Empty;

    /// <summary>重载歌单墙卡片。</summary>
    public void ReloadCards()
    {
        PlaylistCards.Clear();
        foreach (var playlist in _playlists.All())
        {
            PlaylistCards.Add(new PlaylistCardViewModel(playlist.Id, playlist.Name,
                playlist.TrackCount, MusicQueueItems.NullIfEmpty(playlist.CoverPath)));
        }

        CardCount = PlaylistCards.Count;

        Wall.Clear();
        foreach (var card in PlaylistCards)
        {
            Wall.Add(new PlaylistWallItem.Existing(card));
        }

        // 新建卡恒在场(原型 renderPlaylists 末格恒挂;空态提示「点新建歌单」与它同场)。
        Wall.Add(new PlaylistWallItem.Create());
    }

    /// <summary>歌单卡悬停播放:整单从头入队。</summary>
    [RelayCommand]
    private void PlayPlaylist(PlaylistCardViewModel? playlist)
    {
        if (playlist is null)
        {
            return;
        }

        var tracks = _playlists.Tracks(playlist.Id);
        if (tracks.Count > 0)
        {
            _eventBus.Publish(new MusicPlayRequestedEvent(MusicQueueItems.FromTracks(_root, tracks), 0,
                Tr.F(Lang.Status.PlayingFormat, tracks[0].Title, tracks[0].Artist), tracks[0].FilePath));
        }
    }

    /// <summary>装载一份歌单的详情(库里没有这份歌单时返回 null)。</summary>
    public PlaylistDetail? LoadDetail(long id)
    {
        if (_playlists.All().FirstOrDefault(p => p.Id == id) is not { } playlist)
        {
            return null;
        }

        return new PlaylistDetail(playlist.Name, playlist.TrackCount,
            MusicQueueItems.NullIfEmpty(playlist.CoverPath), _playlists.Tracks(id));
    }

    /// <summary>全部歌单(右键「添加到歌单」子菜单取数)。</summary>
    public IReadOnlyList<PlaylistCardViewModel> Snapshot() =>
        _playlists.All()
            .Select(p => new PlaylistCardViewModel(p.Id, p.Name, p.TrackCount, MusicQueueItems.NullIfEmpty(p.CoverPath)))
            .ToList();

    // —— 页内编辑器(原型 .playlist-editor:在页面里完成建单,不再弹原生 prompt) ——

    /// <summary>歌单名称长度上限(原型输入框 maxlength=32)。</summary>
    public const int PlaylistNameLimit = 32;

    /// <summary>编辑表单是否展开(新建模式;重命名表单在详情页 VM 上)。</summary>
    [ObservableProperty]
    public partial bool ShowEditor { get; set; }

    /// <summary>编辑表单的名称输入(与表单 TwoWay)。</summary>
    [ObservableProperty]
    public partial string EditorName { get; set; } = string.Empty;

    /// <summary>校验错误行(空则不显)。</summary>
    [ObservableProperty]
    public partial string EditorError { get; set; } = string.Empty;

    /// <summary>全部歌单名(重名与重命名校验取数)。</summary>
    public IReadOnlyList<string> TakenNames() =>
        _playlists.All().Select(p => p.Name).ToList();

    /// <summary>歌单名校验(原型 playlist-editor 的三条:空 / 超 32 字 / 重名);通过返回 null,不过返回错误文案。</summary>
    public static string? ValidatePlaylistName(string name, IReadOnlyList<string> takenNames)
    {
        if (name.Length == 0)
        {
            return Tr.R(Lang.View.PlaylistEditorErrorRequired);
        }

        if (name.Length > PlaylistNameLimit)
        {
            return Tr.R(Lang.View.PlaylistEditorErrorTooLong);
        }

        if (takenNames.Contains(name))
        {
            return Tr.R(Lang.View.PlaylistEditorErrorDuplicate);
        }

        return null;
    }

    /// <summary>展开新建表单(歌单墙「新建歌单」卡)。</summary>
    [RelayCommand]
    private void OpenCreateEditor()
    {
        EditorName = string.Empty;
        EditorError = string.Empty;
        ShowEditor = true;
    }

    /// <summary>收起表单(取消 / Esc)。</summary>
    [RelayCommand]
    private void CancelEditor()
    {
        ShowEditor = false;
        EditorError = string.Empty;
    }

    /// <summary>表单保存:校验通过即建单收起;不过把错误留在表单里(原型同款)。</summary>
    [RelayCommand]
    public async Task ConfirmEditorAsync()
    {
        var name = EditorName.Trim();
        if (ValidatePlaylistName(name, TakenNames()) is { } error)
        {
            EditorError = error;
            return;
        }

        ShowEditor = false;
        EditorName = string.Empty;
        await CreatePlaylistNamedAsync(name);
    }

    // —— 建单 / 改名 / 删单 ——

    /// <summary>按输入框里的名字建单(名字空则忽略)。</summary>
    [RelayCommand]
    public async Task CreatePlaylistAsync()
    {
        var name = NewPlaylistName.Trim();
        if (name.Length == 0)
        {
            Post(Tr.R(Lang.Status.PlaylistNameRequired));
            return;
        }

        await CreatePlaylistNamedAsync(name);
        NewPlaylistName = string.Empty;
    }

    /// <summary>按名字建歌单(新建卡/右键「新歌单」/M3U 导入共用);返回新歌单 id。</summary>
    public async Task<long> CreatePlaylistNamedAsync(string name)
    {
        var created = _playlists.Create(name.Trim());
        NotifyChanged();
        Post(Tr.F(Lang.Status.PlaylistCreatedFormat, created.Name));
        return created.Id;
    }

    /// <summary>重命名歌单。</summary>
    public Task RenameAsync(long id, string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            return Task.CompletedTask;
        }

        var old = _playlists.All().FirstOrDefault(p => p.Id == id)?.Name ?? string.Empty;
        _playlists.Rename(id, trimmed);
        NotifyChanged();
        Post(Tr.F(Lang.Status.PlaylistRenamedFormat, old, trimmed));
        return Task.CompletedTask;
    }

    /// <summary>删除歌单(收录关系清理,音频文件不动;视图层先确认)。</summary>
    public Task DeleteAsync(long id)
    {
        var name = _playlists.All().FirstOrDefault(p => p.Id == id)?.Name ?? string.Empty;
        _playlists.Delete(id);
        NotifyChanged();
        Post(Tr.F(Lang.Status.PlaylistDeletedFormat, name));
        return Task.CompletedTask;
    }

    // —— 收歌 / 移歌 / 排序 ——

    /// <summary>曲目加入歌单(右键菜单)。库里 ON CONFLICT DO NOTHING 天然去重;重复时不再报「已加入」,明说「歌单里已有这首」。</summary>
    public async Task AddTrackAsync(long playlistId, string filePath)
    {
        var name = _playlists.All().FirstOrDefault(p => p.Id == playlistId)?.Name ?? string.Empty;
        var duplicate = _playlists.Tracks(playlistId).Any(t => t.FilePath == filePath);
        if (!duplicate)
        {
            _playlists.AddTracks(playlistId, [filePath]);
            NotifyChanged(); // 详情页内加入:列表即时可见。
        }

        Post(duplicate
            ? Tr.F(Lang.Status.AlreadyInPlaylistFormat, name)
            : Tr.F(Lang.Status.AddedToPlaylistFormat, name));
        await Task.CompletedTask;
    }

    /// <summary>从歌单移出一首(行内 ✕)。</summary>
    public Task RemoveTrackAsync(long playlistId, string filePath)
    {
        _playlists.RemoveTrack(playlistId, filePath);
        NotifyChanged();
        Post(Tr.R(Lang.Status.RemovedFromPlaylist));
        return Task.CompletedTask;
    }

    /// <summary>歌单内上移/下移一曲(M100;越界/无效方向不动)。</summary>
    public async Task MoveTrackAsync(long playlistId, string filePath, int direction)
    {
        if (!_playlists.MoveTrack(playlistId, filePath, direction))
        {
            return;
        }

        NotifyChanged();
        Post(Tr.R(direction < 0 ? Lang.Status.MovedUp : Lang.Status.MovedDown));
        await Task.CompletedTask;
    }

    // —— M3U 导入 ——

    /// <summary>
    /// 从 M3U 条目导入歌单(M108):仅收库内文件(非库内路径会静默消失,故过滤并报数);
    /// 路径按库根归一后对账。导入结果落状态行。
    /// </summary>
    public async Task ImportFromM3UAsync(string playlistName, IEnumerable<string> urls)
    {
        var trimmedName = playlistName.Trim();
        if (trimmedName.Length == 0)
        {
            Post(Tr.R(Lang.Status.PlaylistNameRequired));
            return;
        }

        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in _library.All().Select(t => t.FilePath))
        {
            known.Add(path);
            known.Add(_root.FullPathOf(path));
        }

        var all = urls.Select(u => u.Trim()).Where(u => u.Length > 0).ToList();
        var matched = all
            .Where(u => !u.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            .Select(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : u)
            .Where(known.Contains)
            .ToList();

        var created = await CreatePlaylistNamedAsync(trimmedName);
        if (matched.Count > 0)
        {
            _playlists.AddTracks(created, matched.Select(_root.RelativePathOf));
        }

        NotifyChanged();
        Post(Tr.F(Lang.Status.ImportDoneFormat, matched.Count, all.Count, trimmedName));
    }

    private void NotifyChanged() => _eventBus.Publish(new MusicReloadRequestedEvent());

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
