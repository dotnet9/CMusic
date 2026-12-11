using System.Collections.ObjectModel;
using System.Net.Http;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.Infrastructure.Sources;
using CMusic.Modules.Music.ViewModels.Events;
using CodeWF.Toolkit.EventBus;
using CommunityToolkit.Mvvm.ComponentModel;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Radio;

/// <summary>
/// 音乐源清单(电台页「我的电台源」与设置页「在线音源」共用):源的增删、站点清单拉取、
/// 可达性探测与在线状态。只管源本身,不认识站点墙与页面——变化发总线的源变化事件。
/// 源的地址合法性是领域规则(<see cref="MusicSourceAddress" />);设置页「添加音源」的表单状态不在这一层
/// (那是 <c>SourceAddForm</c>,它校验完交这里的 <see cref="AddConfiguredAsync" />)。
/// </summary>
public sealed partial class MusicSourceListViewModel : ObservableObject
{
    private readonly IStationDirectory _directory;
    private readonly IMusicSourceStatusProbe _probe;
    private readonly IEventBus _eventBus;
    private readonly Dictionary<long, MusicSourceStatus> _status = [];

    public MusicSourceListViewModel(IStationDirectory directory, IMusicSourceStatusProbe probe, IEventBus eventBus)
    {
        _directory = directory;
        _probe = probe;
        _eventBus = eventBus;
    }

    /// <summary>全部源行(设置页)。</summary>
    public ObservableCollection<MusicSourceRowViewModel> Rows { get; } = [];

    /// <summary>站点类源行(电台页「我的电台源」;搜歌源不在此列,走搜歌页来源芯片)。</summary>
    public ObservableCollection<MusicSourceRowViewModel> StationRows { get; } = [];

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    // —— 查询 ——

    public IReadOnlyList<MusicSource> All => _directory.Sources();

    /// <summary>库内是否已有音乐源。</summary>
    public bool HasAny => _directory.Sources().Count > 0;

    /// <summary>搜歌源(GD/自建 API)。</summary>
    public IReadOnlyList<MusicSource> SearchSources =>
        _directory.Sources().Where(s => MusicSourceKinds.IsSearchKind(s.Kind)).ToList();

    /// <summary>是否已有同类型同地址的源(出厂清单幂等播种判据:同 kind+url 视为已在场)。</summary>
    public bool HasSource(string kind, string url) =>
        _directory.HasSource(kind, url);

    /// <summary>播种前源自愈:同 kind+url 重复源合并保留最早一条(历史版本无查重入库的存量清理)。</summary>
    public int PruneDuplicates() => _directory.RemoveDuplicates();

    // —— 行装载与状态 ——

    /// <summary>按库表重建源行(站点数随行带上;本会话已知的状态保留)。</summary>
    public void ReloadRows()
    {
        var counts = _directory.Stations().GroupBy(s => s.SourceId).ToDictionary(g => g.Key, g => g.Count());
        Rows.Clear();
        StationRows.Clear();
        foreach (var source in _directory.Sources())
        {
            var row = CreateRow(source, counts.GetValueOrDefault(source.Id));
            Rows.Add(row);
            if (!row.IsSearchKind)
            {
                StationRows.Add(row);
            }
        }
    }

    /// <summary>建一行源(状态取本会话已知结果;没探测过为 Unknown)。</summary>
    public MusicSourceRowViewModel CreateRow(MusicSource source, int stationCount = 0) =>
        new(source, RepullAsync, RemoveWithConfirmAsync, stationCount)
        {
            Status = _status.GetValueOrDefault(source.Id),
        };

    public MusicSourceStatus StatusOf(long id) => _status.GetValueOrDefault(id);

    private void SetStatus(long id, MusicSourceStatus status)
    {
        _status[id] = status;
        foreach (var row in Rows.Where(r => r.Source.Id == id))
        {
            row.Status = status;
        }
    }

    /// <summary>探测一个源并回写状态(Checking → Online / Failed)。</summary>
    public async Task ProbeAsync(MusicSource source)
    {
        SetStatus(source.Id, MusicSourceStatus.Checking);
        var reachable = await _probe.IsReachableAsync(source);
        SetStatus(source.Id, reachable ? MusicSourceStatus.Online : MusicSourceStatus.Failed);
    }

    /// <summary>后台探测状态未知的源(并发,各自封顶超时;结果回写源行)。</summary>
    public void ProbeUnknown(IEnumerable<MusicSource> sources)
    {
        foreach (var source in sources.Where(s => StatusOf(s.Id) == MusicSourceStatus.Unknown))
        {
            _ = ProbeAsync(source);
        }
    }

    // —— 站点清单拉取 ——

    /// <summary>拉单源站点清单入库;网络失败返回 -1。结果同步回写源的在线状态。</summary>
    public async Task<int> PullAsync(MusicSource source)
    {
        try
        {
            var provider = MusicSourceProviders.Resolve(source.Kind);
            if (provider is null || !provider.SupportsStationPull)
            {
                // 在线搜歌源(GD/自建API)无站点清单可拉:视为成功(0),歌曲走在线搜索;状态留给探测。
                return 0;
            }

            var entries = await provider.PullStationsAsync(
                MusicSourceConfig.FromSource(source), CancellationToken.None);
            var stations = entries
                .Select(e => new StationLink(e.Name, e.Url, e.Group, source.Id))
                .ToList();
            var added = _directory.SaveStations(stations);
            SetStatus(source.Id, MusicSourceStatus.Online);
            return added;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or System.Net.Sockets.SocketException or TaskCanceledException
            or InvalidOperationException or MusicSourceException)
        {
            if (!MusicSourceKinds.IsSearchKind(source.Kind))
            {
                SetStatus(source.Id, MusicSourceStatus.Failed); // 搜歌源没有清单端点是常态,不算失败。
            }

            return -1;
        }
    }

    /// <summary>重拉全部源(网络失败后补拉站点);回报新增站点总数。</summary>
    public async Task RefreshAllAsync()
    {
        IsBusy = true;
        try
        {
            var total = 0;
            foreach (var source in _directory.Sources())
            {
                total += Math.Max(await PullAsync(source), 0);
            }

            ReloadRows();
            NotifyChanged();
            Post(Tr.F(Lang.Status.PullDoneFormat, total));
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>重拉单个源(源行「重拉」键):站点源拉清单;搜歌源无清单可拉,只探测。</summary>
    public async Task RepullAsync(MusicSourceRowViewModel row)
    {
        if (row.IsSearchKind)
        {
            await ProbeAsync(row.Source);
            return;
        }

        var added = await PullAsync(row.Source);
        ReloadRows();
        NotifyChanged();
        Post(added >= 0
            ? Tr.F(Lang.Status.SourceRepullFormat, row.Source.Name, added)
            : Tr.F(Lang.Status.SourceAddedPullFailedFormat, row.Source.Name));
    }

    // —— 增删 ——

    /// <summary>按完整配置加源并拉取(设置页添加与内置清单播种共用入口)。</summary>
    public async Task AddConfiguredAsync(MusicSourceConfig config)
    {
        if (HasSource(config.Kind, config.Url))
        {
            // 同类型同地址已在场:不重复入库(侧栏重复源即此因的存量,播种前自愈清理)。
            Post(Tr.F(Lang.Status.SourceExistsFormat, config.Name));
            return;
        }

        IsBusy = true;
        try
        {
            var source = _directory.AddSource(config.Name, config.Url, config.Kind, config.EncodeParams());
            var added = await PullAsync(source);
            ReloadRows();
            NotifyChanged();
            Post(added >= 0
                ? Tr.F(Lang.Status.SourceAddedFormat, source.Name, added)
                : Tr.F(Lang.Status.SourceAddedPullFailedFormat, source.Name));
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>删除源(站点随删;删的若是电台页选中源,重载后自然回落全部来源)。</summary>
    public void Remove(long id)
    {
        var name = _directory.Sources().FirstOrDefault(s => s.Id == id)?.Name ?? string.Empty;
        _directory.RemoveSource(id);
        _status.Remove(id);
        ReloadRows();
        NotifyChanged();
        Post(Tr.F(Lang.Status.SourceRemovedFormat, name));
    }

    /// <summary>
    /// 移除确认(原型 remove_radio_source 高危审批闸门的产品形态):电台页源行「×」先确认再删。
    /// 由宿主注入确认弹窗;不注入(纯单测 / 无头快照)即直接删,行为与旧移除通路一致。
    /// </summary>
    public Func<string, Task<bool>>? ConfirmRemove { get; set; }

    /// <summary>源行「×」移除:确认通过(或未注入确认)后走 <see cref="Remove" /> 同一删除链路。</summary>
    public async Task RemoveWithConfirmAsync(MusicSourceRowViewModel row)
    {
        if (ConfirmRemove is { } confirm && !await confirm(row.Name))
        {
            return;
        }

        Remove(row.Source.Id);
    }

    // —— 按地址加源(出厂清单播种之外的命令行式入口) ——

    [ObservableProperty]
    public partial string NewSourceName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string NewSourceUrl { get; set; } = string.Empty;

    /// <summary>按 <see cref="NewSourceUrl" /> 加源(名称空取主机名;kind 空为 M3U 电台清单,本地 file 清单也认)并拉取。</summary>
    public async Task AddSourceAsync(string? kindOverride = null)
    {
        if (MusicSourceAddress.IsBlank(NewSourceUrl))
        {
            Post(Tr.R(Lang.Status.SourceUrlRequired));
            return;
        }

        if (!MusicSourceAddress.TryParse(NewSourceUrl, allowLocalFile: true, out var address))
        {
            Post(Tr.R(Lang.Status.SourceUrlInvalid));
            return;
        }

        await AddConfiguredAsync(new MusicSourceConfig(
            string.IsNullOrWhiteSpace(NewSourceName) ? address.DefaultName : NewSourceName.Trim(),
            kindOverride ?? MusicSourceKinds.M3u,
            address.Text));
        NewSourceName = string.Empty;
        NewSourceUrl = string.Empty;
    }

    /// <summary>按 URL 添加 M3U 电台源(名取 host)。</summary>
    public async Task AddOnlineSourceAsync(string url)
    {
        NewSourceUrl = url;
        NewSourceName = string.Empty;
        await AddSourceAsync(MusicSourceKinds.M3u);
    }

    /// <summary>源增删或站点清单变化:宿主据此重建侧栏导航,门面据此重载当前页。</summary>
    private void NotifyChanged() => _eventBus.Publish(new MusicSourcesChangedEvent());

    private void Post(string text, bool notify = true) =>
        _eventBus.Publish(new MusicStatusEvent(text, notify));
}
