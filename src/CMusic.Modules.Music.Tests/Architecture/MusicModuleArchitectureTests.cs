using System.Text.RegularExpressions;
using Xunit;

namespace CMusic.Modules.Music.Tests.Architecture;

/// <summary>
/// 音乐模块内部(DDD 四层样板)的守门:依赖只朝一个方向(Domain / Application / Infrastructure 不得认 ViewModels 与 Views,
/// Domain 与 Application 还不得认 Infrastructure)、一个源码文件只声明一个类型、命名空间跟目录走。
/// 注释里的文字不算引用。
/// </summary>
public sealed class MusicModuleArchitectureTests
{
    private static readonly Lazy<string[]> SourceFiles = new(() =>
        Directory.EnumerateFiles(Path.Combine(FindRepoRoot(), "src", "CMusic.Modules.Music"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && !file.EndsWith(".g.cs"))
            .ToArray());

    private static readonly Dictionary<string, string[]> BannedBelow = new()
    {
        ["Domain"] = ["Application", "Infrastructure", "ViewModels", "Views"],
        ["Application"] = ["Infrastructure", "ViewModels", "Views"],
        ["Infrastructure"] = ["ViewModels", "Views"],
    };

    [Fact]
    public void Layers_DependOnlyInward()
    {
        var offenders = new List<string>();
        foreach (var file in SourceFiles.Value)
        {
            var layer = Path.GetRelativePath(Path.Combine(FindRepoRoot(), "src", "CMusic.Modules.Music"), file)
                .Split(Path.DirectorySeparatorChar)[0];
            if (!BannedBelow.TryGetValue(layer, out var banned))
            {
                continue;
            }

            var code = StripComments(File.ReadAllText(file));
            offenders.AddRange(banned
                .Where(name => code.Contains($"CMusic.Modules.Music.{name}."))
                .Select(name => $"{layer} 层越界引用 {name} 层({Path.GetRelativePath(FindRepoRoot(), file)})"));
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void SourceFiles_DeclareExactlyOneTypeEach()
    {
        var offenders = SourceFiles.Value
            .Select(file => (File: Path.GetRelativePath(FindRepoRoot(), file), Types: TypeNames(StripComments(File.ReadAllText(file)))))
            .Where(entry => entry.Types.Count > 1)
            .Select(entry => $"{entry.File}:{string.Join(", ", entry.Types)}")
            .ToList();

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void Namespaces_FollowFolders()
    {
        var offenders = new List<string>();
        foreach (var file in SourceFiles.Value)
        {
            var parts = Path.GetRelativePath(Path.Combine(FindRepoRoot(), "src", "CMusic.Modules.Music"), file)
                .Split(Path.DirectorySeparatorChar);
            var expected = "CMusic.Modules.Music" + (parts.Length > 1 ? "." + string.Join('.', parts[..^1]) : string.Empty);
            var declared = Regex.Match(StripComments(File.ReadAllText(file)), @"^namespace\s+([\w.]+)\s*[;{]", RegexOptions.Multiline);
            if (declared.Success && declared.Groups[1].Value != expected)
            {
                offenders.Add($"{string.Join('/', parts)}:{declared.Groups[1].Value} ≠ {expected}");
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    private static string StripComments(string source) =>
        Regex.Replace(source, @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);

    private static List<string> TypeNames(string code) =>
        Regex.Matches(code,
                @"^(?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|ref|file)\s+)*(?:class|interface|struct|enum|record(?:\s+(?:class|struct))?|delegate\s+\S+)\s+(\w+)",
                RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value)
            .ToList();

    private static string FindRepoRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CMusic.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("找不到仓库根(CMusic.slnx)。");
    }
}
