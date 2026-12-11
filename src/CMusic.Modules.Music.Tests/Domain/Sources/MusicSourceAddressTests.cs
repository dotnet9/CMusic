using CMusic.Modules.Music.Domain.Sources;
using Xunit;

namespace CMusic.Modules.Music.Tests.Domain.Sources;

/// <summary>源地址值对象:什么算合法地址只在这里判一次(侧栏加源与设置页表单共用);缺省源名取主机名。</summary>
public sealed class MusicSourceAddressTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsBlank_TrueWhenNothingWasTyped(string? text)
    {
        Assert.True(MusicSourceAddress.IsBlank(text));
        Assert.False(MusicSourceAddress.TryParse(text, allowLocalFile: false, out _));
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("example.com/list.m3u")]
    [InlineData("ftp://example.com/list.m3u")]
    [InlineData("/relative/list.m3u")]
    public void TryParse_RejectsWhatIsNotAnAbsoluteHttpAddress(string text)
    {
        Assert.False(MusicSourceAddress.TryParse(text, allowLocalFile: false, out _));
    }

    [Theory]
    [InlineData("http://example.com/list.m3u", "example.com", "http")]
    [InlineData("https://de1.radio-browser.info/api/json/stations/search?language=chinese&limit=100", "de1.radio-browser.info", "https")]
    [InlineData("  http://127.0.0.1:9/snap.m3u  ", "127.0.0.1", "http")]
    public void TryParse_AcceptsHttpAndHttps_TrimsAndKeepsTheOriginalText(string text, string host, string scheme)
    {
        Assert.True(MusicSourceAddress.TryParse(text, allowLocalFile: false, out var address));

        Assert.Equal(scheme, address!.Uri.Scheme);
        Assert.Equal(host, address.Uri.Host);
        Assert.Equal(text.Trim(), address.Text); // 入库与查重用原文
        Assert.Equal(host, address.DefaultName);
    }

    [Theory]
    [InlineData("file:///E:/Music/radio/list.m3u")]
    [InlineData("file://localhost/E:/Music/radio/list.m3u")]
    public void TryParse_LocalFileOnlyWhenAllowed_AndNamesItAfterTheFile(string text)
    {
        Assert.False(MusicSourceAddress.TryParse(text, allowLocalFile: false, out _)); // 在线音源不认本地清单

        Assert.True(MusicSourceAddress.TryParse(text, allowLocalFile: true, out var address));

        Assert.Equal(Uri.UriSchemeFile, address!.Uri.Scheme);
        Assert.Equal("list", address.DefaultName);
    }

    [Fact]
    public void TryParse_OutParamStaysNullWhenRejected()
    {
        Assert.False(MusicSourceAddress.TryParse("nope", allowLocalFile: true, out var address));

        Assert.Null(address);
    }
}
