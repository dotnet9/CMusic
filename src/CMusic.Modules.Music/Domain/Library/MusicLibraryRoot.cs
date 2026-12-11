using CMusic.Infrastructure.Music;

namespace CMusic.Modules.Music.Domain.Library;

/// <summary>
/// 音乐库根目录(值对象):库内路径与完整路径互转。
/// 容器注入这个,不向容器注册裸字符串。
/// </summary>
public sealed record MusicLibraryRoot(string Folder)
{
    /// <summary>库内相对路径 → 完整路径(已是绝对路径的原样返回)。</summary>
    public string FullPathOf(string filePath) =>
        Path.IsPathRooted(filePath) ? filePath : Path.Combine(Folder, filePath);

    /// <summary>绝对路径 → 库内相对路径(不在根下原样返回;M3U 导入对账用)。</summary>
    public string RelativePathOf(string fullPath)
    {
        var root = Path.GetFullPath(Folder);
        var full = Path.GetFullPath(fullPath);
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? Path.GetRelativePath(root, full) : fullPath;
    }
}
