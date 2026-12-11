using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Sources;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>
/// 源行(电台页「我的电台源」与设置页「在线音源」共用同一批行对象,状态变化两处同步)。
/// 行只承载展示态与重拉命令;拉取/探测由拥有它的 <see cref="MusicSourceListViewModel" /> 做。
/// </summary>
public sealed partial class MusicSourceRowViewModel : ObservableObject
{
    public MusicSourceRowViewModel(MusicSource source, Func<MusicSourceRowViewModel, Task>? repull = null,
        Func<MusicSourceRowViewModel, Task>? remove = null, int stationCount = 0)
    {
        Source = source;
        _repull = repull;
        _remove = remove;
        _stationCount = stationCount;
    }

    private readonly Func<MusicSourceRowViewModel, Task>? _repull;

    private readonly Func<MusicSourceRowViewModel, Task>? _remove;

    public MusicSource Source { get; }

    public string Name => Source.Name;

    /// <summary>是否搜歌源(GD/自建 API):电台页不列,搜歌页经来源芯片可达。</summary>
    public bool IsSearchKind => MusicSourceKinds.IsSearchKind(Source.Kind);

    /// <summary>源类型名(电台 M3U / Radio Browser / GD Music / Music API);文案取自 <see cref="MusicSourceKindText" />。</summary>
    public string KindLabel => MusicSourceKindText.Label(Source.Kind);

    private int _stationCount;

    /// <summary>该源已入库的站点数(电台源显示;搜歌源为 0)。</summary>
    public int StationCount
    {
        get => _stationCount;
        set
        {
            if (SetProperty(ref _stationCount, value))
            {
                OnPropertyChanged(nameof(Description));
            }
        }
    }

    /// <summary>
    /// 源说明行(原型 .source-row small):「大类 · 类型说明」,拉到过站点的电台源再接「 · N 个站点」,
    /// 上次拉取失败的改接「 · 上次拉取失败」。
    /// </summary>
    public string Description
    {
        get
        {
            var parts = new List<string>
            {
                MusicSourceKindText.Category(Source.Kind),
                MusicSourceKindText.Note(Source.Kind),
            };
            if (!IsSearchKind && Status != MusicSourceStatus.Failed)
            {
                parts.Add(Tr.F(Lang.Sidebar.SourceStationsFormat, StationCount));
            }

            if (Status == MusicSourceStatus.Failed)
            {
                parts.Add(Tr.R(Lang.Sidebar.SourceFailedLastPull));
            }

            return string.Join(" · ", parts);
        }
    }

    private MusicSourceStatus _status;

    /// <summary>在线状态(原型「已连接」/ 失败出「重拉」键;探测与拉取结果共用)。</summary>
    public MusicSourceStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(ShowRepull));
                OnPropertyChanged(nameof(Description));
                OnPropertyChanged(nameof(IsOnline));
            }
        }
    }

    /// <summary>状态文案:已连接才有字(原型 .source-status);失败态不显字、出「重拉」键,原因写在说明行。</summary>
    public string StatusText => IsOnline ? Tr.R(Lang.Sidebar.SourceConnected) : string.Empty;

    /// <summary>失败源出「重拉」键(原型 .source-action)。</summary>
    public bool ShowRepull => Status == MusicSourceStatus.Failed;

    /// <summary>已知可达:状态点点亮、右侧出「已连接」;其余(未知 / 探测中 / 失败)压灰不出字。</summary>
    public bool IsOnline => Status == MusicSourceStatus.Online;

    private long _currentSelectedId;

    /// <summary>选中态(电台页源行)。</summary>
    public bool IsSelected => Source.Id == _currentSelectedId;

    /// <summary>拥有它的源清单通知当前选中源已变,刷新选中高亮。</summary>
    public void RefreshSelection(long selectedId)
    {
        _currentSelectedId = selectedId;
        OnPropertyChanged(nameof(IsSelected));
    }

    /// <summary>重拉本源(站点源拉清单;结果回写状态)。失败态才显示这把键。</summary>
    [RelayCommand]
    private async Task Repull()
    {
        if (_repull is { } repull)
        {
            await repull(this);
        }
    }

    /// <summary>移除本源(源行「×」,原型 .source-remove):走拥有它的清单的确认 + 删除链路。
    /// 对齐原型 remove_radio_source 审批语义——确认与删除都在 <see cref="MusicSourceListViewModel" />。</summary>
    [RelayCommand]
    private async Task Remove()
    {
        if (_remove is { } remove)
        {
            await remove(this);
        }
    }
}
