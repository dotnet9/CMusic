using System.Collections.ObjectModel;
using System.Net.Http;
using CodeWF.Toolkit.EventBus;
using CMusic.Modules.Music.Domain.Search;
using CMusic.Modules.Music.Domain.Sources;
using CMusic.Modules.Music.ViewModels.Events;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Rows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 标题栏居中搜索(原型 .titlebar-search/.search-pop):「电台/音乐」单选 + 200px 搜索框;
/// 点击输入框弹联想层——曲库源行(音乐档)+ 最近 4 个关键词(超 4 字截「...」收尾,ToolTip 显全词)
/// + 输入即联想的实时结果(音乐=上次搜索结果按词过滤,电台=电台卡按名/分组过滤);
/// 点关键词 = 填入并按档提交(音乐落在线搜歌页 / 电台落在线电台页筛选),点结果 = 直接播放,回车才切结果页。
/// 导航在宿主(壳层有 RouteSearchAsync 与电台页路由),这里只发回调。
/// </summary>
public sealed partial class TitleSearchViewModel : ObservableObject
{
    public const string ScopeMusic = "music";
    public const string ScopeRadio = "radio";

    private const int RecentLimit = 4;
    private const int SuggestionLimit = 6;
    private const int SuggestDebounceMs = 400;

    private readonly MusicSearchViewModel _search;
    private readonly MusicRadioViewModel _radio;
    private readonly IEventBus _eventBus;
    private readonly IRadioSearchHistory _radioHistory;
    private readonly Func<string, Task> _musicSubmitted;
    private readonly Action<string> _radioSubmitted;
    private readonly List<string> _radioRecent = []; // 电台档最近词(落库镜像,与音乐最近词同一持久化语义)
    private int _suggestEpoch; // 联想纪元:新输入/关层作废旧在飞的结果,防乱序覆盖

    /// <param name="musicSubmitted">音乐档提交(词):宿主落在线搜歌页并真搜。</param>
    /// <param name="radioSubmitted">电台档提交(词):宿主落在线电台页并把词填进站点筛选。</param>
    public TitleSearchViewModel(MusicSearchViewModel search, MusicRadioViewModel radio, IEventBus eventBus,
        Func<string, Task> musicSubmitted, Action<string> radioSubmitted, IRadioSearchHistory radioHistory)
    {
        _search = search;
        _radio = radio;
        _eventBus = eventBus;
        _radioHistory = radioHistory;
        _musicSubmitted = musicSubmitted;
        _radioSubmitted = radioSubmitted;
        _radioRecent.AddRange(radioHistory.Recent()); // 电台最近词落库(M165-3):重启保留,与音乐最近词一致
        _search.History.Items.CollectionChanged += (_, _) => RefreshRecent(); // 音乐档最近词跟着搜索历史走
        RefreshLocalized(); // 曲库源显示名首装(语言切换经 RefreshLocalized 重译)
    }

    public MusicSearchViewModel Search => _search;

    public MusicRadioViewModel Radio => _radio;

    /// <summary>曲库源下拉(GD 聚合十家;仅音乐档显示,默认 QQ 音乐;语言切换后重译)。</summary>
    public ObservableCollection<GdSourceDisplay> GdSourceDisplays { get; } = [];

    /// <summary>搜索档(原型双单选):radio=搜电台,music=搜音乐(默认)。</summary>
    [ObservableProperty]
    public partial string Scope { get; set; } = ScopeMusic;

    /// <summary>标题栏输入框文本(联想按它过滤;提交后填回所选词)。</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>联想层开合(点输入框开;点外部/Esc/提交/点行收)。</summary>
    [ObservableProperty]
    public partial bool PopupOpen { get; set; }

    /// <summary>当前档最近关键词(≤4;音乐=搜索历史前 4,电台=会话内最近词)。</summary>
    public ObservableCollection<TitleSearchKeywordRow> Recent { get; } = [];

    /// <summary>联想结果行:音乐档 = SearchResultRowViewModel,电台档 = MusicStationRowViewModel(视图各按模板渲染)。</summary>
    public ObservableCollection<object> Suggestions { get; } = [];

    /// <summary>词非空但一行不剩(弹层里的空态一句)。</summary>
    [ObservableProperty]
    public partial bool ShowNoSuggestion { get; private set; }

    /// <summary>联想区有行(「搜索结果」小标题随之显隐)。</summary>
    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>是否电台档(单选键面与曲库源行显隐)。</summary>
    public bool IsRadioScope => Scope == ScopeRadio;

    /// <summary>曲库源选中项(视图选择控件 SelectedItem 的桥):读写转译到 Search.GdSource(Id);
    /// 换源后带词重搜的语义由 Search.OnGdSourceChanged 自己走(原型同款)。</summary>
    public GdSourceDisplay? SelectedGdSource
    {
        get => GdSourceDisplays.FirstOrDefault(d => d.Id == _search.GdSource);
        set
        {
            if (value is { } display && display.Id != _search.GdSource)
            {
                _search.GdSource = display.Id;
                OnPropertyChanged(nameof(SelectedGdSource));
                _eventBus.Publish(new MusicToastEvent(Tr.F(Lang.Search.CatalogSourceChangedFormat,
                    display.Title))); // 原型:换源即 toast(带词重搜由 Search.OnGdSourceChanged 走)
            }
        }
    }

    /// <summary>输入框占位随档切换(搜索音乐 / 搜索电台)。</summary>
    public string Placeholder => Tr.R(IsRadioScope ? Lang.Search.TitlebarRadioPlaceholder : Lang.Search.TitlebarMusicPlaceholder);

    partial void OnScopeChanged(string value)
    {
        OnPropertyChanged(nameof(IsRadioScope));
        OnPropertyChanged(nameof(Placeholder));
        if (IsRadioScope)
        {
            _suggestEpoch++; // 作废音乐档在飞的联想应答,别落进电台弹层
        }

        RefreshAll();
        if (!IsRadioScope && Text.Trim().Length > 0 && PopupOpen)
        {
            ScheduleSuggest(); // 切回音乐档:按当前词重新联想
        }
    }

    partial void OnTextChanged(string value)
    {
        _search.SearchBoxText = value; // 同步搜歌页:assist 显隐与结果页逐字过滤,与旧顶栏同一语义
        if (IsRadioScope)
        {
            RefreshSuggestions(); // 电台档:站点卡即时过滤(同步,不发请求)
            return;
        }

        ScheduleSuggest(); // 音乐档:真检索(M165-2 拍板),防抖后查所选曲库源
    }

    /// <summary>点输入框 / 聚焦:弹层打开并按当下状态重算内容。</summary>
    public void OpenPopup()
    {
        PopupOpen = true;
        RefreshAll();
        if (!IsRadioScope && Text.Trim().Length > 0)
        {
            ScheduleSuggest(); // 弹层关闭期间输入/防抖已结束:重新为当前词发起联想
        }
    }

    public void ClosePopup() => PopupOpen = false;

    /// <summary>回车提交(词取输入框;按档路由)。</summary>
    [RelayCommand]
    private Task Submit() => SubmitAsync(Text);

    /// <summary>提交:音乐档落在线搜歌页真搜,电台档落在线电台页筛选;词回填输入框,弹层收起。</summary>
    public async Task SubmitAsync(string? keyword)
    {
        var query = (keyword ?? Text).Trim();
        if (query.Length == 0)
        {
            if (!IsRadioScope)
            {
                Text = string.Empty;
                _search.SearchBoxText = string.Empty;
                await _search.RunSearchAsync(string.Empty); // 空词回车 = 清空搜索回开屏(与旧顶栏同语义)
            }

            return;
        }

        Text = query;
        ClosePopup();
        if (IsRadioScope)
        {
            _radioHistory.Add(query); // 电台最近词落库(去重置顶、上限 4),镜像重读
            ReloadRadioRecent();
            _radio.StationFilter = query;
            RefreshRecent(); // 电台档最近词不在搜索历史里:提交后立即重算
            _radioSubmitted(query);
            return;
        }

        await _musicSubmitted(query);
    }

    /// <summary>切搜索档(标题栏单选;弹层开着就按新档重算内容)。</summary>
    [RelayCommand]
    private void SetScope(string? scope)
    {
        if (!string.IsNullOrWhiteSpace(scope) && scope != Scope)
        {
            Scope = scope;
            _eventBus.Publish(new MusicToastEvent(Tr.F(Lang.Search.ScopeChangedFormat,
                Tr.R(IsRadioScope ? Lang.Search.ScopeRadio : Lang.Search.ScopeMusic)))); // 原型:切档即 toast
        }
    }

    /// <summary>点最近关键词:填入输入框并立即按档提交(原型:点击自动填入输入框自动搜索)。</summary>
    [RelayCommand]
    private Task UseKeyword(string? keyword) => SubmitAsync(keyword);

    /// <summary>点联想结果:音乐直接播放(行命令走总线到播放中心),电台直接开播;弹层收起。</summary>
    [RelayCommand]
    private void PlaySuggestion(object? row)
    {
        ClosePopup();
        switch (row)
        {
            case SearchResultRowViewModel music:
                music.PlayCommand.Execute(null);
                break;
            case MusicStationRowViewModel station:
                _radio.PlayStationById(station.Station.Id);
                break;
        }
    }

    /// <summary>语言切换后重译(占位词 + 曲库源显示名):显示项整体换血后选中桥跟着重取。</summary>
    public void RefreshLocalized()
    {
        Replace(GdSourceDisplays, GdMusicSourceCatalog.Options
            .Select(o => new GdSourceDisplay(o.Id, GdSourceDisplay.TitleOf(o.Id))));
        OnPropertyChanged(nameof(SelectedGdSource));
        OnPropertyChanged(nameof(Placeholder));
    }

    /// <summary>按当下档位与文本重算最近词与联想。</summary>
    private void RefreshAll()
    {
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(IsRadioScope));
        RefreshRecent();
        RefreshSuggestions();
    }

    private void RefreshRecent()
    {
        var words = (IsRadioScope ? _radioRecent : _search.History.Items.ToList())
            .Take(RecentLimit)
            .ToList();
        Replace(Recent, words.Select(w => new TitleSearchKeywordRow(w)));
    }

    /// <summary>从落库端口重读电台最近词(提交/构造之后)。</summary>
    private void ReloadRadioRecent()
    {
        _radioRecent.Clear();
        _radioRecent.AddRange(_radioHistory.Recent());
    }

    /// <summary>电台档站点过滤(同步);音乐档的真检索结果另有管线,这里不动已上屏的行。</summary>
    private void RefreshSuggestions()
    {
        if (!IsRadioScope)
        {
            return;
        }

        Suggestions.Clear();
        ShowNoSuggestion = false;
        OnPropertyChanged(nameof(HasSuggestions));
        if (!PopupOpen)
        {
            return;
        }

        var q = Text.Trim();
        if (q.Length == 0)
        {
            return; // 空词:只有最近词区,没有结果区
        }

        foreach (var station in _radio.Stations
            .Where(s => s.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || s.Group.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Take(SuggestionLimit))
        {
            Suggestions.Add(station);
        }

        ShowNoSuggestion = Suggestions.Count == 0;
        OnPropertyChanged(nameof(HasSuggestions));
    }

    /// <summary>音乐档真检索调度(M165-2):输入即清掉旧行,防抖 400ms 后查所选曲库源;
    /// 纪元防乱序——新输入/关层/切档作废旧在飞的应答。</summary>
    private void ScheduleSuggest()
    {
        var epoch = ++_suggestEpoch;
        var keyword = Text.Trim();
        ClearSuggestions(); // 打字期间不留旧词的行,免得点播到不相干的结果
        if (keyword.Length == 0)
        {
            return;
        }

        _ = RunSuggestAsync(epoch, keyword);
    }

    private async Task RunSuggestAsync(int epoch, string keyword)
    {
        try
        {
            await Task.Delay(SuggestDebounceMs);
            if (epoch != _suggestEpoch || !PopupOpen)
            {
                return;
            }

            var outcome = await _search.SuggestAsync(keyword);
            if (epoch != _suggestEpoch || !PopupOpen)
            {
                return;
            }

            ApplySuggestionRows(_search.BuildSuggestionRows(outcome, PlaySuggestionRows));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException
            or MusicSourceException or TaskCanceledException)
        {
            if (epoch != _suggestEpoch || !PopupOpen)
            {
                return;
            }

            ApplySuggestionRows([]); // 源不可达:空态一句,不弹错误打扰
        }
    }

    /// <summary>点联想行:整联想列入队、该行起播(与结果页点行同一语义;经行自带的 playFrom 回调到这里)。</summary>
    private void PlaySuggestionRows(SearchResultRowViewModel row)
    {
        var index = Suggestions.IndexOf(row);
        if (index < 0)
        {
            return;
        }

        _eventBus.Publish(new MusicPlayRequestedEvent(
            Suggestions.OfType<SearchResultRowViewModel>().Select(r => r.Item).ToList(), index,
            Tr.F(Lang.Status.PlayingFormat, row.Title, row.Artist)));
    }

    private void ApplySuggestionRows(IReadOnlyList<SearchResultRowViewModel> rows)
    {
        Replace(Suggestions, rows.Take(SuggestionLimit).Cast<object>());
        ShowNoSuggestion = Suggestions.Count == 0;
        OnPropertyChanged(nameof(HasSuggestions));
    }

    private void ClearSuggestions()
    {
        if (Suggestions.Count == 0 && !ShowNoSuggestion)
        {
            return;
        }

        Suggestions.Clear();
        ShowNoSuggestion = false;
        OnPropertyChanged(nameof(HasSuggestions));
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
