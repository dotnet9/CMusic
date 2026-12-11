using CMusic.Modules.Music.ViewModels.Settings.Cards;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings.Cards;

/// <summary>「检测连接」:按表单草稿的地址真发探测(测试注入假探针),地址为空、HTTP 异常、非 2xx 如实回报。</summary>
public sealed class AiConfigFormTests
{
    private static AiConfigForm Form(Func<string, string?, Task<(int? Status, Exception? Error)>> probe) =>
        new(probe);

    [Fact]
    public async Task EmptyUrl_IsRejected_WithoutProbing()
    {
        Exception? probed = null;
        var form = Form((_, _) => { probed = new Exception("不该探"); return Task.FromResult(((int?)200, (Exception?)null)); });

        var (ok, detail) = await form.TestConnectionAsync();

        Assert.False(ok);
        Assert.Null(probed); // 地址为空在本地就挡下,探针根本不出发
        Assert.Contains("ProbeNeedUrl", detail);
    }

    [Fact]
    public async Task Ok2xx_ReportsSuccess()
    {
        string? seenUrl = null;
        string? seenKey = null;
        var form = Form((url, key) =>
        {
            seenUrl = url;
            seenKey = key;
            return Task.FromResult(((int?)200, (Exception?)null));
        });
        form.BaseUrl = "http://localhost:11434/v1/";
        form.ApiKey = "sk-1";

        var (ok, detail) = await form.TestConnectionAsync();

        Assert.True(ok);
        Assert.Contains("ProbeOk", detail);
        Assert.Equal("http://localhost:11434/v1", seenUrl); // 去尾斜杠再拼 /models
        Assert.Equal("sk-1", seenKey);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(500)]
    public async Task NonOkStatus_ReportsTheCode(int code)
    {
        var form = Form((_, _) => Task.FromResult(((int?)code, (Exception?)null)));
        form.BaseUrl = "http://x";

        var (ok, detail) = await form.TestConnectionAsync();

        Assert.False(ok);
        Assert.Contains("ProbeBadStatus", detail); // 测试态资源只回键名
    }

    [Fact]
    public async Task ProbeException_ReportsTheMessage()
    {
        var form = Form((_, _) => Task.FromException<(int? Status, Exception? Error)>(new InvalidOperationException(" refused")));
        form.BaseUrl = "http://x";

        var (ok, detail) = await form.TestConnectionAsync();

        Assert.False(ok);
        Assert.Contains("ProbeFailed", detail); // 测试态资源只回键名
    }
}
