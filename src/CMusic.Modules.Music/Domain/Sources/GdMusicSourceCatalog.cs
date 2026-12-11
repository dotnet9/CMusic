namespace CMusic.Modules.Music.Domain.Sources;

/// <summary>
/// GD 音乐台聚合的曲库源目录(原型标题栏搜索的「曲库源」下拉):上游一次聚合十家,
/// 一次检索只走其中一家(请求带 source 参数)。默认 QQ 音乐(原型定稿)。
/// Id 即 GD 请求的 source 参数,搜索结果落库的歌曲 SourceId 也用它,
/// 起播解析(Playback 地址)跟着同一 id 走,选了哪家就播哪家。显示名在视图层(i18n)。
/// </summary>
public static class GdMusicSourceCatalog
{
    /// <summary>单个曲库源选项:Id = GD 请求的 source 参数。</summary>
    public sealed record GdSourceOption(string Id);

    public static readonly GdSourceOption Tencent = new("tencent");
    public static readonly GdSourceOption Netease = new("netease");
    public static readonly GdSourceOption Kuwo = new("kuwo");
    public static readonly GdSourceOption Tidal = new("tidal");
    public static readonly GdSourceOption Qobuz = new("qobuz");
    public static readonly GdSourceOption Joox = new("joox");
    public static readonly GdSourceOption Bilibili = new("bilibili");
    public static readonly GdSourceOption Apple = new("apple");
    public static readonly GdSourceOption Ytmusic = new("ytmusic");
    public static readonly GdSourceOption Embeat = new("embeat");

    /// <summary>下拉顺序:QQ 音乐(默认)打头,其余照原型下拉顺序。</summary>
    public static readonly GdSourceOption[] Options =
        [Tencent, Netease, Kuwo, Tidal, Qobuz, Joox, Bilibili, Apple, Ytmusic, Embeat];

    /// <summary>默认曲库源(首装默认:网易云——2026-12-07 实测上游已下架 tencent/kuwo/tidal;
    /// 之后默认项 = 上次检索成功的源,由 <see cref="ICatalogSourceMemory" /> 落库记忆)。</summary>
    public static readonly GdSourceOption Default = Netease;
}
