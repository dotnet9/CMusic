using CMusic.Shell.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CMusic.Modules.Music.ViewModels.Player.Playback;

/// <summary>
/// 桌面歌词两行文本:跟随当前会话的歌词推进——当前行与下一行;换会话时退订旧的,
/// 无会话 / 无歌词时两行清空(悬浮窗据此自适应隐藏)。
/// </summary>
public sealed partial class DeskLyricsFeed : ObservableObject
{
    private PlayerViewModel? _hooked;

    /// <summary>当前歌词行。</summary>
    [ObservableProperty]
    public partial string Line { get; private set; } = string.Empty;

    /// <summary>下一行(弱化显示)。</summary>
    [ObservableProperty]
    public partial string NextLine { get; private set; } = string.Empty;

    /// <summary>挂到当前会话上(同一会话重复挂无副作用)。</summary>
    public void Attach(PlayerViewModel? player)
    {
        if (ReferenceEquals(_hooked, player))
        {
            return;
        }

        if (_hooked is not null)
        {
            _hooked.PropertyChanged -= OnSessionPropertyChanged;
        }

        _hooked = player;
        if (player is not null)
        {
            player.PropertyChanged += OnSessionPropertyChanged;
        }

        Refresh();
    }

    private void OnSessionPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.LyricCurrentIndex))
        {
            Refresh();
        }
    }

    /// <summary>按当前会话歌词行刷新两行文本。</summary>
    private void Refresh()
    {
        var session = _hooked;
        if (session is null || session.LyricLines.Count == 0)
        {
            Line = string.Empty;
            NextLine = string.Empty;
            return;
        }

        var index = session.LyricCurrentIndex;
        Line = index >= 0 && index < session.LyricLines.Count ? session.LyricLines[index].Text : string.Empty;
        NextLine = index + 1 >= 0 && index + 1 < session.LyricLines.Count
            ? session.LyricLines[index + 1].Text
            : string.Empty;
    }
}
