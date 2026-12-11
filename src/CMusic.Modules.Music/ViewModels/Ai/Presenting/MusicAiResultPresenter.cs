using System.Text.Encodings.Web;
using System.Text.Json;
using CMusic.Shell.ViewModels.Ai.Cards;
using CMusic.Shell.ViewModels.Ai.Presenting;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Ai.Presenting;

/// <summary>
/// 音乐工具的结果讲解员:把只读工具的返回讲成一张结果卡(原型 .ai-result)——搜到的 / 收藏的曲目一行一首、
/// 尾上带「播放」键(是一次 play_music 调用请求:精确到这一首的 file,同卡曲目整列入队、从点的那首起播;照原型走审批档);
/// 曲库统计讲成一行概览;专辑 / 歌手 / 歌单 / 电台站点各一行一条、不带动作。
/// 只读返回里的字段、不查库;失败回执、坏 JSON、空结果不出卡。
/// </summary>
public sealed class MusicAiResultPresenter : IAiResultPresenter
{
    /// <summary>一张卡最多画几行(曲库搜索缺省回 20 条;入队的列不受此限)。</summary>
    public const int MaxRows = 6;

    /// <summary>「播放」键带上的队列上限。</summary>
    public const int MaxQueue = 50;

    private static readonly JsonSerializerOptions Json = new()
    {
        // 路径保持可读(参数摘要在共享整页视图里会露出来)。
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public AiResultCard? PresentResult(string toolName, string resultJson)
    {
        if (!ToolResultJson.TryOpenPayload(resultJson, out var payload))
        {
            return null;
        }

        return toolName switch
        {
            "search_music" => Tracks(payload, "♫", withAlbum: true),
            "list_favorite_tracks" => Tracks(payload, "♡", withAlbum: false),
            "music_stats" => Stats(payload),
            "music_albums" => Rows(payload, "albums", "album", "▤",
                album => Join(ToolResultJson.Str(album, "artist"), Count(album, "tracks"))),
            "music_artists" => Rows(payload, "artists", "name", "♪", artist =>
                ToolResultJson.Long(artist, "tracks") is { } tracks
                    ? Tr.F(MusicLang.Ai.ResultArtistDetailFormat, Number(tracks),
                        Number(ToolResultJson.Long(artist, "albums") ?? 0))
                    : null),
            "list_music_playlists" => Rows(payload, "playlists", "name", "☰",
                playlist => Count(playlist, "tracks")),
            "list_radio_stations" => Rows(payload, "stations", "name", "◉",
                station => BlankAsNull(ToolResultJson.Str(station, "group"))),
            _ => null,
        };
    }

    /// <summary>曲目卡(搜索结果 / 收藏):每行一首 + 「播放」键;队列 = 这次返回里的全部曲目(按返回顺序),从点的那一首起播。</summary>
    private static AiResultCard? Tracks(JsonElement payload, string glyph, bool withAlbum)
    {
        var tracks = ToolResultJson.List(payload, "tracks");
        var queue = tracks.Select(t => ToolResultJson.Str(t, "file"))
            .Where(file => file.Length > 0)
            .Distinct()
            .Take(MaxQueue)
            .ToList();
        if (queue.Count == 0)
        {
            return null;
        }

        var rows = tracks.Take(MaxRows).Select(track =>
        {
            var file = ToolResultJson.Str(track, "file");
            var title = ToolResultJson.Str(track, "title");
            return new AiResultRow(
                title,
                withAlbum
                    ? Join(ToolResultJson.Str(track, "artist"), ToolResultJson.Str(track, "album"))
                    : BlankAsNull(ToolResultJson.Str(track, "artist")),
                glyph,
                file.Length == 0
                    ? null
                    : new AiResultAction(
                        Tr.R(MusicLang.Ai.PlayKey), "play_music",
                        JsonSerializer.Serialize(new { file, queue }, Json),
                        Tr.F(MusicLang.Ai.CallPlay, title)));
        }).ToList();
        return new AiResultCard(rows);
    }

    /// <summary>曲库概览一行(原型:「1,286 首歌曲」/「96 张专辑 · 214 位歌手」),没有图标位与动作。</summary>
    private static AiResultCard? Stats(JsonElement payload) =>
        ToolResultJson.Long(payload, "tracks") is { } tracks
            ? new AiResultCard(
            [
                new AiResultRow(
                    Tr.F(MusicLang.Ai.ResultSongsFormat, Number(tracks)),
                    Tr.F(MusicLang.Ai.ResultAlbumsArtistsFormat,
                        Number(ToolResultJson.Long(payload, "albums") ?? 0),
                        Number(ToolResultJson.Long(payload, "artists") ?? 0))),
            ])
            : null;

    /// <summary>「一列对象、各带名字」的返回(专辑 / 歌手 / 歌单 / 电台站点):一行一条,不带动作。</summary>
    private static AiResultCard? Rows(JsonElement payload, string list, string name, string glyph,
        Func<JsonElement, string?> subline)
    {
        var rows = ToolResultJson.List(payload, list)
            .Take(MaxRows)
            .Select(item => new AiResultRow(ToolResultJson.Str(item, name), subline(item), glyph))
            .ToList();
        return rows.Count == 0 ? null : new AiResultCard(rows);
    }

    private static string? Count(JsonElement element, string name) =>
        ToolResultJson.Long(element, name) is { } count ? Tr.F(MusicLang.Ai.ResultTracksFormat, Number(count)) : null;

    /// <summary>千分位(原型「1,286 首歌曲」)。</summary>
    private static string Number(long value) => value.ToString("N0");

    /// <summary>用「 · 」接上非空的几段;都空返回 null(小字位不画)。</summary>
    private static string? Join(params string?[] parts) =>
        BlankAsNull(string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part))));

    private static string? BlankAsNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
