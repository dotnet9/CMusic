using System.ComponentModel;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels;
using CMusic.Modules.Music.ViewModels.Pages;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.ViewModels.Player;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>
/// 测试壳的数据面:内容顶栏 + 页面区 + 播放页,与产品壳同一个走法——
/// 面包屑与「播放页占位」都取自真实的 <see cref="ShellContentState" />(产品外壳 VM 也只是把它的结果转发成通知)。
/// </summary>
public sealed class MusicUiShell : INotifyPropertyChanged
{
    private readonly ShellContentState _content = new();

    public MusicUiShell(MusicTestLibrary library)
    {
        MusicModule = library.Module;
        NowPlaying = library.NowPlaying;
        _content.SetPlayer(NowPlaying);
        _content.SetMusicPage(MusicModule.Page);
        TitleSearch = new TitleSearchViewModel(
            MusicModule.Search, MusicModule.Radio, library.Bus,
            keyword =>
            {
                MusicModule.Page.Category = MusicPageState.Search;
                return MusicModule.Search.RunSearchAsync(keyword);
            },
            keyword =>
            {
                MusicModule.Page.Category = MusicPageState.Radio;
                MusicModule.Radio.StationFilter = keyword;
            },
            library.Service<Domain.Search.IRadioSearchHistory>());
        _content.Changed += (_, _) =>
        {
            Raise(nameof(Crumb));
            Raise(nameof(ShowCrumb));
            Raise(nameof(ShowPlayerPage));
            Raise(nameof(ShowMusicPage));
        };
    }

    public MusicViewModel MusicModule { get; }

    public NowPlayingViewModel NowPlaying { get; }

    /// <summary>标题栏居中搜索(与产品标题栏同一数据面:音乐档提交落搜索页,电台档提交落电台页筛选)。</summary>
    public TitleSearchViewModel TitleSearch { get; }

    public string Crumb => _content.Crumb;

    /// <summary>面包屑显隐(原型定稿):内容页与设置页不显示;详情页与播放中心保留。</summary>
    public bool ShowCrumb => ShowPlayerPage
        || (ShowMusicPage && MusicPageState.IsDetailCategory(_content.Category));

    public bool ShowPlayerPage => _content.IsPlayerPage;

    public bool ShowMusicPage => !ShowPlayerPage;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
