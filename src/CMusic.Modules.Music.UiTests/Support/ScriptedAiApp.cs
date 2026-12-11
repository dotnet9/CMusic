using Avalonia.Controls;
using Avalonia.VisualTree;
using CMusic.Content.Ai;
using CMusic.Modules.Music.TestSupport;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Modules.Music.Views.Ai;
using CMusic.Shell.ViewModels.Ai;
using CMusic.Shell.ViewModels.Ai.Cards;
using Lang = CMusic.Modules.Music.Localization.Language;
using Tr = CMusic.Shell.Localization.Tr;

namespace CMusic.Modules.Music.UiTests.Support;

/// <summary>
/// 带脚本化模型的真产品壳:开库、配好接口地址与模型名(对话循环读的是落盘设置)、从侧栏入口打开 AI 浮窗。
/// 助手的对话循环不碰网络也跑完整条链——工具真的执行、审批卡真的挂起。
/// </summary>
public sealed class ScriptedAiApp : IDisposable
{
    public ScriptedAiApp(params AiChatResult[] script)
        : this(trackCount: 2, script)
    {
    }

    /// <summary>换一份产品身份开库(验「产品默认审批档」:清单声明 highrisk 时,没选过档就不问播放)。</summary>
    public ScriptedAiApp(CMusic.Shell.ViewModels.ShellProduct? product, params AiChatResult[] script)
        : this(trackCount: 2, script, product)
    {
    }

    /// <param name="trackCount">音乐文件夹里预先放几首 WAV(歌1 … 歌N;验结果卡的行数上限时多放几首)。</param>
    public ScriptedAiApp(int trackCount, params AiChatResult[] script)
        : this(trackCount, script, product: null)
    {
    }

    private ScriptedAiApp(int trackCount, AiChatResult[] script, CMusic.Shell.ViewModels.ShellProduct? product)
    {
        Llm = new ScriptedLlmHandler(script);
        App = new MusicTestApp(trackCount, aiClient: new LlmClient(new HttpClient(Llm)), productShell: true, product: product);
    }

    /// <summary>脚本化的模型(Requests = 跑了几轮)。</summary>
    public ScriptedLlmHandler Llm { get; }

    public MusicTestApp App { get; }

    public Window Window => App.Window;

    public MusicAppViewModel Shell => App.App;

    /// <summary>助手(开库后才建得出来)。</summary>
    public AiViewModel Ai => Shell.AiModule!;

    /// <summary>开库并把接口地址、模型名落盘(审批档缺省「每次询问」)。</summary>
    public async Task OpenLibraryAsync()
    {
        await App.OpenAsync();
        Shell.AiBaseUrl = "http://scripted.test/v1";
        Shell.AiModel = "scripted";
        Shell.SaveAppSettings();
    }

    /// <summary>开库后点侧栏底部的助手入口,展开 AI 浮窗。</summary>
    public async Task OpenDockAsync()
    {
        await OpenLibraryAsync();
        await HeadlessUi.ClickIntoViewAsync(Window, SidebarAiEntry());
        Dock(); // 真浮窗在窗口里才算打开
    }

    /// <summary>侧栏底部的助手入口。</summary>
    public Button SidebarAiEntry() =>
        HeadlessUi.Visible<Button>(Window).Single(b => b.Classes.Contains("aientry"));

    /// <summary>窗口里那个 AI 浮窗。</summary>
    public MusicAiDockView Dock() => HeadlessUi.Visible<MusicAiDockView>(Window).Single();

    /// <summary>浮窗的输入框(Arc 输入框里层的文本框)。</summary>
    public TextBox InputBox() =>
        HeadlessUi.Visible<TextBox>(Window).Single(b => b.PlaceholderText == Tr.R(Lang.Ai.InputPlaceholder));

    /// <summary>在浮窗输入框里打一句话、回车发出去。</summary>
    public async Task SayAsync(string text)
    {
        await HeadlessUi.TypeIntoAsync(Window, InputBox(), text);
        await HeadlessUi.PressEnterAsync(Window);
    }

    /// <summary>等模型要调写操作:审批卡出现。</summary>
    public Task UntilApprovalAsync() => HeadlessUi.WaitUntilAsync(() => Ai.Messages.Any(m => m.IsApproval));

    /// <summary>等模型要反问:问卡出现。</summary>
    public Task UntilQuestionAsync() => HeadlessUi.WaitUntilAsync(() => Ai.Messages.Any(m => m.IsQuestion));

    /// <summary>等这一轮收尾:循环停了、没有挂起的审批与提问、最后一条是带正文的助手回复。</summary>
    public Task UntilRepliedAsync() => HeadlessUi.WaitUntilAsync(() =>
        !Ai.IsBusy && !Ai.PendingAsk && Ai.Messages[^1] is { IsAssistant: true, HasText: true });

    /// <summary>浮窗里某条消息的气泡(用户 / 助手 / 审批 / 问卡都是气泡)。</summary>
    public Border BubbleOf(AiChatItemViewModel item) =>
        HeadlessUi.Visible<Border>(Window).Single(b => b.Classes.Contains("bubble") && ReferenceEquals(b.DataContext, item));

    /// <summary>浮窗里带某个类名、看得见的键。</summary>
    public List<TKCode.Arc.Button> Keys(string @class) =>
        HeadlessUi.Visible<TKCode.Arc.Button>(Window).Where(b => b.Classes.Contains(@class)).ToList();

    /// <summary>按键面文字找一颗带该类名的键;找不到就把现有的键列出来。</summary>
    public TKCode.Arc.Button Key(string @class, string text) =>
        Keys(@class).SingleOrDefault(b => HeadlessUi.TextOf(b) == text)
        ?? throw new InvalidOperationException(
            $"浮窗里没有键面为「{text}」的 {@class} 键;窗口里看得见的键:"
            + string.Join(" | ", HeadlessUi.Visible<TKCode.Arc.Button>(Window)
                .Select(b => $"[{string.Join(",", b.Classes)}]{HeadlessUi.TextOf(b)}")));

    /// <summary>点一颗带该类名、键面是该文字的键。</summary>
    public Task ClickAsync(string @class, string text) => HeadlessUi.ClickIntoViewAsync(Window, Key(@class, text));

    /// <summary>结果卡某一行的动作键(「播放」):键的数据上下文就是这一行。</summary>
    public TKCode.Arc.Button PlayKeyOf(AiResultRowViewModel row) =>
        HeadlessUi.Visible<TKCode.Arc.Button>(Window)
            .Single(b => b.Classes.Contains("aiplay") && ReferenceEquals(b.DataContext, row));

    /// <summary>点结果卡某一行的「播放」键。</summary>
    public Task ClickPlayKeyAsync(AiResultRowViewModel row) => HeadlessUi.ClickIntoViewAsync(Window, PlayKeyOf(row));

    /// <summary>
    /// 盯住播放器的「当前第几首」,记下之后每一次落点。无头环境里音频引擎起不来,起播失败会顺着队列往下走,
    /// 所以「从哪一首起播」看第一个落点,不能看最后停在哪。
    /// </summary>
    public List<int> WatchCurrentIndex()
    {
        var seen = new List<int>();
        var player = Shell.NowPlaying!;
        player.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(player.CurrentIndex))
            {
                seen.Add(player.CurrentIndex);
            }
        };
        return seen;
    }

    /// <summary>等这次播放请求走完:位置已经落过、助手也不再忙。</summary>
    public Task UntilPlaySettledAsync(List<int> seen) =>
        HeadlessUi.WaitUntilAsync(() => seen.Count > 0 && !Ai.IsBusy);

    /// <summary>控件里看得见的文本块。</summary>
    public static List<TextBlock> TextBlocks(Control scope) =>
        [.. scope.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)];

    /// <summary>控件里看得见的文字(带 Run 的文本块按 Run 拼)。</summary>
    public static List<string> Texts(Control scope) => [.. TextBlocks(scope).Select(TextOf)];

    /// <summary>文本块的文字:行内是一串 Run 时按 Run 拼起来(TextBlock.Text 会把 Run 用空格接回,不是真实渲染的文字)。</summary>
    public static string TextOf(TextBlock block) =>
        block.Inlines is { Count: > 0 } inlines
            ? string.Concat(inlines.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text))
            : block.Text ?? string.Empty;

    public void Dispose() => App.Dispose();
}
