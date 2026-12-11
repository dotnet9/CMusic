using System.ComponentModel;
using System.Windows.Input;
using CMusic.Infrastructure.Music;
using CMusic.Modules.Music.Domain.Radio;
using CMusic.Modules.Music.ViewModels.Radio;
using CMusic.Modules.Music.ViewModels.Radio.Scope;
using CommunityToolkit.Mvvm.Input;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.Tests.ViewModels.Radio.Scope;

/// <summary>电台页浏览范围:选源 / 按组过滤的状态与三条同步(源行高亮、源芯片、分组芯片),换源默认看全部。</summary>
public sealed class RadioScopeTests
{
    private static readonly ICommand Noop = new RelayCommand(() => { });

    private static MusicSourceRowViewModel Row(long id, string name) =>
        new(new MusicSource(id, name, $"http://{id}/list.m3u", 0));

    [Fact]
    public void FreshScope_BrowsesAllStations_WithEverySourceChip()
    {
        var scope = new RadioScope();
        scope.Rebind([Row(1, "源A"), Row(2, "源B")]);
        scope.RebuildChips([], Noop, Noop);

        Assert.Null(scope.SelectedSource);
        Assert.Null(scope.SelectedSourceId);
        Assert.Null(scope.GroupFilter);
        Assert.Equal(Tr.R(Lang.Sidebar.AllStations), scope.Title);
        Assert.Equal(["all", "1", "2"], scope.SourceChips.Chips.Select(c => c.Key).ToList());
        Assert.True(scope.SourceChips.Chips[0].IsCurrent);
        Assert.False(scope.GroupChips.HasChips); // 没选源就没有分组芯片
    }

    [Fact]
    public void Select_SetsSource_ClearsGroup_AndSyncsRowsAndChips()
    {
        var scope = new RadioScope();
        var a = Row(1, "源A");
        var b = Row(2, "源B");
        scope.Rebind([a, b]);
        scope.RebuildChips([], Noop, Noop);
        scope.FilterByGroup("Music");

        scope.Select(a);

        Assert.Same(a, scope.SelectedSource);
        Assert.Equal(1, scope.SelectedSourceId);
        Assert.Null(scope.GroupFilter); // 换源默认看全部
        Assert.True(a.IsSelected);
        Assert.False(b.IsSelected);
        Assert.True(scope.SourceChips.Chips.Single(c => c.Key == "1").IsCurrent);
        Assert.False(scope.SourceChips.Chips.Single(c => c.Key == "all").IsCurrent);
        Assert.Equal("源A", scope.Title);
    }

    [Fact]
    public void Title_HasThreeStates()
    {
        var scope = new RadioScope();
        var a = Row(1, "源A");
        scope.Rebind([a]);

        scope.Select(a);
        Assert.Equal("源A", scope.Title);

        scope.FilterByGroup("News");
        Assert.Equal("源A · News", scope.Title);

        scope.FilterByGroup("all"); // 「全部」= 清组过滤
        Assert.Null(scope.GroupFilter);
        scope.FilterByGroup("");
        Assert.Null(scope.GroupFilter);
        Assert.Equal("源A", scope.Title);

        scope.Select(null);
        Assert.Equal(Tr.R(Lang.Sidebar.AllStations), scope.Title);
    }

    [Fact]
    public void Rebind_FindsTheSameSourceById_WhenRowsWereRecreated_AndKeepsGroupFilter()
    {
        var scope = new RadioScope();
        var a = Row(1, "源A");
        scope.Rebind([a, Row(2, "源B")]);
        scope.Select(a);
        scope.FilterByGroup("Music");
        var rebuiltA = Row(1, "源A"); // 源清单重装:行对象全部重建

        scope.Rebind([rebuiltA, Row(2, "源B")]);

        Assert.Same(rebuiltA, scope.SelectedSource); // 行对象换了,范围不变
        Assert.True(rebuiltA.IsSelected);
        Assert.Equal("Music", scope.GroupFilter);
        Assert.Equal("源A · Music", scope.Title);
    }

    [Fact]
    public void Rebind_SelectedSourceDeleted_FallsBackToAllStations()
    {
        var scope = new RadioScope();
        var a = Row(1, "源A");
        scope.Rebind([a, Row(2, "源B")]);
        scope.Select(a);
        scope.RebuildChips([], Noop, Noop);

        scope.Rebind([Row(2, "源B")]);
        scope.RebuildChips([], Noop, Noop);

        Assert.Null(scope.SelectedSource);
        Assert.Equal(Tr.R(Lang.Sidebar.AllStations), scope.Title);
        Assert.Equal(["all", "2"], scope.SourceChips.Chips.Select(c => c.Key).ToList());
        Assert.True(scope.SourceChips.Chips[0].IsCurrent);
    }

    [Fact]
    public void RebuildChips_GroupChipsFollowTheSelectedSource()
    {
        var scope = new RadioScope();
        var a = Row(1, "源A");
        scope.Rebind([a]);
        scope.RebuildChips([], Noop, Noop);
        Assert.Empty(scope.GroupChips.Chips);

        scope.Select(a);
        scope.RebuildChips([new("Music", 2), new("News", 1)], Noop, Noop);

        Assert.True(scope.GroupChips.HasChips);
        Assert.Equal(["all", "Music", "News"], scope.GroupChips.Chips.Select(c => c.Key).ToList());
        Assert.True(scope.GroupChips.Chips[0].IsCurrent);

        scope.FilterByGroup("News");

        Assert.True(scope.GroupChips.Chips.Single(c => c.Key == "News").IsCurrent);
        Assert.False(scope.GroupChips.Chips[0].IsCurrent);

        scope.Select(null);
        scope.RebuildChips([], Noop, Noop);

        Assert.False(scope.GroupChips.HasChips);
        Assert.Empty(scope.GroupChips.Chips);
    }

    [Fact]
    public void Title_RaisesChange_OnSourceAndGroupChange()
    {
        var scope = new RadioScope();
        var raised = new List<string?>();
        ((INotifyPropertyChanged)scope).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        scope.Select(Row(1, "源A"));
        scope.FilterByGroup("News");

        Assert.Equal(2, raised.Count(name => name == nameof(RadioScope.Title)));
    }
}
