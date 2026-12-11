using System.Reflection;
using System.Reflection.Emit;
using CMusic.Modules.Music.ViewModels.Settings;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings;

/// <summary>产品版本号:信息版本去掉源码提交号;没有信息版本退回程序集版本。</summary>
public sealed class AppVersionTests
{
    [Fact]
    public void InformationalVersion_DropsTheSourceCommitSuffix()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("versioned") { Version = new Version(9, 9, 9, 9) }, AssemblyBuilderAccess.Run);
        assembly.SetCustomAttribute(
            new CustomAttributeBuilder(
                typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!,
                ["1.2.3+e7f3deb7accc"]));
        assembly.DefineDynamicModule("versioned").CreateGlobalFunctions();

        Assert.Equal("1.2.3", AppVersion.Of(assembly));
    }

    [Fact]
    public void WithoutInformationalVersion_FallsBackToTheThreePartAssemblyVersion()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("plain") { Version = new Version(1, 2, 3, 4) }, AssemblyBuilderAccess.Run);
        assembly.DefineDynamicModule("plain").CreateGlobalFunctions();

        Assert.Equal("1.2.3", AppVersion.Of(assembly));
    }

    [Fact]
    public void TestAssembly_HasAReadableVersion()
    {
        var version = AppVersion.Of(typeof(AppVersionTests).Assembly);

        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.DoesNotContain("+", version);
    }
}
