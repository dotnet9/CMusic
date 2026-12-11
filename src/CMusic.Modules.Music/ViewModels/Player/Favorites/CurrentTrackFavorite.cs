using CMusic.Modules.Music.ViewModels.Player;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Player.Favorites;

/// <summary>
/// 当前曲目收藏(播放条与播放页两处收藏键共用的状态,M92):本地曲目写库即时回显;
/// 在线 / 电台条目在库里没有文件行,不可收藏——收藏键弱化,点击只给提示。
/// </summary>
public sealed partial class CurrentTrackFavorite : ObservableObject
{
    private Func<string, bool>? _getter;
    private Action<string, bool>? _setter;

    /// <summary>当前条目(换歌 / 队列变动时由播放中心同步)。</summary>
    [ObservableProperty]
    public partial NowPlayingItem? Track { get; set; }

    /// <summary>宿主接线收藏读写(路径以库形态归一)。</summary>
    public void Configure(Func<string, bool> getter, Action<string, bool> setter)
    {
        _getter = getter;
        _setter = setter;
        Refresh();
    }

    /// <summary>当前条目可收藏:仅本地曲目。</summary>
    public bool CanFavorite => Track is { Kind: NowPlayingKinds.Local };

    /// <summary>当前曲目收藏态(接线后按库即时读;未接线 / 不可收藏恒 false)。</summary>
    public bool IsFavorite => CanFavorite && (_getter?.Invoke(Track!.PlayTarget) ?? false);

    /// <summary>收藏键字形(♥/♡)。</summary>
    public string Glyph => IsFavorite ? "♥" : "♡";

    /// <summary>收藏键弱化态(在线 / 电台条目)。</summary>
    public bool IsDim => !CanFavorite;

    partial void OnTrackChanged(NowPlayingItem? value) => Refresh();

    /// <summary>收藏态可能被别处改了(曲库行 / 详情页 / 接线变化):重新读一次并广播。</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(CanFavorite));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(Glyph));
        OnPropertyChanged(nameof(IsDim));
    }

    /// <summary>切换当前曲目收藏;返回给界面的反馈文案(不可收藏 / 已收藏 / 已取消),没有条目返回空串。</summary>
    public string Toggle()
    {
        if (Track is not { } item)
        {
            return string.Empty;
        }

        if (!CanFavorite)
        {
            return Tr.R(Lang.Player.FavUnavailable);
        }

        var now = !IsFavorite;
        _setter?.Invoke(item.PlayTarget, now);
        Refresh();
        return Tr.F(now ? Lang.Player.FavOnFormat : Lang.Player.FavOffFormat, item.Title);
    }
}
