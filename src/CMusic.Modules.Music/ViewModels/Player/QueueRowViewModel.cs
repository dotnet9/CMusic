using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Player;

/// <summary>播放队列行(包 NowPlayingItem;移除与上下移动命令回调宿主按即时索引改)。</summary>
public sealed partial class QueueRowViewModel : ObservableObject
{
    public QueueRowViewModel(NowPlayingItem item, Action<QueueRowViewModel> remove, Action<QueueRowViewModel, int> move)
    {
        Item = item;
        _remove = remove;
        _move = move;
    }

    /// <summary>在线条目起播时补全详情(封面 URL/歌词)后回写队列,播放页立即呈现。</summary>
    public void Enrich(NowPlayingItem enriched) => Item = enriched;

    public NowPlayingItem Item { get; private set; }

    private readonly Action<QueueRowViewModel> _remove;
    private readonly Action<QueueRowViewModel, int> _move;

    public string Title => Item.Title;

    public string Artist => Item.Artist;

    /// <summary>队列位次两位序号(原型 queue-item 首列「01」)。</summary>
    [ObservableProperty]
    public partial string Number { get; set; } = string.Empty;

    /// <summary>正在播放的行(行尾显「正在播放」替代移除键;宿主随 CurrentIndex 同步)。</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>不在队首(上移键可用;宿主随队列同步)。</summary>
    [ObservableProperty]
    public partial bool CanMoveUp { get; private set; }

    /// <summary>不在队尾(下移键可用)。</summary>
    [ObservableProperty]
    public partial bool CanMoveDown { get; private set; }

    /// <summary>移动键的可用范围由宿主随队列落。</summary>
    public void SetMoveFlags(bool canMoveUp, bool canMoveDown)
    {
        CanMoveUp = canMoveUp;
        CanMoveDown = canMoveDown;
    }

    /// <summary>类型徽标(原型 .qk,紧跟序号):本地 ♪ / 在线 ☁ / 电台 ◉。</summary>
    public string KindGlyph => Item.Kind switch
    {
        NowPlayingKinds.Station => "◉",
        NowPlayingKinds.Online => "☁",
        _ => "♪",
    };

    /// <summary>类型徽标的说明(悬停提示):本地 / 在线 / 电台。</summary>
    public string KindLabel => Tr.R(Item.Kind switch
    {
        NowPlayingKinds.Station => Lang.Player.KindStation,
        NowPlayingKinds.Online => Lang.Player.KindOnline,
        _ => Lang.Player.KindLocal,
    });

    /// <summary>当前行文案(原型 queue-item 的「正在播放」标签)。</summary>
    public string CurrentLabel => Tr.R(Lang.Player.NowPlayingLabel);

    /// <summary>起播失败的行(行尾显「播放失败」小字,与「正在播放」同款;重试成功后由宿主清)。</summary>
    [ObservableProperty]
    public partial bool IsFailed { get; set; }

    /// <summary>失败行文案。</summary>
    public string FailedLabel => Tr.R(Lang.Player.RowFailedLabel);

    [RelayCommand]
    private void Remove() => _remove(this);

    [RelayCommand]
    private void MoveUp() => _move(this, -1);

    [RelayCommand]
    private void MoveDown() => _move(this, +1);
}
