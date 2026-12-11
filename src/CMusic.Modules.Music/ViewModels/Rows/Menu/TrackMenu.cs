using System.Windows.Input;
using CMusic.Modules.Music.ViewModels.Rows.Cards;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Rows.Menu;

/// <summary>
/// 「⋯」菜单的拼装器(曲库行与搜歌结果行共用,条目顺序照原型 .ctxmenu):
/// 动作 / 分隔线 / 分组小标题,以及「添加到歌单」那一段(分隔线 + 小标题 + 各歌单一行 + ＋ 新歌单,先问名字)。
/// </summary>
public sealed class TrackMenu
{
    private readonly List<TrackMenuEntry> _entries = [];

    public TrackMenu Action(string header, ICommand? command, object? parameter = null, TrackMenuPrompt? prompt = null)
    {
        _entries.Add(new TrackMenuAction(header, command, parameter, prompt));
        return this;
    }

    public TrackMenu Heading(string header)
    {
        _entries.Add(new TrackMenuHeading(header));
        return this;
    }

    public TrackMenu Separator()
    {
        _entries.Add(TrackMenuSeparator.Instance);
        return this;
    }

    /// <summary>「添加到歌单」段(原型:分隔线 + 小标题 + 各歌单一行;产品比原型多一手「＋ 新歌单」)。</summary>
    public TrackMenu PlaylistSection(IReadOnlyList<PlaylistCardViewModel> playlists, ICommand addToPlaylist, ICommand createAndAdd)
    {
        Separator().Heading(Tr.R(Lang.View.AddToPlaylist));
        foreach (var playlist in playlists)
        {
            Action(playlist.Name, addToPlaylist, playlist);
        }

        return Action(Tr.R(Lang.View.NewPlaylistItem), createAndAdd,
            prompt: new TrackMenuPrompt(Tr.R(Lang.View.NewPlaylistPlaceholder), Tr.R(Lang.View.CreatePlaylist)));
    }

    public IReadOnlyList<TrackMenuEntry> Build() => _entries;
}
