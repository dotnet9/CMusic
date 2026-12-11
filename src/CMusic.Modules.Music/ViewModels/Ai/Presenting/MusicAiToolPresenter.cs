using CMusic.Shell.ViewModels.Ai.Presenting;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Ai.Presenting;

/// <summary>
/// 音乐工具的解说员:把工具调用讲成一句人话——写操作用在审批卡上(「播放《Sunset Lover》」),
/// 只读工具用在执行途中的工具行上(「搜索「Tycho」」)。
/// 只认参数里的名字,不执行任何东西;参数坏掉或没给必填的名字就不认领(对话流回落到工具名 + 参数摘要)。
/// </summary>
public sealed class MusicAiToolPresenter : IAiToolPresenter
{
    public string? DescribeCall(string toolName, string argumentsJson)
    {
        switch (toolName)
        {
            // 写操作:审批卡上的那一句
            case "play_music":
                return Named(argumentsJson, "query", query => Tr.F(MusicLang.Ai.CallPlay, query));
            case "play_online_music":
                return Named(argumentsJson, "query", query => Tr.F(MusicLang.Ai.CallPlayOnline, query));
            case "toggle_favorite_music":
                return Named(argumentsJson, "query", query => Tr.F(MusicLang.Ai.CallToggleFavorite, query));
            case "create_playlist":
                return Named(argumentsJson, "name", name => Tr.F(MusicLang.Ai.CallCreatePlaylist, name));
            case "add_track_to_playlist":
            {
                var query = Arg(argumentsJson, "query");
                var playlist = Arg(argumentsJson, "name");
                return query.Length == 0 || playlist.Length == 0
                    ? null
                    : Tr.F(MusicLang.Ai.CallAddToPlaylist, query, playlist);
            }

            case "add_radio_source":
                return Named(argumentsJson, "name", name => Tr.F(MusicLang.Ai.CallAddRadioSource, name));
            case "remove_radio_source":
                return Named(argumentsJson, "name", name => Tr.F(MusicLang.Ai.CallRemoveRadioSource, name));
            case "queue_next":
                return Tr.R(MusicLang.Ai.CallQueueNext);
            case "queue_previous":
                return Tr.R(MusicLang.Ai.CallQueuePrevious);

            // 只读工具:执行途中工具行上的那一句
            case "search_music":
                return Named(argumentsJson, "query", query => Tr.F(MusicLang.Ai.CallSearch, query));
            case "list_radio_stations":
            {
                // 没给关键词是列全部,给了就是搜。
                var query = Arg(argumentsJson, "query");
                return query.Length == 0
                    ? Tr.R(MusicLang.Ai.CallListStations)
                    : Tr.F(MusicLang.Ai.CallSearchStations, query);
            }

            case "list_favorite_tracks":
                return Tr.R(MusicLang.Ai.CallListFavorites);
            case "music_stats":
                return Tr.R(MusicLang.Ai.CallStats);
            case "music_albums":
                return Tr.R(MusicLang.Ai.CallListAlbums);
            case "music_artists":
                return Tr.R(MusicLang.Ai.CallListArtists);
            case "list_music_playlists":
                return Tr.R(MusicLang.Ai.CallListPlaylists);
            case "queue_info":
                return Tr.R(MusicLang.Ai.CallQueueInfo);
            default:
                return null;
        }
    }

    /// <summary>读一个字符串参数;坏 JSON、非对象、不是字符串都当没给。</summary>
    private static string Arg(string argumentsJson, string name) =>
        ToolResultJson.TryOpenObject(argumentsJson, out var root) ? ToolResultJson.Str(root, name) : string.Empty;

    /// <summary>靠一个名字参数说话的调用:名字为空就不认领。</summary>
    private static string? Named(string argumentsJson, string name, Func<string, string> describe)
    {
        var value = Arg(argumentsJson, name);
        return value.Length == 0 ? null : describe(value);
    }
}
