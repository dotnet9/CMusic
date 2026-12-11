using System.Diagnostics;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Application.Library;

namespace CMusic.Modules.Music.Infrastructure.Scanning;

/// <summary>
/// 曲库重扫服务:扫描入库 + 清理封面缓存孤儿。只拿库句柄算缓存目录,标签读取交给共享层扫描器。
/// </summary>
public sealed class MusicLibraryRescanner : IMusicLibraryRescanner
{
    private readonly MusicDatabase _database;

    public MusicLibraryRescanner(MusicDatabase database)
    {
        _database = database;
    }

    public async Task<MusicScanReport> ScanAsync(string musicFolder)
    {
        var coverDir = Path.Combine(_database.DataDirectory, "CoverCache");
        var report = await Task.Run(() => MusicLibraryScanner.Scan(musicFolder, _database, coverCacheDir: coverDir));
        await Task.Run(() => PruneOrphanCovers(coverDir));
        return report;
    }

    /// <summary>清理封面缓存孤儿:删掉不再被任何曲目引用的缓存文件(扫描后自动维护)。</summary>
    private void PruneOrphanCovers(string coverDir)
    {
        try
        {
            if (!Directory.Exists(coverDir))
            {
                return;
            }

            var used = _database.GetUsedCoverPaths().ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(coverDir))
            {
                if (!used.Contains(file))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 缓存清理失败不影响曲库(下次扫描再试)。
            Trace.WriteLine($"[CMusic] 封面缓存清理失败:{ex.Message}");
        }
    }
}
