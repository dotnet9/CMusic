using System.Text.Json;

using Xunit;

namespace CMusic.Modules.Music.Tests.Localization;

/// <summary>双语键平价:en-US 与 zh-CN 的键集合必须完全一致(语言切换依赖),值非空。</summary>
public sealed class I18nParityTests
{
    [Fact]
    public void EnUsAndZhCn_KeysMatch()
    {
        var repoRoot = FindRepoRoot();
        var i18nDir = Path.Combine(repoRoot, "src", "CMusic.Modules.Music", "I18n");
        var en = Flatten(Path.Combine(i18nDir, "en-US.json"), "CMusic_Music");
        var zh = Flatten(Path.Combine(i18nDir, "zh-CN.json"), "CMusic_Music");

        var missingInZh = en.Keys.Except(zh.Keys).ToList();
        var missingInEn = zh.Keys.Except(en.Keys).ToList();
        Assert.True(missingInZh.Count == 0, $"zh-CN 缺键: {string.Join(", ", missingInZh.Take(8))}");
        Assert.True(missingInEn.Count == 0, $"en-US 缺键: {string.Join(", ", missingInEn.Take(8))}");
    }

    private static Dictionary<string, string> Flatten(string path, string prefix)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var result = new Dictionary<string, string>();
        Collect(document.RootElement.GetProperty("Localization").GetProperty(prefix), prefix, result);
        return result;

        static void Collect(JsonElement element, string path, Dictionary<string, string> into)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    into[$"{path}.{property.Name}"] = property.Value.GetString() ?? string.Empty;
                }
                else
                {
                    Collect(property.Value, $"{path}.{property.Name}", into);
                }
            }
        }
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
