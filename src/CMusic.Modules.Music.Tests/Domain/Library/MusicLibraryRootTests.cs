using CMusic.Modules.Music.Domain.Library;
using CMusic.Modules.Music.TestSupport;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Library;

/// <summary>曲库根值对象:相对/完整路径互转。</summary>
public sealed class MusicLibraryRootTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "cmusic-root-test");

    [Fact]
    public void FullPathOf_CombinesRelativeAndKeepsAbsolute()
    {
        var root = new MusicLibraryRoot(Root);

        Assert.Equal(Path.Combine(Root, "a.mp3"), root.FullPathOf("a.mp3"));

        var absolute = Path.Combine(Path.GetTempPath(), "elsewhere.mp3");
        Assert.Equal(absolute, root.FullPathOf(absolute));
    }

    [Fact]
    public void RelativePathOf_OnlyRelativizesPathsUnderRoot()
    {
        var root = new MusicLibraryRoot(Root);

        Assert.Equal(Path.Combine("sub", "a.mp3"), root.RelativePathOf(Path.Combine(Root, "sub", "a.mp3")));

        var outside = Path.GetPathRoot(Path.GetTempPath()) is { } drive ? Path.Combine(drive, "outside.mp3") : "/outside.mp3";
        Assert.Equal(outside, root.RelativePathOf(outside));
    }

}
