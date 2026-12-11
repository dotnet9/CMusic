using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using Xunit;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Ai;

/// <summary>
/// 助手对话循环在真外壳里怎么落到浮窗上:写操作变成审批卡(措辞照原型)、批准才播、拒绝留痕、
/// 「自动」档与「高危询问」档下的常规写操作不问直接做、只读工具的轨迹并进回复(可展开)、
/// 问卡点选项续跑、切语言开场白与建议键跟着换。模型是脚本化的(TestSupport/ScriptedLlmHandler)。
/// </summary>
public sealed class AiConversationUiTests : MusicUiTests
{
    [Fact]
    public Task PlayCall_RaisesThePrototypeApprovalCard_AndNothingPlaysBeforeYouApprove() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("正在播放《歌1》。"));
        await app.OpenDockAsync();

        await app.SayAsync("播放歌1");
        await app.UntilApprovalAsync();

        var card = app.Ai.Messages.Single(m => m.IsApproval);
        // 原型:即将执行 play_music:播放《歌1》 / 写操作 · 审批档:每次询问 / 批准执行 + 拒绝
        Assert.Contains("即将执行 play_music:播放《歌1》", ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Contains("写操作 · 审批档:每次询问", ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Contains(Tr.R(ShellLang.Ai.PendingState), ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Equal("each", card.ApprovalMode);
        Assert.Equal(
            ["批准执行", "拒绝"],
            app.Keys("aiprimary").Concat(app.Keys("aisecondary")).Select(b => HeadlessUi.TextOf(b) ?? string.Empty));
        Assert.Equal(1, app.Llm.Requests); // 挂起等批准,没有再请求模型
        Assert.Empty(app.Shell.NowPlaying!.Queue); // 没批准就不播
    });

    [Fact]
    public Task WhileWaitingForApproval_TheToolRowsReadLikeWords_NotRawJson() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 5 }),
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("正在播放《歌1》。"));
        await app.OpenDockAsync();

        await app.SayAsync("播放歌1");
        await app.UntilApprovalAsync();

        // 只读工具已执行完(发起 + 拿到结果两行都在),写工具挂着等批准:三行都只说人话,不露参数 JSON
        Assert.Equal(["toolcall", "toolresult", "toolcall", "approval"], app.Ai.Messages.Skip(2).Select(m => m.Kind).ToArray());
        var texts = ScriptedAiApp.Texts(app.Dock());
        Assert.Contains("✓", texts);
        Assert.Contains("⌘", texts);
        Assert.Contains("搜索「歌」", texts); // search_music 的结果行
        Assert.DoesNotContain(texts, t => t.Contains('{') || t.Contains("\\u"));
    });

    [Fact]
    public Task Approve_RunsThePlay_FoldsTheKeysAway_AndTheAssistantWrapsUp() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("正在播放《歌1》。"));
        await app.OpenDockAsync();
        await app.SayAsync("播放歌1");
        await app.UntilApprovalAsync();
        var card = app.Ai.Messages.Single(m => m.IsApproval);

        await app.ClickAsync("aiprimary", "批准执行");
        await app.UntilRepliedAsync();

        Assert.Equal(Tr.R(ShellLang.Ai.ApprovedState), card.ApprovalState);
        Assert.Empty(app.Keys("aiprimary")); // 定了就收起,只留结果
        Assert.Empty(app.Keys("aisecondary"));
        Assert.Contains(Tr.R(ShellLang.Ai.ApprovedState), ScriptedAiApp.Texts(app.BubbleOf(card)));
        var queue = app.Shell.NowPlaying!.Queue;
        Assert.NotEmpty(queue);
        Assert.Equal("歌1", queue[0].Title);
        Assert.Equal("正在播放《歌1》。", app.Ai.Messages[^1].Text);
        Assert.Equal(2, app.Llm.Requests);
    });

    [Fact]
    public Task Reject_RecordsTheRefusal_AndNothingPlays() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("好的,不播了。"));
        await app.OpenDockAsync();
        await app.SayAsync("播放歌1");
        await app.UntilApprovalAsync();
        var card = app.Ai.Messages.Single(m => m.IsApproval);

        await app.ClickAsync("aisecondary", Tr.R(ShellLang.Ai.Reject));
        await app.UntilRepliedAsync();

        Assert.Equal(Tr.R(ShellLang.Ai.RejectedState), card.ApprovalState);
        Assert.Empty(app.Keys("aiprimary"));
        Assert.Empty(app.Shell.NowPlaying!.Queue);
        Assert.Equal("好的,不播了。", app.Ai.Messages[^1].Text); // 拒绝的回执喂回模型,模型接着收尾
        Assert.Equal(2, app.Llm.Requests);
    });

    [Fact]
    public Task AutoApproval_PlaysWithoutAsking() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("正在播放《歌1》。"));
        await app.OpenLibraryAsync();
        app.Shell.AiApprovalMode = "auto";
        app.Shell.SaveAppSettings();
        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        await app.SayAsync("播放歌1");
        await app.UntilRepliedAsync();

        Assert.DoesNotContain(app.Ai.Messages, m => m.IsApproval);
        Assert.Equal("歌1", app.Shell.NowPlaying!.Queue[0].Title);
        Assert.Equal("正在播放《歌1》。", app.Ai.Messages[^1].Text);
    });

    [Fact]
    public Task ProductDefaultHighRisk_PlaysWithoutAsking() => Ui(async () =>
    {
        // 卡带清单声明默认「高危询问」(= 原型默认档):用户没选过档,播放是常规写操作,不问直接播
        using var app = new ScriptedAiApp(
            MusicTestProducts.CMusic with { DefaultAiApproval = "highrisk" },
            ScriptedLlmHandler.Calls("play_music", new { query = "歌1" }),
            ScriptedLlmHandler.Says("正在播放《歌1》。"));
        await app.OpenLibraryAsync();
        Assert.Equal("highrisk", app.Shell.AiApprovalMode); // 没人选过:键面就是产品默认档
        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        await app.SayAsync("播放歌1");
        await app.UntilRepliedAsync();

        Assert.DoesNotContain(app.Ai.Messages, m => m.IsApproval);
        Assert.Equal("歌1", app.Shell.NowPlaying!.Queue[0].Title);
        Assert.Equal("正在播放《歌1》。", app.Ai.Messages[^1].Text);
    });

    [Fact]
    public Task ProductDefaultHighRisk_StillAsksForARiskyCall_NamingTheApprovalMode() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            MusicTestProducts.CMusic with { DefaultAiApproval = "highrisk" },
            ScriptedLlmHandler.Calls("add_radio_source", new { name = "社区台", url = "https://radio.example/community.m3u" }),
            ScriptedLlmHandler.Says("好的,不添加了。"));
        await app.OpenLibraryAsync();
        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        await app.SayAsync("帮我添加一个电台源");
        await app.UntilApprovalAsync();

        // 审批卡自己报档:产品默认档就是「高危询问」
        var card = app.Ai.Messages.Single(m => m.IsApproval);
        Assert.Contains("写操作 · 审批档:高危询问", ScriptedAiApp.Texts(app.BubbleOf(card)));
        Assert.Equal("highrisk", card.ApprovalMode);
    });

    [Fact]
    public Task HighRiskApproval_StillAsksForARiskyCall_NamingTheApprovalMode() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("add_radio_source", new { name = "社区台", url = "https://radio.example/community.m3u" }),
            ScriptedLlmHandler.Says("好的,不添加了。"));
        await app.OpenLibraryAsync();
        app.Shell.AiApprovalMode = "highrisk";
        app.Shell.SaveAppSettings();
        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        await app.SayAsync("帮我添加一个电台源");
        await app.UntilApprovalAsync();

        var card = app.Ai.Messages.Single(m => m.IsApproval);
        var lines = ScriptedAiApp.Texts(app.BubbleOf(card));
        Assert.Contains("即将执行 add_radio_source:添加电台源「社区台」", lines);
        Assert.Contains("写操作 · 审批档:高危询问", lines); // 加源是高危:这一档仍要问

        await app.ClickAsync("aisecondary", Tr.R(ShellLang.Ai.Reject));
        await app.UntilRepliedAsync();

        Assert.Equal(Tr.R(ShellLang.Ai.RejectedState), card.ApprovalState);
        Assert.Equal("好的,不添加了。", app.Ai.Messages[^1].Text);
    });

    [Fact]
    public Task ReadTools_RunWithoutAsking_AndTheirTraceFoldsIntoTheReply_BehindAToggle() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("search_music", new { query = "歌", limit = 5 }),
            ScriptedLlmHandler.Says("找到 2 首。"));
        await app.OpenDockAsync();

        await app.SayAsync("帮我找一下 Tycho 的歌曲");
        await app.UntilRepliedAsync();

        Assert.DoesNotContain(app.Ai.Messages, m => m.IsApproval);
        var reply = app.Ai.Messages[^1];
        Assert.Equal("找到 2 首。", reply.Text);
        Assert.Single(reply.ToolLines);
        Assert.Equal(1, reply.Steps);
        Assert.DoesNotContain(app.Ai.Messages, m => m.IsTool); // 中间行不再留在对话流里

        // 回复脚下:▸ 1 步(收起);点开 → 这轮的轨迹行可见
        var toggle = app.Keys("ailink").Single(b => ScriptedAiApp.Texts(b).Any(t => t.EndsWith("1 步")));
        Assert.StartsWith("▸", ScriptedAiApp.Texts(toggle)[0]);
        Assert.DoesNotContain(ScriptedAiApp.Texts(app.Dock()), t => t.StartsWith("search_music:"));

        await HeadlessUi.ClickAsync(app.Window, toggle);

        Assert.True(reply.IsTraceOpen);
        Assert.Contains(ScriptedAiApp.Texts(app.Dock()), t => t.StartsWith("search_music:"));
    });

    [Fact]
    public Task AskUser_PausesWithOptionKeys_AndThePickResumesTheLoop() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(
            ScriptedLlmHandler.Calls("ask_user", new { question = "想听哪一首?", options = new[] { "歌1", "歌2" } }),
            ScriptedLlmHandler.Says("这就播放。"));
        await app.OpenDockAsync();

        await app.SayAsync("放首歌");
        await app.UntilQuestionAsync();

        var question = app.Ai.Messages.Single(m => m.IsQuestion);
        var lines = ScriptedAiApp.Texts(app.BubbleOf(question));
        Assert.Contains("想听哪一首?", lines);
        Assert.Contains(Tr.R(ShellLang.Ai.AskHint), lines);
        Assert.Equal(["歌1", "歌2"], app.Keys("aisugg").Select(b => HeadlessUi.TextOf(b) ?? string.Empty)); // 选项键与建议键同款
        Assert.Equal(1, app.Llm.Requests);

        await HeadlessUi.ClickAsync(app.Window, app.Key("aisugg", "歌2"));
        await app.UntilRepliedAsync();

        Assert.False(question.IsAwaitingAnswer);
        Assert.Contains(Tr.F(ShellLang.Ai.AnsweredState, "歌2"), ScriptedAiApp.Texts(app.BubbleOf(question)));
        Assert.Empty(app.Keys("aisugg"));
        Assert.Equal("这就播放。", app.Ai.Messages[^1].Text);
        Assert.Equal(2, app.Llm.Requests);
    });

    [Fact]
    public Task SwitchingLanguage_RewritesTheWelcomeBubble_AndFlipsTheSuggestions() => Ui(async () =>
    {
        using var app = new ScriptedAiApp();
        await app.OpenDockAsync();
        try
        {
            await app.Shell.ApplyLanguage("en-US");

            var welcome = app.BubbleOf(app.Ai.Messages[0]).GetVisualDescendants().OfType<TKCode.Arc.Markdown>().Single();
            Assert.StartsWith("Hi!", welcome.Text);
            var suggestions = app.Keys("aisugg").Select(b => HeadlessUi.TextOf(b) ?? string.Empty);
            Assert.Equal("Find songs by Tycho", suggestions.First());
            Assert.Equal(6, suggestions.Count()); // 原型 .suggestions 六枚
            Assert.Equal("Create a playlist", suggestions.Last());
        }
        finally
        {
            await app.Shell.ApplyLanguage("zh-CN"); // 语言是全局的:还给后面的用例
        }
    });
}
