using Xunit;

namespace CMusic.Architecture.Tests.Dependencies;

/// <summary>
/// 工程边界:每个工程只许引用依赖矩阵点名的工程(可拆性的守门——越界引用直接红,将来按层拆仓才快)。
/// </summary>
public sealed class DependencyMatrixTests
{
    private static readonly ProjectGraph Graph = ProjectGraph.Load(RepoRoot.Locate());

    [Theory]
    [InlineData("CMusic.Core", new string[0])]
    [InlineData("CMusic.Playback", new[] { "CMusic.Core" })]
    [InlineData("CMusic.Content", new[] { "CMusic.Core", "CMusic.Playback" })]
    [InlineData("CMusic.Infrastructure", new[] { "CMusic.Core", "CMusic.Playback", "CMusic.Content" })]
    [InlineData("CMusic.Shell", new[] { "CMusic.Core", "CMusic.Playback", "CMusic.Content", "CMusic.Infrastructure" })]
    [InlineData("CMusic.Modules.Music", new[] { "CMusic.Core", "CMusic.Playback", "CMusic.Content", "CMusic.Infrastructure", "CMusic.Shell" })]
    [InlineData("CMusic.App", new[] { "CMusic.Shell", "CMusic.Modules.Music" })]
    public void Project_OnlyReferencesWhatTheMatrixAllows(string project, string[] allowed)
    {
        Assert.True(Graph.Projects.ContainsKey(project), $"仓库里缺少工程 {project}");

        var offenders = Graph.Projects[project].References
            .Where(reference => !allowed.Contains(reference))
            .ToList();

        Assert.True(offenders.Count == 0, $"{project} 越界引用 {string.Join(", ", offenders)}(依赖矩阵)");
    }
}
