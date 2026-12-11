using Avalonia.Layout;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Shell.ViewModels.Ai.Cards;
using Xunit;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Ai;

/// <summary>
/// 结果卡(原型 .ai-result)在真外壳的 AI 浮窗里怎么落:只读工具的返回变成回复气泡里的行——曲目一行一首带「播放」键、
/// 曲库统计一行概览;点「播放」是一次精确到这一首的 play_music 调用请求,照原型走审批档:该问就出审批卡、批准才播
/// (同卡曲目整列入队、从点的那首起播),免审直接做,拒绝不播;这些都不是模型的回合(不请求模型、不留工具行)。
/// </summary>
public sealed class AiResultCardUiTests : MusicUiTests
{
    /// <summary>开库、开浮窗、问一句,等「搜曲库」这一轮收尾:回复里带着结果卡。</summary>
    private static async Task<ScriptedAiApp> AskWithASearchCardAsync(int trackCount = 2)
    {
        var app = new ScriptedAiApp(trackCount,
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 20 }),
            ScriptedLlmHandler.Says("找到几首。"));
        await app.OpenDockAsync();
        await app.SayAsync("帮我找一下 Tycho 的歌曲");
        await app.UntilRepliedAsync();
        return app;
    }

    /// <summary>「搜曲库」这一轮模型只说两次话:第一次要调工具,第二次收尾;之后点结果卡上的键都不该再找它。</summary>
    private const int ModelRoundsOfASearchReply = 2;

    private static System.Collections.Generic.IReadOnlyList<AiResultRowViewModel> RowsOf(ScriptedAiApp app) =>
        app.Ai.Messages[^1].ResultCards[0].Rows;

    [Fact]
    public Task SearchResults_TurnIntoACardInsideTheReply_OnePlayKeyPerRow() => Ui(async () =>
    {
        using var app = await AskWithASearchCardAsync();

        var reply = app.Ai.Messages[^1];
        Assert.Equal("找到几首。", reply.Text);
        var rows = Assert.Single(reply.ResultCards).Rows;
        Assert.Equal(["歌1", "歌2"], rows.Select(r => r.Title).ToArray());
        Assert.All(rows, row =>
        {
            Assert.Equal("♫", row.Glyph);
            Assert.Equal("播放", row.ActionLabel);
            Assert.Equal("play_music", row.Action!.ToolName);
        });

        // 浮窗里真的画出来了:每行一颗播放键、标题可见;不露参数 JSON
        var texts = ScriptedAiApp.Texts(app.Dock());
        Assert.Contains("歌1", texts);
        Assert.Contains("歌2", texts);
        Assert.Equal(2, app.Keys("aiplay").Count);
        Assert.DoesNotContain(texts, t => t.Contains('{') || t.Contains(".wav"));
        Assert.DoesNotContain(app.Ai.Messages, m => m.IsTool); // 中间的工具行照旧收进轨迹
    });

    [Fact]
    public Task BubblesHugTheirContent_UpToNineTenths_LikeThePrototype() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 20 }),
            ScriptedLlmHandler.Says("找到几首。"));
        await app.OpenDockAsync();
        var welcome = app.BubbleOf(app.Ai.Messages[0]).Bounds.Width; // 长开场白:折行,撑到九成
        Assert.True(welcome > app.Dock().Bounds.Width * 0.75, $"开场白气泡宽 {welcome}");

        await app.SayAsync("帮我找一下 Tycho 的歌曲");
        await app.UntilRepliedAsync();

        // 短回复 + 结果卡:气泡贴着内容(卡片多宽它就多宽),不再不管正文多短都撑满九成;正文靠左
        var reply = app.BubbleOf(app.Ai.Messages[^1]);
        Assert.True(reply.Bounds.Width < welcome * 0.8, $"回复气泡宽 {reply.Bounds.Width},开场白 {welcome}");
        var text = reply.GetVisualDescendants().OfType<TKCode.Arc.Markdown>().Single();
        Assert.Equal(HorizontalAlignment.Left, text.HorizontalAlignment);
        Assert.True(text.MaxWidth < 120 && text.Bounds.Width <= text.MaxWidth, $"正文宽 {text.Bounds.Width},上限 {text.MaxWidth}");
    });

    [Fact]
    public Task PlayKey_RaisesThePrototypeApprovalCard_AndNothingPlaysBeforeYouApprove() => Ui(async () =>
    {
        using var app = await AskWithASearchCardAsync();
        var row = RowsOf(app)[1];
        Assert.Equal("歌2", row.Title);

        await app.ClickPlayKeyAsync(row);
        await app.UntilApprovalAsync();

        // 原型 requestPlay:即将执行 play_music:播放《歌2》 + 写操作 · 审批档:每次询问 + 批准执行 / 拒绝
        var card = app.Ai.Messages.Single(m => m.IsApproval);
        Assert.Contains("即将执行 play_music:播放《歌2》", ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Contains("写操作 · 审批档:每次询问", ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Empty(app.Shell.NowPlaying!.Queue);
        Assert.Equal(ModelRoundsOfASearchReply, app.Llm.Requests); // 不是模型的回合:不请求模型
        Assert.DoesNotContain(app.Ai.Messages, m => m.IsTool); // 也没有工具行
        Assert.False(app.Ai.IsBusy);
    });

    [Fact]
    public Task Approve_PlaysTheCardAsAQueue_StartingFromTheRowYouPicked() => Ui(async () =>
    {
        using var app = await AskWithASearchCardAsync();
        await app.ClickPlayKeyAsync(RowsOf(app)[1]);
        await app.UntilApprovalAsync();
        var card = app.Ai.Messages.Single(m => m.IsApproval);
        var landed = app.WatchCurrentIndex();

        await app.ClickAsync("aiprimary", "批准执行");
        await app.UntilPlaySettledAsync(landed);

        var player = app.Shell.NowPlaying!;
        Assert.Equal(["歌1", "歌2"], player.Queue.Select(r => r.Title).ToArray()); // 同卡曲目整列入队,顺序照卡
        Assert.Equal(1, landed[0]); // 从点的那一首(第二行)起播
        Assert.Equal(Tr.R(ShellLang.Ai.ApprovedState), card.ApprovalState);
        Assert.Equal(ModelRoundsOfASearchReply, app.Llm.Requests); // 批准后也不找模型收尾:播放条自己会说话
        Assert.False(app.Ai.IsBusy);
    });

    [Fact]
    public Task Reject_LeavesTheQueueEmpty_AndRecordsTheRefusalOnTheCard() => Ui(async () =>
    {
        using var app = await AskWithASearchCardAsync();
        await app.ClickPlayKeyAsync(RowsOf(app)[1]);
        await app.UntilApprovalAsync();
        var card = app.Ai.Messages.Single(m => m.IsApproval);

        await app.ClickAsync("aisecondary", Tr.R(ShellLang.Ai.Reject));

        Assert.Equal(Tr.R(ShellLang.Ai.RejectedState), card.ApprovalState);
        Assert.Empty(app.Keys("aiprimary"));
        Assert.Empty(app.Shell.NowPlaying!.Queue);
        Assert.Equal(ModelRoundsOfASearchReply, app.Llm.Requests);
    });

    [Fact]
    public Task AutoApproval_PlaysStraightFromTheKey_WithoutAsking() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 20 }),
            ScriptedLlmHandler.Says("找到 2 首。"));
        await app.OpenLibraryAsync();
        app.Shell.AiApprovalMode = "auto";
        app.Shell.SaveAppSettings();
        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());
        await app.SayAsync("帮我找一下 Tycho 的歌曲");
        await app.UntilRepliedAsync();

        var landed = app.WatchCurrentIndex();
        await app.ClickPlayKeyAsync(RowsOf(app)[0]);
        await app.UntilPlaySettledAsync(landed);

        Assert.DoesNotContain(app.Ai.Messages, m => m.IsApproval); // 原型:自动档直接播
        Assert.Equal(["歌1", "歌2"], app.Shell.NowPlaying!.Queue.Select(r => r.Title).ToArray());
        Assert.Equal(0, landed[0]); // 点的第一行
        Assert.Equal(ModelRoundsOfASearchReply, app.Llm.Requests);
    });

    [Fact]
    public Task LibraryStats_TurnIntoAOneLineOverview_WithoutArtOrKeys() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("music_stats", new { }),
            ScriptedLlmHandler.Says("这是你的曲库概览。"));
        await app.OpenDockAsync();

        await app.SayAsync("统计一下我的音乐库");
        await app.UntilRepliedAsync();

        var row = Assert.Single(Assert.Single(app.Ai.Messages[^1].ResultCards).Rows);
        Assert.Equal("2 首歌曲", row.Title); // 千分位照原型「1,286 首歌曲」
        Assert.Matches(@"^\d+ 张专辑 · \d+ 位歌手$", row.Subline);
        Assert.Null(row.Glyph);
        Assert.Null(row.Action);
        Assert.Empty(app.Keys("aiplay"));
        Assert.Contains("2 首歌曲", ScriptedAiApp.Texts(app.Dock()));
    });

    [Fact]
    public Task LongLists_ShowSixRows_ButPlayTheWholeColumn() => Ui(async () =>
    {
        using var app = await AskWithASearchCardAsync(trackCount: 8);

        var rows = RowsOf(app);
        Assert.Equal(6, rows.Count); // 卡最多画六行
        Assert.Equal(["歌1", "歌2", "歌3", "歌4", "歌5", "歌6"], rows.Select(r => r.Title).ToArray());
        Assert.Equal(6, app.Keys("aiplay").Count);

        await app.ClickPlayKeyAsync(rows[4]); // 点第五行
        await app.UntilApprovalAsync();
        var landed = app.WatchCurrentIndex();
        await app.ClickAsync("aiprimary", "批准执行");
        await app.UntilPlaySettledAsync(landed);

        var player = app.Shell.NowPlaying!;
        Assert.Equal(Enumerable.Range(1, 8).Select(i => $"歌{i}"), player.Queue.Select(r => r.Title).ToArray()); // 入队的是全部八首
        Assert.Equal(4, landed[0]); // 从点的那一首(第五行)起播
    });

    [Fact]
    public Task ARefusedAction_ShowsTheToolSErrorInTheStream_AfterYouApprove() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(); // 剧本是空的:这一轮从头到尾都不该去找模型
        await app.OpenDockAsync();

        await app.Ai.RunResultActionCommand.ExecuteAsync(
            new AiResultAction("播放", "play_music", """{"file":"nope.wav"}""", "播放《nope》"));
        await app.UntilApprovalAsync();
        var card = app.Ai.Messages.Single(m => m.IsApproval);
        Assert.Contains("即将执行 play_music:播放《nope》", ScriptedAiApp.Texts(app.BubbleOf(card)));

        await app.ClickAsync("aiprimary", "批准执行");
        await HeadlessUi.WaitUntilAsync(() => app.Ai.Messages[^1].IsError);

        Assert.Contains("nope.wav", app.Ai.Messages[^1].Text); // 工具的回执原样摆出来,不吞
        Assert.Equal(Tr.R(ShellLang.Ai.ApprovedState), card.ApprovalState);
        Assert.Equal(0, app.Llm.Requests);
        Assert.Empty(app.Shell.NowPlaying!.Queue);
    });
}
