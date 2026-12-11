using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Radio;
using System.Text.Json;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 内置电台源播种(开库时):出厂清单(Resources/Sources/music-radio.json)随包覆盖到产品数据目录 Sources/,
/// 再逐条确保在场(同 kind + url 已在即跳过);网络失败留给下次开库重试。
/// 数据根为空(Snaps / 测试态)不播种,免得相对当前目录写脏工作目录。
/// </summary>
public static class BuiltinRadioSeeder
{
    /// <summary>清单文件名(包内与产品数据目录同名)。</summary>
    public const string ManifestName = "music-radio.json";

    public static async Task SeedAsync(MusicSourceListViewModel sources, string? dataRoot, string language)
    {
        if (string.IsNullOrWhiteSpace(dataRoot))
        {
            return;
        }

        var seedDir = Path.Combine(dataRoot, "Sources");
        Directory.CreateDirectory(seedDir);
        var path = Path.Combine(seedDir, ManifestName);
        // 内置清单是出厂资产:随包覆盖 seedDir,清单升级随包触达存量安装(手改源走界面添加)。
        var bundled = Path.Combine(AppContext.BaseDirectory, "Resources", "Sources", ManifestName);
        if (File.Exists(bundled))
        {
            File.Copy(bundled, path, overwrite: true);
        }

        if (!File.Exists(path))
        {
            return;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (!doc.RootElement.TryGetProperty("sources", out var entries))
        {
            return;
        }

        // 播种前源自愈:同 kind + url 重复源合并保留最早(历史版本无查重入库的存量清理)。
        sources.PruneDuplicates();
        foreach (var source in entries.EnumerateArray())
        {
            if (BuiltinSeedManifest.ToConfig(source, language) is not { } config
                || sources.HasSource(config.Kind, config.Url))
            {
                continue;
            }

            await sources.AddConfiguredAsync(config);
        }
    }
}
