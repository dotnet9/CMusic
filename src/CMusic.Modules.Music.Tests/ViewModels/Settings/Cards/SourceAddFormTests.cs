using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Settings.Cards;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings.Cards;

/// <summary>
/// 「在线音源」卡(M171,恢复随卡删除的入口):添加表单的三态校验与入库、清单现取现刷。
/// 添加走 <see cref="MusicSourceListViewModel.AddConfiguredAsync" /> 与播种同一链路;musicapi/gdmusic
/// 无站点清单可拉,不碰网络。
/// </summary>
public sealed class SourceAddFormTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public async Task BlankUrl_LeavesTheErrorInline_AndAddsNothing()
    {
        var form = new SourceAddForm(_lib.Module.SourceList);

        await form.SubmitAsync();

        Assert.NotEqual(string.Empty, form.Error); // 错误留行内,不收起表单
        Assert.False(_lib.Module.SourceList.HasAny);
    }

    [Theory]
    [InlineData("musicapi", "ftp://nope.example")]
    [InlineData("musicapi", "不是地址")]
    [InlineData("musicapi", "file:///C:/temp/x.m3u")] // 搜歌源只认 http/https(MusicSourceAddress)
    public async Task InvalidUrl_RejectsByKindRules(string kind, string url)
    {
        var form = new SourceAddForm(_lib.Module.SourceList) { Kind = kind, Url = url };

        await form.SubmitAsync();

        Assert.NotEqual(string.Empty, form.Error);
        Assert.False(_lib.Module.SourceList.HasAny);
    }

    [Fact]
    public async Task ValidApiUrl_SubmitsConfig_AndClearsTheForm()
    {
        var form = new SourceAddForm(_lib.Module.SourceList)
        {
            Kind = MusicSourceKinds.MusicApi,
            Url = "http://127.0.0.1:8802",
        };

        await form.SubmitAsync();

        Assert.Equal(string.Empty, form.Error); // 成功清错收场
        Assert.Equal(string.Empty, form.Url);
        Assert.True(_lib.Module.SourceList.HasSource(MusicSourceKinds.MusicApi, "http://127.0.0.1:8802"));
    }

    [Fact]
    public async Task BlankName_TakesTheHostName()
    {
        var form = new SourceAddForm(_lib.Module.SourceList)
        {
            Kind = MusicSourceKinds.MusicApi,
            Url = "http://192.168.1.10:8802",
        };

        await form.SubmitAsync();

        var added = Assert.Single(_lib.Module.SourceList.SearchSources);
        Assert.Contains("192.168.1.10", added.Name); // 名称空取主机名(MusicSourceAddress.DefaultName)
    }

    [Fact]
    public async Task M3uKind_AllowsLocalFile_WhileApiKindDoesNot()
    {
        var form = new SourceAddForm(_lib.Module.SourceList) { Kind = MusicSourceKinds.M3u };

        form.Url = "file:///D:/radio/streams.m3u";
        await form.SubmitAsync();
        Assert.True(_lib.Module.SourceList.HasSource(MusicSourceKinds.M3u, "file:///D:/radio/streams.m3u")); // 本地清单放行
    }
}

/// <summary>「在线音源」卡编排:清单现取现刷、行增删驱动引导行显隐、换库跟随新清单。</summary>
public sealed class SourcesCardTests : IDisposable
{
    private readonly MusicTestLibrary _lib = new();

    public void Dispose() => _lib.Dispose();

    [Fact]
    public void Refresh_PicksUpTheCurrentList_AndFollowsRowChanges()
    {
        var card = new SourcesCard(() => _lib.Module.SourceList);
        Assert.False(card.HasSources); // 测试清单未播种:空引导行

        card.List!.ReloadRows();
        Assert.NotNull(card.Form);

        // 添一行(经表单同一入库链路)→ 行集合变化驱动 HasSources(经 spy 通知)
        var form = card.Form!;
        form.Kind = MusicSourceKinds.MusicApi;
        form.Url = "http://127.0.0.1:8802";
        form.SubmitAsync().Wait();

        Assert.True(card.HasSources);
    }

    [Fact]
    public async Task Refresh_FollowsANewList_WhenTheLibraryIsSwitched()
    {
        using var switched = new MusicTestLibrary();
        var current = _lib.Module.SourceList;
        var card = new SourcesCard(() => current);

        current = switched.Module.SourceList; // 换库:工厂吐新清单
        card.Refresh();

        Assert.Same(switched.Module.SourceList, card.List);
        await Task.CompletedTask;
    }
}
