using System.ComponentModel;
using CMusic.Modules.Music.ViewModels.Settings;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Settings;

/// <summary>单键循环选项:键面显示当前档,点一下进下一档、末档回头;状态在持有者那里,别处改了刷新就跟上。</summary>
public sealed class CyclingOptionTests
{
    /// <summary>持有状态的「拥有者」:选项自己不存状态,读写都落到它身上。</summary>
    private sealed class Owner
    {
        public string Current { get; set; } = "a";
    }

    private static CyclingOption<string> ThreeStates(Owner owner, List<string>? writes = null) => new(
        ["a", "b", "c"],
        value => value.ToUpperInvariant(),
        () => owner.Current,
        value =>
        {
            owner.Current = value;
            writes?.Add(value);
        });

    [Fact]
    public void Label_ShowsTheCurrentState()
    {
        var option = ThreeStates(new Owner());

        Assert.Equal("A", option.Label);
        Assert.Equal("a", option.Value);
    }

    [Fact]
    public void Cycle_Advances_AndWrapsAround()
    {
        var owner = new Owner();
        var option = ThreeStates(owner);

        option.Cycle();
        Assert.Equal("B", option.Label);
        option.Cycle();
        Assert.Equal("C", option.Label);
        option.Cycle();

        Assert.Equal("A", option.Label); // 末档回头
    }

    [Fact]
    public void Cycle_WritesThroughToTheOwner()
    {
        var owner = new Owner();
        var writes = new List<string>();

        ThreeStates(owner, writes).CycleCommand.Execute(null);

        Assert.Equal(["b"], writes);
        Assert.Equal("b", owner.Current);
    }

    [Fact]
    public void Refresh_FollowsAChangeMadeElsewhere()
    {
        var owner = new Owner();
        var option = ThreeStates(owner);
        var raised = new List<string?>();
        ((INotifyPropertyChanged)option).PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        owner.Current = "c"; // 播放条上的那颗键改的
        option.Refresh();

        Assert.Equal("C", option.Label);
        Assert.Contains(nameof(CyclingOption<string>.Label), raised);
        Assert.Contains(nameof(CyclingOption<string>.Value), raised);
    }

    [Fact]
    public void UnknownCurrentValue_FallsBackToTheFirstState()
    {
        var owner = new Owner { Current = "存量脏数据" };
        var option = ThreeStates(owner);

        option.Cycle();

        Assert.Equal("A", option.Label);
    }
}
