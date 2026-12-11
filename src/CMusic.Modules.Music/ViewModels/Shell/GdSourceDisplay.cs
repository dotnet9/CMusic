using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>标题栏「曲库源」下拉的显示项:Id = GD 请求参数(绑 Search.GdSource),Title = 解码后的显示名。</summary>
public sealed class GdSourceDisplay
{
    public GdSourceDisplay(string id, string title)
    {
        Id = id;
        Title = title;
    }

    public string Id { get; }

    public string Title { get; }

    /// <summary>下拉框文本兜底(列表走 ItemTemplate 绑 Title)。</summary>
    public override string ToString() => Title;

    /// <summary>曲库源 Id → 本语言显示名(目录在 Domain 只存 Id,显示名是视图层的事;提示语也用它)。</summary>
    public static string TitleOf(string id) => Tr.R(id switch
    {
        "tencent" => Lang.Search.GdTencent,
        "netease" => Lang.Search.GdNetease,
        "kuwo" => Lang.Search.GdKuwo,
        "tidal" => Lang.Search.GdTidal,
        "qobuz" => Lang.Search.GdQobuz,
        "joox" => Lang.Search.GdJoox,
        "bilibili" => Lang.Search.GdBilibili,
        "apple" => Lang.Search.GdApple,
        "ytmusic" => Lang.Search.GdYtmusic,
        "embeat" => Lang.Search.GdEmbeat,
        _ => id,
    });
}
