using System.ComponentModel;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Player;
using MusicLang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.ViewModels.Shell;

/// <summary>
/// 主区当前视图的派生状态:内容顶栏的面包屑、音乐页面的分类键、「播放页占住内容区」。
/// 汇集四个来源——当前模块键、播放中心展开态、音乐页面的页名、界面语言——算出一个视图名;
/// 外壳 VM 只喂输入、转发结果(<see cref="Changed" />),不自己堆订阅。
/// </summary>
public sealed class ShellContentState
{
    private NowPlayingViewModel? _player;
    private MusicPageState? _page;
    private bool _wasPlayerPage;
    private string? _category;

    /// <summary>派生结果变了(面包屑、分类键或「是否播放页占位」),外壳 VM 借此转发自己的属性通知。</summary>
    public event EventHandler? Changed;

    /// <summary>当前模块键(music / ai / settings …)。</summary>
    public string Module { get; private set; } = "music";

    /// <summary>音乐页面此刻的分类键(没挂音乐页面时为 null)。面包屑不随它变的时候它也会变(如曲库页 → 专辑详情)。</summary>
    public string? Category { get; private set; }

    /// <summary>播放页占住内容区(原型 #playerView 与音乐馆等视图互斥;只在音乐模块里算数)。</summary>
    public bool IsPlayerPage => Module == "music" && _player?.IsExpanded == true;

    /// <summary>内容顶栏面包屑文字(当前视图名)。</summary>
    public string Crumb { get; private set; } = Tr.R(ShellLang.Nav.Music);

    /// <summary>换模块:设置 / AI 各显自己的名字。</summary>
    public void SetModule(string module)
    {
        Module = module;
        Refresh();
    }

    /// <summary>换播放中心(开库 / 换库后整棵重建):退订旧的,跟新的展开态。</summary>
    public void SetPlayer(NowPlayingViewModel? player)
    {
        if (_player is not null)
        {
            _player.PropertyChanged -= OnPlayerChanged;
        }

        _player = player;
        if (_player is not null)
        {
            _player.PropertyChanged += OnPlayerChanged;
        }

        Refresh();
    }

    /// <summary>换音乐页面状态机(随模块对象图重建):退订旧的,跟新的页名。</summary>
    public void SetMusicPage(MusicPageState? page)
    {
        if (_page is not null)
        {
            _page.PropertyChanged -= OnPageChanged;
        }

        _page = page;
        if (_page is not null)
        {
            _page.PropertyChanged += OnPageChanged;
        }

        Refresh();
    }

    /// <summary>界面语言切换:视图名都是本地化文案,重算。</summary>
    public void RefreshLanguage() => Refresh();

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NowPlayingViewModel.IsExpanded))
        {
            Refresh();
        }
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MusicPageState.Crumb) or nameof(MusicPageState.Category))
        {
            Refresh();
        }
    }

    private string ComputeCrumb() => Module switch
    {
        "settings" => Tr.R(ShellLang.Nav.Settings),
        "ai" => Tr.R(ShellLang.Nav.Ai),
        _ when IsPlayerPage => Tr.R(MusicLang.Player.PlayerCenter), // 原型播放页的面包屑是「播放中心」
        _ => _page?.Crumb ?? Tr.R(ShellLang.Nav.Music),
    };

    private void Refresh()
    {
        var crumb = ComputeCrumb();
        var isPlayerPage = IsPlayerPage;
        var category = _page?.Category;
        var changed = crumb != Crumb || isPlayerPage != _wasPlayerPage || category != _category;
        Crumb = crumb;
        _wasPlayerPage = isPlayerPage;
        _category = category;
        Category = category;
        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
