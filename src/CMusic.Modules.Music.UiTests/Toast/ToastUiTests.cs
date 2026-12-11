using Avalonia.Controls;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.ViewModels.Events;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Toast;

/// <summary>
/// toast 宿主(原型 .toast)在真产品壳里:模块往总线上发的反馈弹成窗口底部居中、播放条之上的一句话,过一会儿自己淡出,
/// 同时写侧栏状态行;AI 批准播放弹「正在播放:…」,拒绝弹「已拒绝播放请求」。此前这些事件发出去没人接,全丢了。
/// </summary>
public sealed class ToastUiTests : MusicUiTests
{
    private static Border ToastOf(Window window) =>
        HeadlessUi.Visible<Border>(window).Single(b => b.Classes.Contains("toast"));

    /// <summary>开浮窗、问一句,等「搜曲库」这一轮收尾:回复里带着带「播放」键的结果卡。</summary>
    private static async Task<ScriptedAiApp> AskWithAPlayCardAsync()
    {
        var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 20 }),
            ScriptedLlmHandler.Says("找到几首。"));
        await app.OpenDockAsync();
        await app.SayAsync("帮我找一下 Tycho 的歌曲");
        await app.UntilRepliedAsync();
        return app;
    }

    [Fact]
    public Task AMusicToast_LightsUpCenteredAboveThePlayerBar_AndWritesTheSidebarStatus() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();

        app.Bus.Publish(new MusicToastEvent("已加入歌单「通勤」"));
        await HeadlessUi.SettleAsync();

        var toast = ToastOf(app.Window);
        Assert.True(app.App.Toast.IsVisible);
        Assert.Equal("已加入歌单「通勤」", string.Concat(ScriptedAiApp.Texts(toast)));
        Assert.Equal("已加入歌单「通勤」", app.App.StatusLine); // 原型 toast():状态行跟着写
        Assert.False(toast.IsHitTestVisible); // 原型 pointer-events:none
        var frame = app.Window.Bounds.Size;
        Assert.Equal(frame.Width / 2, toast.Bounds.Center.X, 1); // 整窗水平居中(跨侧栏与主列)
        Assert.Equal(frame.Height - 88, toast.Bounds.Bottom, 1); // 原型 bottom:88,落在播放条之上
    });

    [Fact]
    public Task ItGoesOutOnItsOwn_AfterAboutTwoSeconds() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();

        app.Bus.Publish(new MusicToastEvent("扫描完成"));
        await HeadlessUi.WaitUntilAsync(() => app.App.Toast.IsVisible);
        await HeadlessUi.WaitUntilAsync(() => !app.App.Toast.IsVisible, timeoutMs: 5000);

        Assert.False(app.App.Toast.IsVisible);
        Assert.Equal(0, app.App.Toast.Opacity);
        Assert.Equal("扫描完成", app.App.Toast.Text); // 文字留着(原型只摘掉 show 类)
    });

    [Fact]
    public Task StatusPosts_ReachTheSidebarLine_AndToastOnlyWhenAsked() => Ui(async () =>
    {
        using var app = new MusicTestApp(productShell: true);
        await app.OpenAsync();

        app.Bus.Publish(new MusicStatusEvent("扫描完成")); // 要提醒的
        app.Bus.Publish(new MusicStatusEvent("专辑 3 张", notify: false)); // 只记状态的

        Assert.Equal("专辑 3 张", app.App.StatusLine); // 侧栏状态行同步最近动作
        Assert.Equal("扫描完成", app.App.Toast.Text); // 「只记状态」的那条不弹,也不顶掉正在亮的
        Assert.True(app.App.Toast.IsVisible);
    });

    [Fact]
    public Task ApprovingAPlay_ToastsWhatIsNowPlaying() => Ui(async () =>
    {
        using var app = await AskWithAPlayCardAsync();
        var landed = app.WatchCurrentIndex();
        await app.ClickPlayKeyAsync(app.Ai.Messages[^1].ResultCards[0].Rows[1]);
        await app.UntilApprovalAsync();
        var playing = Tr.F(Lang.Status.PlayingFormat, "歌2", "未知艺术家");
        Assert.NotEqual(playing, app.Shell.Toast.Text); // 没批准就没播:此刻亮着的最多是别的反馈(开库扫描完成之类)

        await app.ClickAsync("aiprimary", "批准执行");
        await app.UntilPlaySettledAsync(landed);

        Assert.Equal(playing, app.Shell.Toast.Text); // 原型 play():正在播放:歌名
        Assert.True(app.Shell.Toast.IsVisible);
        Assert.Equal(app.Shell.Toast.Text, app.Shell.StatusLine);
    });

    [Fact]
    public Task RejectingAPlay_ToastsTheRefusal() => Ui(async () =>
    {
        using var app = await AskWithAPlayCardAsync();
        await app.ClickPlayKeyAsync(app.Ai.Messages[^1].ResultCards[0].Rows[1]);
        await app.UntilApprovalAsync();

        await app.ClickAsync("aisecondary", Tr.R(ShellLang.Ai.Reject));

        Assert.Equal(Tr.R(Lang.Ai.PlayRejected), app.Shell.Toast.Text); // 原型:已拒绝播放请求
        Assert.True(app.Shell.Toast.IsVisible);
        Assert.Empty(app.Shell.NowPlaying!.Queue);
    });
}
