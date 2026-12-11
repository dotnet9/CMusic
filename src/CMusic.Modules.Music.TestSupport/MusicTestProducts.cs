using CMusic.Shell.Product;
using CMusic.Shell.ViewModels;

namespace CMusic.Modules.Music.TestSupport;

/// <summary>
/// 测试用的卡带产品身份:与 brand/cmusic/product.json 同形(品牌 / 中文名 / 模块集 / 珊瑚色 / 默认深色)。
/// 数据根留空——开库时不播种出厂电台源(免得相对当前目录写脏工作目录),也不碰真实的产品数据。
/// </summary>
public static class MusicTestProducts
{
    public const string Id = "cmusic";

    public static readonly ShellProduct CMusic = ShellProductFileLoader.FromJson("""
        {
          "id": "cmusic", "brand": "CMusic", "chineseName": "卡带",
          "windowTitle": "本地优先的音乐库", "welcomeTagline": "自己的歌，自己收着",
          "welcomeOpenLabel": "打开音乐库", "welcomeCreateLabel": "新建音乐库",
          "welcomeHint": "选择一个音乐文件夹。", "wizardHeadline": "这个音乐库想拾起哪些能力?",
          "defaultModule": "music", "alwaysModules": ["music", "ai"],
          "optionalModules": [], "accentHex": "#E85570", "defaultAppearance": "dark",
          "defaultMcpPort": 17920, "recommendedModelId": "cmusic-qwen2.5:1.5b",
          "welcomeCases": [
            { "title": "帮我找一下 Tycho 的歌曲", "detail": "搜歌", "prompt": "帮我找一下 Tycho 的歌曲", "titleEn": "Find songs by Tycho", "detailEn": "Song search", "promptEn": "Find songs by Tycho" },
            { "title": "看看我收藏了哪些歌", "detail": "我的收藏", "prompt": "看看我收藏了哪些歌", "titleEn": "Show my favorites", "detailEn": "Favorites", "promptEn": "Show my favorites" },
            { "title": "统计一下我的音乐库", "detail": "曲库概览", "prompt": "统计一下我的音乐库", "titleEn": "Summarize my music library", "detailEn": "Library stats", "promptEn": "Summarize my music library" },
            { "title": "播放 Sunset Lover", "detail": "按描述播放", "prompt": "播放 Sunset Lover", "titleEn": "Play Sunset Lover", "detailEn": "Play by name", "promptEn": "Play Sunset Lover" },
            { "title": "添加一个电台源", "detail": "电台源管理", "prompt": "添加一个电台源", "titleEn": "Add a radio source", "detailEn": "Radio sources", "promptEn": "Add a radio source" },
            { "title": "帮我建一个歌单", "detail": "创建歌单", "prompt": "帮我建一个歌单", "titleEn": "Create a playlist", "detailEn": "Create playlist", "promptEn": "Create a playlist" }
          ]
        }
        """);
}
