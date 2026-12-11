using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Radio;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Settings.Cards;

/// <summary>
/// 「在线音源」卡的添加表单(M171,恢复 M159b 随卡删除的入口):类型单选 + 名称(可空) + 地址,
/// 校验走领域规则 <see cref="MusicSourceAddress" />,通过即交源清单 <see cref="MusicSourceListViewModel.AddConfiguredAsync" />
/// (与内置清单播种同一入库链路);错误留在表单行内,不收起。
/// </summary>
public sealed partial class SourceAddForm : ObservableObject
{
    private readonly MusicSourceListViewModel _sources;

    public SourceAddForm(MusicSourceListViewModel sources)
    {
        _sources = sources;
    }

    /// <summary>可添加的源类型(单选键面顺序;自建 API 在前——它是「稳定免费完整音乐源」的正解入口)。</summary>
    public IReadOnlyList<string> Kinds { get; } =
        [MusicSourceKinds.MusicApi, MusicSourceKinds.GdMusic, MusicSourceKinds.M3u];

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Url { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Kind { get; set; } = MusicSourceKinds.MusicApi;

    /// <summary>行内错误(空串 = 无错;提交失败不收起表单,与歌单编辑表单同一交互)。</summary>
    [ObservableProperty]
    public partial string Error { get; set; } = string.Empty;

    /// <summary>类型键面文案(自建音乐 API / GD 兼容聚合 / M3U 电台清单)。</summary>
    public string KindLabel(string kind) => MusicSourceKindText.Label(kind);

    // 三枚类型单选的键面与选中态(单选组走 rowopt,同外观卡键面):
    public string ApiKindLabel => KindLabel(MusicSourceKinds.MusicApi);
    public string GdKindLabel => KindLabel(MusicSourceKinds.GdMusic);
    public string M3uKindLabel => KindLabel(MusicSourceKinds.M3u);

    public bool IsApiKind => Kind == MusicSourceKinds.MusicApi;
    public bool IsGdKind => Kind == MusicSourceKinds.GdMusic;
    public bool IsM3uKind => Kind == MusicSourceKinds.M3u;

    /// <summary>类型单选(键面点一下即换;占位随类型走)。</summary>
    [RelayCommand]
    private void SelectKind(string kind) => Kind = kind;

    partial void OnKindChanged(string value)
    {
        OnPropertyChanged(nameof(IsApiKind));
        OnPropertyChanged(nameof(IsGdKind));
        OnPropertyChanged(nameof(IsM3uKind));
        OnPropertyChanged(nameof(UrlPlaceholder));
    }

    /// <summary>地址占位随类型走:自建 API 填服务地址,电台清单填 .m3u 链接。</summary>
    public string UrlPlaceholder => Kind == MusicSourceKinds.M3u
        ? Tr.R(Lang.Settings.PlaceholderM3u)
        : Tr.R(Lang.Settings.PlaceholderApi);

    /// <summary>提交(测试与宿主路径直接调;命令键经 <see cref="SubmitCommand" /> 走同一实现)。</summary>
    public Task SubmitAsync() => SubmitCore();

    /// <summary>提交键:校验通过交源清单入库;名称空取主机名;成功清空表单,失败错误留行内。</summary>
    [RelayCommand]
    private Task Submit() => SubmitCore();

    private async Task SubmitCore()
    {
        if (MusicSourceAddress.IsBlank(Url))
        {
            Error = Tr.R(Lang.Settings.UrlRequired);
            return;
        }

        if (!MusicSourceAddress.TryParse(Url, allowLocalFile: Kind == MusicSourceKinds.M3u, out var address))
        {
            Error = Tr.R(Lang.Settings.UrlInvalid);
            return;
        }

        await _sources.AddConfiguredAsync(new MusicSourceConfig(
            string.IsNullOrWhiteSpace(Name) ? address.DefaultName : Name.Trim(),
            Kind,
            address.Text));
        Name = string.Empty;
        Url = string.Empty;
        Error = string.Empty;
    }
}
