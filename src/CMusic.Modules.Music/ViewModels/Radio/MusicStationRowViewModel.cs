using CMusic.Infrastructure.Music;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>电台卡行(原型 .radio-card:色块首字图 + 台名/分组/状态 + ♡ + ▶;点卡即播)。</summary>
public sealed partial class MusicStationRowViewModel : ObservableObject
{
    public MusicStationRowViewModel(MusicStation station, Action<MusicStationRowViewModel> play,
    Func<MusicStationRowViewModel, bool> toggleFavorite)
    {
        Station = station;
        _play = play;
        _toggleFavorite = toggleFavorite;
    }

    private readonly Action<MusicStationRowViewModel> _play;
    private readonly Func<MusicStationRowViewModel, bool> _toggleFavorite;

    public MusicStation Station { get; set; }

    public string Name => Station.Name;

    /// <summary>归一化前的原始分组(iptv-org 等源是分号串,展示取首段)。</summary>
    public string Group => Station.Group;

    public bool IsFavorite => Station.Favorite;

    public string FavoriteGlyph => IsFavorite ? "♥" : "♡";

    /// <summary>当前正在播放的电台(M106;按 URL 与播放中心对账)。</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    private string _sourceName = string.Empty;

    /// <summary>所属源名(分组缺失时作卡片副行)。</summary>
    public string SourceName
    {
        get => _sourceName;
        set => SetProperty(ref _sourceName, value);
    }

    /// <summary>卡片副行(原型「美国 · Eclectic」位;产品数据是分组名,无分组回落源名)。</summary>
    public string Subline => string.IsNullOrWhiteSpace(Group) || Group == "未分组"
        ? SourceName
        : Group.Split(';')[0].Trim();

    /// <summary>状态行(原型 .radio-card em):正在播放显「● 正在广播」,其余「在线电台」。</summary>
    public string StatusText => IsCurrent
        ? Tr.R(Lang.Radio.Broadcasting)
        : Tr.R(Lang.Radio.OnlineStation);

    /// <summary>卡片左图取的名字首字(原型「RP / S / FIP」;拉丁取两个字母,CJK 取首字)。</summary>
    public string Initials
    {
        get
        {
            var letters = new string(Name.Where(char.IsLetterOrDigit).ToArray());
            if (letters.Length == 0)
            {
                return "♪";
            }

            var take = letters[0] >= 0x2E80 ? 1 : 2; // CJK 首字一字够辨识;拉丁取两字母
            return letters[..Math.Min(take, letters.Length)].ToUpperInvariant();
        }
    }

    /// <summary>卡片左图配色档(原型 radio-one/two/three/four 四色;按站名稳定哈希轮转)。</summary>
    /// <summary>四档渐变首字块(视图按档位挂样式类)。</summary>
    public bool Art0 => PaletteIndex == 0;

    public bool Art1 => PaletteIndex == 1;

    public bool Art2 => PaletteIndex == 2;

    public bool Art3 => PaletteIndex == 3;

    public int PaletteIndex => Math.Abs(Name.GetHashCode(StringComparison.OrdinalIgnoreCase)) % 4;

    [RelayCommand]
    private void Play() => _play(this);

    [RelayCommand]
    private void ToggleFavorite() => _toggleFavorite(this);

    public void RefreshFavorite()
    {
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteGlyph));
    }
}
