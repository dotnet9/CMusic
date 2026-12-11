namespace CMusic.Modules.Music.Domain.Search;

/// <summary>在线搜歌结果里的一首歌(跨源统一形态;专辑/封面/歌词 id 由 GD 搜索响应补充)。</summary>
public sealed record OnlineSong(
    string SourceId, string SongId, string UrlId, string Name, string Artist,
    string Album = "", string PicId = "", string LyricId = "");
