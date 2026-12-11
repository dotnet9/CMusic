using System.Windows.Input;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.ViewModels.Pages.Search;
using CommunityToolkit.Mvvm.Input;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Pages.Search;

/// <summary>来源芯片行:全部来源 / 本地曲库 / 各搜歌源;范围与选中态同步,范围里的源被删回落全部来源。</summary>
public sealed class SearchScopeChipsTests
{
    private static readonly MusicSource Gd = new(1, "GD", "http://gd.example", 0, "gdmusic");
    private static readonly MusicSource Api = new(2, "API", "http://api.example", 0, "musicapi");

    private static SearchScopeChips Built(ICommand command, params MusicSource[] sources)
    {
        var chips = new SearchScopeChips();
        chips.Rebuild(sources, command);
        return chips;
    }

    [Fact]
    public void Rebuild_ListsAllLocalThenSources_AndWiresTheClickCommand()
    {
        var clicks = new List<string?>();
        var command = new RelayCommand<string?>(key => clicks.Add(key));

        var chips = Built(command, Gd, Api);

        Assert.Equal(["all", "local", "1", "2"], chips.Chips.Select(c => c.Key).ToList());
        Assert.Equal(["GD", "API"], chips.Chips.Skip(2).Select(c => c.Name).ToList());
        Assert.All(chips.Chips, chip => Assert.Same(command, chip.Command));
        Assert.Null(chips.Scope);
        Assert.Equal(["all"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());

        chips.Chips[3].Command!.Execute(chips.Chips[3].Key); // 芯片模板把 Key 当命令参数
        Assert.Equal(["2"], clicks);
    }

    [Fact]
    public void Select_MarksOnlyTheChosenScope()
    {
        var chips = Built(new RelayCommand(() => { }), Gd, Api);

        chips.Select("2");
        Assert.Equal("2", chips.Scope);
        Assert.Equal(["2"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());

        chips.Select("local");
        Assert.Equal("local", chips.Scope);
        Assert.Equal(["local"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());

        chips.Select("all");
        Assert.Null(chips.Scope);
        chips.Select(null);
        Assert.Null(chips.Scope);
        Assert.Equal(["all"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());
    }

    [Fact]
    public void Rebuild_AfterScopedSourceDeleted_FallsBackToAll()
    {
        var command = new RelayCommand(() => { });
        var chips = Built(command, Gd, Api);
        chips.Select("2");

        chips.Rebuild([Gd], command);

        Assert.Null(chips.Scope);
        Assert.Equal(["all"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());
    }

    [Fact]
    public void Rebuild_KeepsScopeThatStillExists()
    {
        var command = new RelayCommand(() => { });
        var chips = Built(command, Gd, Api);
        chips.Select("1");

        chips.Rebuild([Api, Gd], command);

        Assert.Equal("1", chips.Scope);
        Assert.Equal(["1"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());
    }

    [Fact]
    public void Rebuild_WithoutSources_KeepsLocalScope()
    {
        var command = new RelayCommand(() => { });
        var chips = Built(command, Gd);
        chips.Select("local");

        chips.Rebuild([], command);

        Assert.Equal("local", chips.Scope);
        Assert.Equal(["all", "local"], chips.Chips.Select(c => c.Key).ToList());
        Assert.Equal(["local"], chips.Chips.Where(c => c.IsCurrent).Select(c => c.Key).ToList());
    }
}
