using CMusic.Modules.Music.ViewModels.Toast;
using Xunit;

namespace CMusic.Modules.Music.Tests.ViewModels.Toast;

/// <summary>
/// toast 的状态机:亮一句、到点收起、新来的顶掉旧的并重新计时。
/// 「多久以后收起」是外面给的,这里登记进一个列表,由用例点名放行,把时序钉死。
/// </summary>
public sealed class MusicToastViewModelTests
{
    private readonly List<Action> _alarms = [];

    private MusicToastViewModel Create() => new(hide =>
    {
        _alarms.Add(hide);
        return () => _alarms.Remove(hide);
    });

    [Fact]
    public void StaysDark_UntilSomethingIsShown()
    {
        var toast = Create();

        Assert.False(toast.IsVisible);
        Assert.Equal(0, toast.Opacity);
        Assert.Equal(string.Empty, toast.Text);
        Assert.Empty(_alarms);
    }

    [Fact]
    public void Show_LightsTheLine_AndSetsOneAlarm()
    {
        var toast = Create();

        toast.Show("已加入歌单「通勤」");

        Assert.True(toast.IsVisible);
        Assert.Equal(1, toast.Opacity);
        Assert.Equal("已加入歌单「通勤」", toast.Text);
        var alarm = Assert.Single(_alarms);
        alarm();

        Assert.False(toast.IsVisible);
        Assert.Equal(0, toast.Opacity);
        Assert.Empty(_alarms);
    }

    [Fact]
    public void ANewLine_ReplacesTheOldOne_AndRestartsTheClock()
    {
        var toast = Create();
        toast.Show("第一句");

        toast.Show("第二句");

        Assert.Equal("第二句", toast.Text);
        Assert.True(toast.IsVisible);
        var alarm = Assert.Single(_alarms); // 旧那句的闹钟撤了,只剩新的
        alarm();

        Assert.False(toast.IsVisible);
    }

    [Fact]
    public void TheOldLineAlarm_RingingLate_DoesNotHideTheNewLine()
    {
        var toast = Create();
        toast.Show("第一句");
        var oldAlarm = Assert.Single(_alarms);
        toast.Show("第二句");

        oldAlarm(); // 时钟不守规矩:被撤掉的旧闹钟还是响了

        Assert.True(toast.IsVisible);
        Assert.Equal("第二句", toast.Text);
    }

    [Fact]
    public void Hide_CancelsTheAlarm_AndIsHarmlessWhenAlreadyDark()
    {
        var toast = Create();
        toast.Show("一句");
        var alarm = Assert.Single(_alarms);

        toast.Hide();
        toast.Hide();

        Assert.False(toast.IsVisible);
        Assert.Empty(_alarms);
        alarm();
        Assert.False(toast.IsVisible);
    }

    [Fact]
    public void Changes_RaiseNotificationsSoTheViewFollows()
    {
        var toast = Create();
        var changed = new List<string?>();
        toast.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        toast.Show("一句");
        Assert.Single(_alarms)();

        Assert.Contains(nameof(toast.Text), changed);
        Assert.Equal(2, changed.Count(name => name == nameof(toast.IsVisible)));
        Assert.Equal(2, changed.Count(name => name == nameof(toast.Opacity)));
    }
}
