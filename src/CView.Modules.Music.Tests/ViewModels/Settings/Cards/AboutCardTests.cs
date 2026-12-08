using CView.Modules.Music.TestSupport;
using CView.Modules.Music.ViewModels.Settings;
using CView.Modules.Music.ViewModels.Settings.Cards;
using Xunit;
using Lang = CView.Modules.Music.Localization.Language;
using Tr = CView.Shell.Localization.Tr;

namespace CView.Modules.Music.Tests.ViewModels.Settings.Cards;

/// <summary>设置页「关于」卡:产品名取自产品配置,版本号由调用方给。</summary>
public sealed class AboutCardTests
{
    [Fact]
    public void ProductLine_IsBrandAndChineseName()
    {
        var card = new AboutCard(MusicTestProducts.CMusic, "0.0.1");

        Assert.Equal("CMusic · 卡带", card.ProductLine);
    }

    [Fact]
    public void Summary_CarriesTheVersion()
    {
        var card = new AboutCard(MusicTestProducts.CMusic, "1.2.3");

        Assert.Equal(Tr.F(Lang.Settings.AboutSummaryFormat, "1.2.3"), card.Summary);
    }
}
