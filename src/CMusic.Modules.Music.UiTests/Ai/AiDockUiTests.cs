using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.UiTests.Support;
using CMusic.Modules.Music.Views.Ai;
using CMusic.Modules.Music.Views.Player;
using Xunit;
using ArcButton = TKCode.Arc.Button;
using Lang = CMusic.Modules.Music.Localization.Language;
using ShellLang = CMusic.Shell.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Ai;

/// <summary>
/// AI 浮窗(原型 .ai-panel)在真产品壳里的样子与交互:侧栏入口展开、单层头、欢迎气泡 + 六枚建议键(点一下即发送)、
/// 气泡化对话(用户靠右深红、助手靠左)、输入行回车发送、✕ 收起、落在播放条上方。
/// 模型是脚本化的(TestSupport/ScriptedLlmHandler),对话循环不碰网络。
/// </summary>
public sealed class AiDockUiTests : MusicUiTests
{
    [Fact]
    public Task SidebarEntry_OpensTheDock_WithThePrototypeHead_WelcomeBubble_AndSixSuggestions() => Ui(async () =>
    {
        using var app = new ScriptedAiApp();
        await app.OpenLibraryAsync();
        Assert.False(app.Shell.IsAiDockOpen);

        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        Assert.True(app.Shell.IsAiDockOpen);
        var dock = app.Dock();
        var texts = ScriptedAiApp.Texts(dock);

        // 头(原型 .ai-head):标题 + 来源小字 + ✕(小字随设置即改即反映:脚本化模型名在此)
        Assert.Contains(Tr.R(Lang.Ai.PanelTitle), texts);
        Assert.Contains(texts, t => t.Contains("scripted")); // 来源小字:开库设置的脚本化模型名即改即反映
        var close = app.Keys("aiclose").Single();
        Assert.Equal("✕", HeadlessUi.TextOf(close));
        Assert.Equal(13.0, ScriptedAiApp.TextBlocks(dock).Single(t => t.Classes.Contains("aititle")).FontSize);
        Assert.Equal(10.0, ScriptedAiApp.TextBlocks(dock).Single(t => t.Classes.Contains("aisub")).FontSize);

        // 对话区(原型 .ai-body:内边距 16)
        Assert.Equal(new Thickness(16), dock.GetVisualDescendants().OfType<ScrollViewer>().First().Padding);

        // 欢迎气泡:原型的那句开场白,在靠左的气泡里(13 圆角、11×13 内边距、bubble 底)
        var welcome = app.BubbleOf(app.Ai.Messages[0]);
        Assert.Equal(Tr.R(Lang.Ai.Welcome), welcome.GetVisualDescendants().OfType<TKCode.Arc.Markdown>().Single().Text);
        Assert.Equal(HorizontalAlignment.Left, welcome.HorizontalAlignment);
        Assert.Equal(new CornerRadius(13), welcome.CornerRadius);
        Assert.Equal(new Thickness(11, 13), welcome.Padding);
        Assert.Equal(Color.Parse("#252A30"), ((ISolidColorBrush)welcome.Background!).Color); // 变量 bubble

        // 六枚建议键(原型 .suggestions):左对齐、sugg 底、sugg-line 描边、10 圆角、内边距 10、11px
        var suggestions = app.Keys("aisugg");
        Assert.Equal(
            ["帮我找一下 Tycho 的歌曲", "看看我收藏了哪些歌", "统计一下我的音乐库", "播放 Sunset Lover", "添加一个电台源", "帮我建一个歌单"],
            suggestions.Select(b => HeadlessUi.TextOf(b) ?? string.Empty));
        var key = suggestions[0];
        Assert.Equal(HorizontalAlignment.Stretch, key.HorizontalAlignment);
        Assert.Equal(new CornerRadius(10), key.CornerRadius);
        Assert.Equal(new Thickness(10), key.Padding);
        Assert.Equal(Color.Parse("#22272D"), ((ISolidColorBrush)key.Background!).Color); // 变量 sugg
        Assert.Equal(Color.Parse("#353B43"), ((ISolidColorBrush)key.BorderBrush!).Color); // 变量 sugg-line
        Assert.Equal(11.0, ScriptedAiApp.TextBlocks(key).First().FontSize);

        // 输入行:占位「说说你想听什么…」+ 发送键(accent 底)
        Assert.Equal(Tr.R(Lang.Ai.InputPlaceholder), app.InputBox().PlaceholderText);
        var send = app.Keys("aisend").Single(); // 停止键在生成中才替上来
        Assert.Equal(Tr.R(ShellLang.Ai.Send), HeadlessUi.TextOf(send));
        Assert.Equal(Color.Parse("#E85570"), ((ISolidColorBrush)send.Background!).Color); // 变量 accent

        // 落位(原型 .ai-panel{right:22px;bottom:92px}):390×510,贴主区右边 22,底边在播放条底往上 92
        var panel = (Control)dock.Parent!;
        Assert.Equal((390.0, 510.0), (panel.Bounds.Width, panel.Bounds.Height));
        var topRight = panel.TranslatePoint(new Point(panel.Bounds.Width, 0), app.Window)!.Value;
        Assert.Equal(app.Window.Bounds.Width - 22, topRight.X, 1);
        var player = HeadlessUi.Visible<MiniPlayerBar>(app.Window).Single();
        var playerBottom = player.TranslatePoint(new Point(0, player.Bounds.Height), app.Window)!.Value.Y;
        var panelBottom = panel.TranslatePoint(new Point(0, panel.Bounds.Height), app.Window)!.Value.Y;
        Assert.Equal(playerBottom - 92, panelBottom, 1);
    });

    [Fact]
    public Task SuggestionKey_SendsItself_TheUserBubbleSitsRight_AndTheReplySitsLeft() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(ScriptedLlmHandler.Says("库里有 2 首。"));
        await app.OpenDockAsync();

        await HeadlessUi.ClickIntoViewAsync(app.Window, app.Key("aisugg", "统计一下我的音乐库"));
        await app.UntilRepliedAsync();

        Assert.Equal(1, app.Llm.Requests);
        Assert.Equal(["assistant", "user", "assistant"], app.Ai.Messages.Select(m => m.Kind).ToArray());
        Assert.Empty(app.Keys("aisugg")); // 往来一开始,建议键就退场(原型只在欢迎时给)
        Assert.Equal(string.Empty, app.Ai.Input);

        var welcome = app.BubbleOf(app.Ai.Messages[0]);
        var user = app.BubbleOf(app.Ai.Messages[1]);
        var reply = app.BubbleOf(app.Ai.Messages[2]);
        var userText = ScriptedAiApp.TextBlocks(user).Single(t => t.Classes.Contains("aitext"));
        Assert.Equal("统计一下我的音乐库", userText.Text);

        // 原型 .bubble.user:靠右、#4a2c33 底、#fdeef1 字;助手气泡靠左
        Assert.Equal(HorizontalAlignment.Right, user.HorizontalAlignment);
        Assert.Equal(Color.Parse("#4A2C33"), ((ISolidColorBrush)user.Background!).Color);
        Assert.Equal(Color.Parse("#FDEEF1"), ((ISolidColorBrush)userText.Foreground!).Color);
        Assert.Equal(12.0, userText.FontSize);
        Assert.Equal(HorizontalAlignment.Left, reply.HorizontalAlignment);
        var userRight = user.TranslatePoint(new Point(user.Bounds.Width, 0), app.Window)!.Value.X;
        var replyRight = reply.TranslatePoint(new Point(reply.Bounds.Width, 0), app.Window)!.Value.X;
        Assert.True(userRight > replyRight);
        // 两个助手气泡都从左边同一处起步
        Assert.Equal(
            welcome.TranslatePoint(default, app.Window)!.Value.X,
            reply.TranslatePoint(default, app.Window)!.Value.X);
        Assert.Equal("库里有 2 首。", reply.GetVisualDescendants().OfType<TKCode.Arc.Markdown>().Single().Text);
    });

    [Fact]
    public Task EnterInTheInput_SendsTheTypedLine_AndClearsTheBox() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(ScriptedLlmHandler.Says("好。"));
        await app.OpenDockAsync();

        await app.SayAsync("看看我收藏了哪些歌");
        await app.UntilRepliedAsync();

        Assert.Equal(1, app.Llm.Requests);
        Assert.Equal("user", app.Ai.Messages[1].Kind);
        Assert.Equal("看看我收藏了哪些歌", app.Ai.Messages[1].Text);
        Assert.Equal(string.Empty, app.Ai.Input);
        Assert.Equal(string.Empty, app.InputBox().Text);
        Assert.Equal("好。", app.Ai.Messages[^1].Text);
    });

    [Fact]
    public Task CloseKey_FoldsTheDockAway_AndTheEntryBringsItBackWithTheConversationIntact() => Ui(async () =>
    {
        using var app = new ScriptedAiApp(ScriptedLlmHandler.Says("好。"));
        await app.OpenDockAsync();
        await app.SayAsync("看看我收藏了哪些歌");
        await app.UntilRepliedAsync();

        await HeadlessUi.ClickAsync(app.Window, app.Key("aiclose", "✕"));

        Assert.False(app.Shell.IsAiDockOpen);
        Assert.Empty(HeadlessUi.Visible<MusicAiDockView>(app.Window));

        await HeadlessUi.ClickIntoViewAsync(app.Window, app.SidebarAiEntry());

        Assert.True(app.Shell.IsAiDockOpen);
        Assert.Equal(3, app.Ai.Messages.Count); // 对话还在
    });
}
