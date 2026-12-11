using System.Text;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using CMusic.Infrastructure.Data;
using CMusic.Infrastructure.Intelligence;
using CMusic.Infrastructure.Library;
using CMusic.Infrastructure.Platform;
using CMusic.Modules.Music.ViewModels.Shell;
using CMusic.Playback.Engine;
using CMusic.Shell;
using CMusic.Shell.ViewModels;
using CMusic.Shell.ViewModels.Ai;
using CMusic.Snaps;
using CMusic.Snaps.Music;
using CodeWF.Toolkit.EventBus;

// 界面快照:无头渲染各视图为 PNG,并做布局自检——
// 越界(被窗口边缘切掉)/挤压(容器装不下)/无模板(Arc 未覆盖的控件,渲染为空白)。
// 用法:dotnet run --project tests/CMusic.Snaps -- [输出目录]
var outDir = args.FirstOrDefault(a => !a.StartsWith("--"))
    ?? Path.Combine(Path.GetTempPath(), "cmusic-snaps");
Directory.CreateDirectory(outDir);

// 注意:必须直接调 ConfigureApp(builder),不能 builder.With(ConfigureApp)——
// Avalonia 的 With(Action<AppBuilder>) 会丢掉 UseArc 在 AfterSetup 里注册的安装回调,
// 实测两者分别得到 2123 个设计令牌与 0 个令牌(控件全部裸奔)。
var appBuilder = AppBuilder.Configure<SnapsApp>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
ShellProgram.ConfigureApp(appBuilder);
appBuilder.SetupWithoutStarting();

var exitCode = 0;
var interactionFailures = 0;
using var done = new CancellationTokenSource();
Dispatcher.UIThread.Post(async () =>
{
    try
    {
        interactionFailures = await SnapAllAsync(outDir);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(ex);
        exitCode = 1;
    }
    finally
    {
        done.Cancel();
    }
});
Dispatcher.UIThread.MainLoop(done.Token);
if (interactionFailures > 0)
{
    Console.WriteLine($"CMusic.Snaps:点击自动化 {interactionFailures} 项失败");
    exitCode = 1;
}
return exitCode;

static async Task<int> SnapAllAsync(string outDir)
{
    var root = Path.Combine(Path.GetTempPath(), "cmusic-snaps-lib");
    if (Directory.Exists(root))
    {
        Directory.Delete(root, recursive: true);
    }

    var dataRoot = Path.Combine(root, "data");

    // 音乐库:生成几首 WAV,开库首扫自动入库。
    var musicRoot = Path.Combine(root, "music");
    Directory.CreateDirectory(musicRoot);
    GenerateMusic(musicRoot);
    var musicVm = new MusicAppViewModel(SnapsProducts.CMusic,
        new LibrarySessionFactory(dataRoot), () => VideoPlayerSession.CreateShared(),
        new SettingsStore(Path.Combine(dataRoot, "settings.cmusic.json")), new EventBus());
    await musicVm.OpenLibraryAsync(musicRoot);

    var report = new StringBuilder();
    var clippedTotal = 0;

    var musicWindow = SnapsWindow.Create(musicVm);
    await Task.Delay(2500);

    foreach (var (width, height) in new[] { (1360, 860), (1100, 700) })
    {
        // 卡带窗口按产品主题出图(珊瑚种子 + 原型令牌预设 + 默认深色);出这块作用域整体还原拾光主题。
        using (new ProductThemeScope())
        {
            musicWindow.Show();
            await Task.Delay(800);
            foreach (var module in new[] { "music", "ai", "settings" })
            {
                await musicVm.NavigateToAsync(module);
                await SnapTasks.SettleAsync();
                clippedTotal += await SnapTasks.SnapAsync(musicWindow, $"cmusic-{module}-{width}x{height}", outDir, width, height, report);
            }

            musicWindow.Hide();
        }
    }

    // 卡带默认就是深色(上面的 cmusic-* 快照),这里补它的浅色态。
    using (new ProductThemeScope(TKCode.Arc.ArcAppearance.Light))
    {
        musicWindow.Show();
        await Task.Delay(800);
        await musicVm.NavigateToAsync("music");
        await SnapTasks.SettleAsync();
        clippedTotal += await SnapTasks.SnapAsync(musicWindow, "cmusic-music-light-1360x860", outDir, 1360, 860, report);
        musicWindow.Hide();
    }

    TKCode.Arc.ArcThemeManager.Current.Apply(t => t.Appearance(TKCode.Arc.ArcAppearance.Light));
    await SnapTasks.SettleAsync();

    // —— 交互自动化:音乐(真实点击芯片/播放/下一首,VM 状态断言)——场景本体在 MusicScenario ——
    int musicFailures;
    using (new ProductThemeScope())
    {
        musicWindow.Show();
        await Task.Delay(800);
        await musicVm.NavigateToAsync("music");
        await SnapTasks.SettleAsync();

        var musicScenario = new SnapContext(musicWindow, report, outDir);
        musicFailures = await MusicScenario.RunAsync(musicScenario, musicVm, musicRoot);
        clippedTotal += musicScenario.Clipped;
    }
    musicWindow.Hide();

    var boundaryFailures = RunBoundaryChecks(report);
    File.WriteAllText(Path.Combine(outDir, "report.txt"), report.ToString());
    Console.WriteLine(report.ToString());
    return musicFailures + boundaryFailures;
}

static void GenerateMusic(string root)
{
    // 几首不同"文件名歌名"的最小 WAV(0.5 秒 440Hz),首扫入库后专辑/歌手墙有内容。
    var names = new[] { "夜车", "海边的散步", "清晨咖啡馆", "雨天窗户" };
    var artists = new[] { "林晚", "林晚", "陈路", "陈路" };
    var sampleRate = 8000;
    var samples = sampleRate / 2;
    for (var i = 0; i < names.Length; i++)
    {
        var path = Path.Combine(root, $"{names[i]} - {artists[i]}.wav");
        using var wav = File.Create(path);
        using var writer = new BinaryWriter(wav);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (var j = 0; j < samples; j++)
        {
            writer.Write((short)(short.MaxValue * Math.Sin(2 * Math.PI * 440 * j / sampleRate)));
        }
    }
}

static int RunBoundaryChecks(StringBuilder report)
{
    // 能力边界 + ask_user 目录断言(复用共享层 AI 依赖,不需要模型与 Key)。
    var failures = 0;

    void Check(bool ok, string name)
    {
        if (!ok)
        {
            failures++;
        }

        report.AppendLine(ok ? $"## boundary: {name} ✓" : $"## boundary: {name} ✗");
    }

    var names = AiToolCatalog.Build().Select(t => t.Def.Name).ToList();
    Check(names.Contains("ask_user"), "ask_user 已进目录");

    var dir = Path.Combine(Path.GetTempPath(), "cmusic-boundary-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    var settings = new SettingsStore(Path.Combine(dir, "settings.json"));
    var aiTools = new AiTools(new MetadataStore(new GalleryDatabase(dir)), dir);

    var musicOnly = new HashSet<AiToolModule> { AiToolModule.Music };
    var vm = new AiViewModel(aiTools, settings, musicOnly);
    var narrow = vm.CandidateSpecs("deep", musicOnly).Select(t => t.Def.Name).ToList();
    Check(narrow.Contains("ask_user") && narrow.Contains("play_music") && !narrow.Contains("search_photos"),
        "能力边界收窄到音乐+ask_user");

    vm.ApplyRuntimeModules(musicOnly);
    var prompt = vm.CurrentSystemPrompt();
    Check(prompt.Contains("已开启模块:音乐"), "提示词能力边界只列已开启模块");

    settings.Save(settings.Load() with { AiRolePrompt = "你是细致的音乐管家;先汇报再行动。" });
    Check(vm.CurrentSystemPrompt().StartsWith("你是细致的音乐管家"), "角色提示词组装在前");

    var miss = aiTools.DispatchAsync("ask_user", "{}").GetAwaiter().GetResult();
    Check(miss.Contains("question 不能为空"), "ask_user 坏参数可读报错");
    var hitAsk = aiTools.DispatchAsync("ask_user",
        "{\"question\":\"删哪些?\",\"options\":[\"全部\",\"仅重复\"] }").GetAwaiter().GetResult();
    Check(hitAsk.Contains("删哪些?") && hitAsk.Contains("仅重复"), "ask_user 直通回执");

    Console.WriteLine($"## boundary: 能力边界/ask_user 断言完成,失败 {failures}");
    return failures;
}
