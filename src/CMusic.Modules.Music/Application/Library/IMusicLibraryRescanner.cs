using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Application.Library;

/// <summary>曲库重扫(应用端口):读标签入库并维护封面缓存;TagLib 与目录细节在基础设施层。</summary>
public interface IMusicLibraryRescanner
{
    Task<MusicScanReport> ScanAsync(string musicFolder);
}
