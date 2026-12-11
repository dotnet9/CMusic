using CMusic.Shell.ViewModels;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Settings.Cards;

/// <summary>设置页「关于」卡:产品名与版本号(数据取自产品配置与程序集,不写死)。</summary>
public sealed class AboutCard
{
    private readonly string _version;

    public AboutCard(ShellProduct product, string version)
    {
        _version = version;
        ProductLine = $"{product.Brand} · {product.ChineseName}";
    }

    /// <summary>产品行:「CMusic · 卡带」。</summary>
    public string ProductLine { get; }

    /// <summary>说明行:产品定位 + 版本号。</summary>
    public string Summary => Tr.F(Lang.Settings.AboutSummaryFormat, _version);
}
