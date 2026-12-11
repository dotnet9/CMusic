using System.Text.Json;
using CMusic.Modules.Music.Infrastructure.Sources;
using Xunit;

namespace CMusic.Modules.Music.Tests.Infrastructure.Sources;

/// <summary>
/// 出厂源清单解析:语言感知条目(nameByLang/urlByLang)按界面语言取用、缺映射回落基础字段;
/// 清单契约(格式/kind 全受支持/语言映射齐全/参数合理)守护出厂资产。
/// </summary>
public sealed class BuiltinSeedManifestTests
{
    private static JsonElement Entry(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void ResolveByLang_ZhPicksChineseMapping()
    {
        var entry = Entry("""
        {
          "name": "RadioBrowser Community Radio",
          "nameByLang": { "zh": "社区电台(中文)", "en": "RadioBrowser Community Radio" },
          "kind": "radio-browser",
          "url": "https://de1.api.radio-browser.info/json/stations/search?limit=200",
          "urlByLang": {
            "zh": "https://de1.api.radio-browser.info/json/stations/search?limit=200&language=chinese",
            "en": "https://de1.api.radio-browser.info/json/stations/search?limit=200&language=english"
          }
        }
        """);

        var (name, url) = BuiltinSeedManifest.ResolveByLang(entry, "zh");

        Assert.Equal("社区电台(中文)", name);
        Assert.Contains("language=chinese", url);
    }

    [Fact]
    public void ResolveByLang_EnPicksEnglishMapping()
    {
        var entry = Entry("""
        {
          "name": "base",
          "nameByLang": { "zh": "中文", "en": "english-name" },
          "url": "https://example.com/base",
          "urlByLang": { "zh": "https://example.com/zh", "en": "https://example.com/en" }
        }
        """);

        var (name, url) = BuiltinSeedManifest.ResolveByLang(entry, "en");

        Assert.Equal("english-name", name);
        Assert.Equal("https://example.com/en", url);
    }

    [Fact]
    public void ResolveByLang_UnmappedLanguageFallsBackToBaseFields()
    {
        var entry = Entry("""
        {
          "name": "base-name",
          "nameByLang": { "zh": "中文" },
          "url": "https://example.com/base",
          "urlByLang": { "zh": "https://example.com/zh" }
        }
        """);

        var (name, url) = BuiltinSeedManifest.ResolveByLang(entry, "fr");

        Assert.Equal("base-name", name);
        Assert.Equal("https://example.com/base", url);
    }

    [Fact]
    public void ToConfig_ExpandsKindSpecificParams()
    {
        var entry = Entry("""
        {
          "name": "GD音乐台",
          "kind": "gdmusic",
          "url": "https://music-api.gdstudio.xyz/api.php",
          "source": "netease",
          "br": 999
        }
        """);

        var config = BuiltinSeedManifest.ToConfig(entry, "zh");

        Assert.NotNull(config);
        Assert.Equal("gdmusic", config!.Kind);
        Assert.Equal("netease", config.SourceId);
        Assert.Equal(999, config.Br);
    }

    [Fact]
    public void Manifest_LocalMusicApiSeedIsOptedOut()
    {
        var root = FindRepoRoot();
        using var manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "Resources", "Sources", "music-radio.json")));
        var entry = manifest.RootElement.GetProperty("sources").EnumerateArray()
            .Single(s => s.GetProperty("kind").GetString() == "musicapi");

        Assert.Equal("http://127.0.0.1:8802", entry.GetProperty("url").GetString());
        Assert.False(entry.GetProperty("enabled").GetBoolean());
        Assert.Null(BuiltinSeedManifest.ToConfig(entry, "zh"));
    }

    [Fact]
    public void ToConfig_ExplicitlyEnabledSeedIsIncluded()
    {
        var entry = Entry("""
        {
          "name": "本机服务",
          "kind": "musicapi",
          "url": "http://127.0.0.1:8802",
          "enabled": true
        }
        """);

        var config = BuiltinSeedManifest.ToConfig(entry, "zh");

        Assert.NotNull(config);
        Assert.Equal("本机服务", config!.Name);
        Assert.Equal("http://127.0.0.1:8802", config.Url);
    }

    [Fact]
    public void ToConfig_MissingUrlReturnsNull()
    {
        var entry = Entry("""{ "name": "broken" }""");

        Assert.Null(BuiltinSeedManifest.ToConfig(entry, "zh"));
    }

    [Fact]
    public void Manifest_HoldsContract()
    {
        var root = FindRepoRoot();
        var manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "Resources", "Sources", "music-radio.json")));
        var sources = manifest.RootElement.GetProperty("sources");

        Assert.Equal("cmusic.sources", manifest.RootElement.GetProperty("format").GetString());
        Assert.True(sources.GetArrayLength() >= 10, "可达源应全部进出厂清单");

        foreach (var source in sources.EnumerateArray())
        {
            var name = source.GetProperty("name").GetString();
            Assert.False(string.IsNullOrWhiteSpace(name));
            // 语言感知全覆盖:每个条目都要有中英文名(播种按界面语言落库;基础名可英可中,zh 映射不要求等于基础名)。
            Assert.False(string.IsNullOrWhiteSpace(
                source.GetProperty("nameByLang").GetProperty("zh").GetString()), $"缺中文名:{name}");
            Assert.False(string.IsNullOrWhiteSpace(
                source.GetProperty("nameByLang").GetProperty("en").GetString()), $"缺英文名:{name}");
            Assert.True(
                CMusic.Modules.Music.Infrastructure.Sources.MusicSourceProviders.IsSupported(source.GetProperty("kind").GetString()),
                $"kind 不受支持:{name}");

            var url = source.GetProperty("url").GetString();
            Assert.True(Uri.TryCreate(url, UriKind.Absolute, out _), $"URL 非法:{name}");
        }

        // 语言感知条目:中英映射齐全,zh 指向中文台。
        var radioBrowser = sources.EnumerateArray()
            .First(s => s.GetProperty("kind").GetString() == "radio-browser");
        Assert.Equal("社区电台(中文)", radioBrowser.GetProperty("nameByLang").GetProperty("zh").GetString());
        Assert.Contains("language=chinese", radioBrowser.GetProperty("urlByLang").GetProperty("zh").GetString());
        Assert.Contains("language=english", radioBrowser.GetProperty("urlByLang").GetProperty("en").GetString());

        // 搜歌源默认最高码率(br=999 自动取无损)。
        var gd = sources.EnumerateArray().First(s => s.GetProperty("kind").GetString() == "gdmusic");
        Assert.Equal(999, gd.GetProperty("br").GetInt32());
    }

    [Fact]
    public void Manifest_AllReachableFamiliesPresent()
    {
        var root = FindRepoRoot();
        var manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "Resources", "Sources", "music-radio.json")));
        var urls = manifest.RootElement.GetProperty("sources").EnumerateArray()
            .Select(s => s.GetProperty("url").GetString() ?? string.Empty)
            .ToList();

        // 四族可达源:iptv-org / radio-browser / GD音乐台 / junguler(流派 m3u)。
        Assert.Contains(urls, u => u.Contains("iptv-org.github.io"));
        Assert.Contains(urls, u => u.Contains("radio-browser.info"));
        Assert.Contains(urls, u => u.Contains("music-api.gdstudio.xyz"));
        Assert.Equal(8, urls.Count(u => u.Contains("junguler.github.io")));
    }

    internal static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CMusic.slnx")))
        {
            dir = dir.Parent!;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
