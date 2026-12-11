using CMusic.Core.Imaging;
using CMusic.Core.Layout;
using CMusic.Infrastructure.Backup;
using CMusic.Content.Ai;
using CMusic.Content.Cinema;
using CMusic.Content.Resources;
using CMusic.Content.Iptv;
using CMusic.Core.Media;
using CMusic.Core.Matching;
using CMusic.Infrastructure.Cinema;
using CMusic.Infrastructure.Data;
using CMusic.Infrastructure.Imaging;
using CMusic.Infrastructure.Intelligence;
using CMusic.Infrastructure.Mcp;
using CMusic.Infrastructure.Platform;
using ModelContextProtocol.Protocol;
using System.Text.Json;
using CMusic.Infrastructure.Interop;
using CMusic.Infrastructure.Playback;
using CMusic.Infrastructure.Resources;
using CMusic.Infrastructure.Scanning;
using CMusic.Infrastructure.TV;
using CMusic.Playback;
using CMusic.Playback.Arc;
using CMusic.Playback.Ffmpeg;
using CMusic.Playback.Probe;
using CMusic.Playback.TvClip;
using CMusic.Playback.Subtitles;
using System.IO.Compression;
using TKCode.Arc;
using LibVLCSharp.Shared;
using Microsoft.Data.Sqlite;
using SkiaSharp;
using System.Text;

// 无 UI 断言自测(命令行工具链不引测试框架,先用可执行 target 做检查)。
var failures = new List<string>();

const string SampleFfprobeJson = """
{
  "streams": [
    {
      "codec_name": "h264",
      "codec_type": "video",
      "field_order": "progressive",
      "color_range": "tv"
    },
    {
      "codec_name": "aac",
      "codec_type": "audio"
    }
  ],
  "format": {
    "format_name": "mov,mp4,m4a,3gp,3g2,mj2"
  }
}
""";

const string SampleFfprobeHdrJson = """
{
  "streams": [
    {
      "codec_name": "hevc",
      "codec_type": "video",
      "field_order": "tt",
      "color_transfer": "smpte2084",
      "color_primaries": "bt2020"
    }
  ],
  "format": {
    "format_name": "mov,mp4,m4a,3gp,3g2,mj2"
  }
}
""";

RunSettingsChecks();
RunMusicChecks();
RunLocalLlmAdvisorChecks();
await RunPlaybackChecks();
await RunVlcChecks();
RunSubtitleChecks();
RunAiLoopChecks();
RunProgressChecks();
await RunAiChecks();
await RunPlaybackRouteChecks();
RunLocalLlmChecks();
await RunMcpChecks();
RunLocalizationChecks();

if (failures.Count == 0)
{
    Console.WriteLine("CMusic.Checks:全部通过 ✓");
    return 0;
}

foreach (var failure in failures)
{
    Console.WriteLine($"✗ {failure}");
}

Console.WriteLine($"CMusic.Checks:失败 {failures.Count} 项");
return 1;

void Expect(bool condition, string name)
{
    if (!condition)
    {
        failures.Add(name);
    }
}

/// <summary>从当前目录向上找指定相对路径(仓库根处运行 dotnet run 时即命中)。</summary>
static string? FindDirectoryUpward(string relativePath)
{
    var directory = new DirectoryInfo(Environment.CurrentDirectory);
    for (var i = 0; i < 6 && directory is not null; i++)
    {
        var candidate = Path.Combine(directory.FullName, relativePath);
        if (Directory.Exists(candidate))
        {
            return candidate;
        }

        directory = directory.Parent;
    }

    return null;
}

/// <summary>编码布局校验:pad 段之前一位必须是 eos(全满时 eos 在末尾)。</summary>
void RunSettingsChecks()
{
    // 设置存取:写读回环,损坏文件回退默认值。
    var file = Path.Combine(Path.GetTempPath(), "cmusic-settings-" + Guid.NewGuid().ToString("N") + ".json");
    var store = new SettingsStore(file);

    Expect(store.Load().LastLibraryPath is null, "无文件时返回默认设置");

    store.Save(new AppSettings(@"D:\Photos"));
    var reloaded = new SettingsStore(file).Load();
    Expect(reloaded.LastLibraryPath == @"D:\Photos", "保存后能原样读回");

    File.WriteAllText(file, "{ broken json");
    Expect(new SettingsStore(file).Load().LastLibraryPath is null, "损坏文件回退默认值");

    try
    {
        File.Delete(file);
    }
    catch (IOException)
    {
        // 临时文件清理失败不作为检查失败。
    }
}

void RunLocalizationChecks()
{
    // i18n 往返:双库 JSON 装载 + zh/en 双向切换(设置页语言选择器的底层断言)。
    CMusic.Shell.Localization.LangBootstrap.Initialize();
    var shell = CMusic.Shell.Localization.Language.Settings.Save;
    var mgr = CodeWF.Toolkit.Lang.I18nManager.Instance;
    Expect(mgr.GetResource(shell) == "保存设置", "Shell zh-CN 资源命中(默认)");
    CMusic.Shell.Localization.LangBootstrap.SetCulture("en-US");
    Expect(mgr.GetResource(shell) == "Save Settings", "Shell en-US 切换命中");
    Expect(mgr.GetResource(CMusic.Modules.Music.Localization.Language.Settings.AppearanceSection) == "Appearance",
        "Music en-US 资源命中");
    CMusic.Shell.Localization.LangBootstrap.SetCulture("zh-CN");
    Expect(mgr.GetResource(CMusic.Modules.Music.Localization.Language.Settings.AppearanceSection) == "外观",
        "Music 切回 zh-CN");
}

void RunMusicChecks()
{
    var dir = Path.Combine(Path.GetTempPath(), "cmusic-music-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    var root = Path.Combine(dir, "music");
    Directory.CreateDirectory(root);

    // 造一个最小 PCM WAV(44 字节头 + 0.5 秒 440Hz),TagLib 能读出时长;无标签走文件名回退。
    var sampleRate = 8000;
    var seconds = 0.5;
    var samples = (int)(sampleRate * seconds);
    var songPath = Path.Combine(root, "听风的歌.wav");
    using (var wav = File.Create(songPath))
    using (var writer = new BinaryWriter(wav))
    {
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);            // PCM
        writer.Write((short)1);            // 单声道
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);      // byte rate
        writer.Write((short)2);            // block align
        writer.Write((short)16);           // bits
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (var i = 0; i < samples; i++)
        {
            writer.Write((short)(short.MaxValue * Math.Sin(2 * Math.PI * 440 * i / sampleRate)));
        }
    }

    File.WriteAllBytes(Path.Combine(root, "坏文件.flac"), [1, 2, 3]);

    var db = new CMusic.Infrastructure.Music.MusicDatabase(Path.Combine(dir, "Music.db"));
    var report = CMusic.Infrastructure.Music.MusicLibraryScanner.Scan(root, db);
    Expect(report.Upserted == 1 && report.Skipped == 1, $"扫描入库 1 跳过坏文件 1(实际 {report.Upserted}/{report.Skipped})");
    var tracks = db.GetAllTracks();
    Expect(tracks.Count == 1, "曲库恰有一首");
    var track = tracks[0];
    Expect(track.Title == "听风的歌", "无标签回退文件名做歌名");
    Expect(track.Artist == "未知艺术家" && track.Album == "未知专辑", "缺标签回退未知艺术家/专辑");
    Expect(Math.Abs(track.DurationMs - 500) < 60, $"WAV 时长读取正确(实际 {track.DurationMs}ms)");

    db.SetTracksFavorite([track.FilePath], true);
    Expect(db.GetFavoriteTracks().Count == 1 && db.GetFavoriteTracks()[0].Title == "听风的歌", "收藏往返");
    Expect(db.SearchTracks("听风").Count == 1, "按标题搜命中");
    Expect(db.SearchTracks("未知").Count == 1, "按艺术家搜命中");

    var again = CMusic.Infrastructure.Music.MusicLibraryScanner.Scan(root, db);
    Expect(again.Upserted == 0, "重扫幂等(不重复入库)");
    File.Delete(songPath);
    var pruned = CMusic.Infrastructure.Music.MusicLibraryScanner.Scan(root, db);
    Expect(pruned.Pruned == 1 && db.CountTracks() == 0, "文件删除后重扫清行");

    // 电台:源/站点/收藏/删除级联。
    var source = db.AddSource("测试电台源", "https://radio.invalid/list.m3u");
    Expect(db.GetSources().Count == 1, "电台源入库");
    var added = db.UpsertStations([
        ("城市之声", "https://stream.invalid/city", "华语", source.Id),
        ("夜航电台", "https://stream.invalid/night", "华语", source.Id),
        ("City FM", "https://stream.invalid/city2", "EN", source.Id),
    ]);
    Expect(added == 3, $"站点批量入库 3(实际 {added})");
    var dup = db.UpsertStations([("城市之声·重拉", "https://stream.invalid/city", "华语", source.Id)]);
    Expect(dup == 0 && db.GetStations().Count == 3, "站点按 URL 去重(重拉不重复)");
    Expect(db.SearchStations("城市").Count == 1, "站点按名搜索");
    var station = db.GetStations()[0];
    db.SetStationFavorite(station.Id, true);
    Expect(db.GetStations().First(st => st.Id == station.Id).Favorite, "站点收藏往返");
    db.RemoveSource(source.Id);
    Expect(db.GetSources().Count == 0 && db.GetStations().Count == 0, "删源级联清站点");

    // 音乐 AI 工具:派发链路(检索/统计/播放回调/源删)。
    var played = new List<string>();
    var aiTools = new AiTools(new MetadataStore(new GalleryDatabase(dir)), root,
        music: db, playFile: (t, f) => played.Add(t + "|" + f));
    db.AddSource("AI测试源", "https://radio.invalid/ai.m3u");
    db.UpsertStations([("AI城市之声", "https://stream.invalid/ai-city", "华语", db.GetSources()[0].Id)]);
    var stats = aiTools.DispatchAsync("music_stats", "{}").GetAwaiter().GetResult();
    Expect(stats.Contains("\"tracks\":0") && stats.Contains("\"radio_stations\":1"), "music_stats 曲库空但电台计数正确");
    var stationHit = aiTools.DispatchAsync("play_music", "{\"query\":\"AI城市\"}").GetAwaiter().GetResult();
    Expect(stationHit.Contains("AI城市之声") && played.Count == 1 && played[0].Contains("https://stream.invalid/ai-city"),
        "play_music 命中电台走播放回调");
    var miss = aiTools.DispatchAsync("play_music", "{\"query\":\"不存在的歌\"}").GetAwaiter().GetResult();
    Expect(miss.Contains("没找到"), "播不存在的曲目给可读错误");
    var removed = aiTools.DispatchAsync("remove_radio_source", "{\"name\":\"AI测试源\"}").GetAwaiter().GetResult();
    Expect(removed.Contains("AI测试源") && db.GetStations().Count == 0, "remove_radio_source 级联清站点");
    var searchMiss = aiTools.DispatchAsync("search_music", "{\"query\":\"x\"}").GetAwaiter().GetResult();
    Expect(searchMiss.Contains("\"total\":0"), "search_music 空库干净返回");
}

void RunLocalLlmAdvisorChecks()
{
    // 从真清单取档位:1.5B(1.1GB)/3B-VL(2.8GB)/4B-VL(3.3GB)/8B-VL(6.2GB)。
    var catalog = LocalLlmCatalog.Load(File.ReadAllText(
        FindRepoFile("Resources", "Models", "local-llm.json")));
    var byId = catalog.Options.ToDictionary(o => o.Id);
    Expect(byId.Count >= 5, $"清单档位齐全(实际 {byId.Count})");

    // 家用机:RTX 4070 12G + 32G 内存 → 全档 GPU 加速,8B 顶格可跑。
    var home = new LocalLlmHardware(32L * 1024 * 1024 * 1024, "NVIDIA GeForce RTX 4070", 12L * 1024 * 1024 * 1024);
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen3vl:8b"], home) == LocalLlmFitKind.GpuOk, "家用机 8B 走 GPU");
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen2.5:1.5b"], home) == LocalLlmFitKind.GpuOk, "家用机 1.5B 走 GPU");

    // 笔记本:核显(无独立显存)+ 32G 内存 → 全档 CPU 可跑(偏慢)。
    var laptop = new LocalLlmHardware(32L * 1024 * 1024 * 1024, null, null);
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen3vl:4b"], laptop) == LocalLlmFitKind.CpuOk, "笔记本 4B 走 CPU");
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen2.5:1.5b"], laptop) == LocalLlmFitKind.CpuOk, "笔记本 1.5B 走 CPU");

    // 低配:8G 内存无独显 → 8B 资源不足,1.5B 可跑。
    var low = new LocalLlmHardware(8L * 1024 * 1024 * 1024, null, null);
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen3vl:8b"], low) == LocalLlmFitKind.Insufficient, "低配 8B 资源不足");
    Expect(LocalLlmAdvisor.Fit(byId["cmusic-qwen2.5:1.5b"], low) == LocalLlmFitKind.CpuOk, "低配 1.5B 可跑");

    // 徽标文案三态。
    Expect(LocalLlmAdvisor.Badge(LocalLlmFitKind.GpuOk) == "GPU 加速", "GPU 徽标文案");
    Expect(LocalLlmAdvisor.Badge(LocalLlmFitKind.CpuOk).Contains("CPU"), "CPU 徽标文案");
    Expect(LocalLlmAdvisor.Badge(LocalLlmFitKind.Insufficient) == "资源不足", "不足徽标文案");

    // 真机探测冒烟:内存总量必须 > 0(显卡探测结果因机器而异,不断言)。
    var hardware = LocalLlmHardwareProbe.Probe();
    Expect(hardware.RamBytes > 0, $"真机内存探测 > 0(实际 {hardware.RamBytes / 1024 / 1024} MB)");
    Console.WriteLine($"## llm-hw: {hardware.SummaryText}");
}

static string FindRepoFile(params string[] parts)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    for (var i = 0; i < 10 && directory is not null; i++)
    {
        var candidate = directory.FullName;
        foreach (var part in parts)
        {
            candidate = Path.Combine(candidate, part);
        }

        if (File.Exists(candidate))
        {
            return candidate;
        }

        directory = directory.Parent;
    }

    throw new FileNotFoundException("找不到 " + string.Join("/", parts));
}

async Task RunPlaybackChecks()
{
    // 直连判定矩阵:容器/编码/隔行/HDR 的排列组合。
    Expect(DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mov,mp4,m4a,3gp,3g2,mj2", "h264", "aac", IsHdr: false, IsInterlaced: false)),
        "mp4+h264+aac 直连");
    Expect(DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mp4", "hevc", "", IsHdr: false, IsInterlaced: false)),
        "mp4+hevc 无音轨直连");
    Expect(!DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("matroska,mkv", "h264", "aac", IsHdr: false, IsInterlaced: false)),
        "mkv 不直连");
    Expect(!DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mp4", "mpeg2video", "aac", IsHdr: false, IsInterlaced: false)),
        "mpeg2 不直连");
    Expect(!DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mp4", "h264", "dts", IsHdr: false, IsInterlaced: false)),
        "dts 音轨不直连");
    Expect(!DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mp4", "h264", "aac", IsHdr: false, IsInterlaced: true)),
        "隔行不直连");
    Expect(!DirectPlayResolver.CanPlayDirect(
            new MediaTrackInfo("mp4", "h264", "aac", IsHdr: true, IsInterlaced: false)),
        "HDR 不直连");

    // 探针解析:用采样 JSON 断言字段提取与 HDR/隔行标记。
    var probed = MediaProbe.Parse(SampleFfprobeJson);
    Expect(probed is not null, "采样 ffprobe JSON 可解析");
    Expect(probed!.Container.Contains("mov") && probed.Container.Contains("mp4"), "容器名完整保留");
    Expect(probed.VideoCodec == "h264" && probed.AudioCodec == "aac", "主视频/音频编码提取正确");
    Expect(!probed.IsHdr && !probed.IsInterlaced, "SDR 逐行采样无 HDR/隔行标记");

    var hdrProbed = MediaProbe.Parse(SampleFfprobeHdrJson);
    Expect(hdrProbed is not null && hdrProbed.IsHdr && hdrProbed.IsInterlaced,
        "HDR10 隔行采样正确标记");

    // 真实链路:本机有 ffmpeg 才跑 —— 定位、生成测试片、探针回读。
    var paths = FfmpegPaths.Resolve();
    if (paths is null)
    {
        Console.WriteLine("  (未找到 ffmpeg,跳过真实探针链路;tools/fetch-ffmpeg.ps1 可补齐)");
        return;
    }

    var work = Path.Combine(Path.GetTempPath(), "cmusic-playback-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(work);
    var clip = Path.Combine(work, "clip.mp4");
    var generated = await FfmpegRunner.RunAsync(paths,
        $"-f lavfi -i testsrc=duration=0.5:size=128x96:rate=15 -pix_fmt yuv420p -y \"{clip}\"");
    Expect(generated.Success && File.Exists(clip), "ffmpeg 生成测试片成功");

    var info = await MediaProbe.ProbeAsync(paths, clip);
    Expect(info is not null && info.Container.Contains("mp4") && info.VideoCodec == "h264",
        "真实探针回读 mp4/h264");

    try
    {
        Directory.Delete(work, recursive: true);
    }
    catch (IOException)
    {
        // 临时目录清理失败不作为检查失败。
    }
}

async Task RunPlaybackRouteChecks()
{
    // MIME 映射:容器+编码 → canPlayType 口径的 MIME+codecs 串。
    var mp4Mime = ArcMime.For(new MediaTrackInfo("mov,mp4,m4a,3gp", "h264", "aac", IsHdr: false, IsInterlaced: false));
    Expect(mp4Mime == "video/mp4; codecs=\"avc1, mp4a.40.2\"", "mp4+h264+aac → MIME+codecs");
    var hevcMime = ArcMime.For(new MediaTrackInfo("mp4", "hevc", "", IsHdr: false, IsInterlaced: false));
    Expect(hevcMime == "video/mp4; codecs=\"hvc1\"", "mp4+hevc 无音轨 → 仅视频 codecs");
    var dtsMime = ArcMime.For(new MediaTrackInfo("matroska,mkv", "h264", "dts", IsHdr: false, IsInterlaced: false));
    Expect(dtsMime == "video/x-matroska; codecs=\"avc1\"", "未知音轨编码跳过不整串放弃");
    Expect(ArcMime.For(new MediaTrackInfo("rm", "cook", "", IsHdr: false, IsInterlaced: false)) is null,
        "未知容器 → null(放弃 Arc 选路)");
    Expect(ArcMime.ForPath(@"C:\a\movie.mp4") == "video/mp4", "本地路径扩展名 → MIME");
    Expect(ArcMime.ForPath("http://x/y.mp4?token=1") == "video/mp4", "URL 查询串被剥掉");
    Expect(ArcMime.ForPath("http://x/z.m3u8") == "application/vnd.apple.mpegurl", "m3u8 → HLS MIME");
    Expect(ArcMime.ForPath("http://x/noext") is null, "无扩展名 → null");

    // 选路矩阵:isLive / simulated 门控 / 直连画像 / CanPlay 态度 / 扩展名。
    var direct = new MediaTrackInfo("mp4", "h264", "aac", IsHdr: false, IsInterlaced: false);
    var mkv = new MediaTrackInfo("matroska,mkv", "h264", "dts", IsHdr: false, IsInterlaced: false);
    var file = new Uri(@"C:\a\movie.mp4");
    var url = new Uri("http://x/y.mp4");
    var hls = new Uri("http://x/z.m3u8");
    var noExt = new Uri("http://x/play");

    VideoSupport Probably(string _) => VideoSupport.Probably;
    VideoSupport No(string _) => VideoSupport.No;

    Expect(PlaybackRouter.Select(url, isLive: true, direct, backendIsReal: true, Probably)
        == PlaybackEngineKind.Vlc, "直播一律 Vlc");
    Expect(PlaybackRouter.Select(url, isLive: false, direct, backendIsReal: false, Probably)
        == PlaybackEngineKind.Vlc, "simulated 内核门控 → Vlc");
    Expect(PlaybackRouter.Select(file, isLive: false, direct, backendIsReal: true, Probably)
        == PlaybackEngineKind.Arc, "本地直连画像全绿 + CanPlay → Arc");
    Expect(PlaybackRouter.Select(file, isLive: false, direct, backendIsReal: true, No)
        == PlaybackEngineKind.Vlc, "本机 CanPlay=No → Vlc");
    Expect(PlaybackRouter.Select(file, isLive: false, mkv, backendIsReal: true, Probably)
        == PlaybackEngineKind.Vlc, "mkv+dts 画像不直连 → Vlc");
    Expect(PlaybackRouter.Select(file, isLive: false, null, backendIsReal: true, Probably)
        == PlaybackEngineKind.Vlc, "探针失败兜底 Vlc");
    Expect(PlaybackRouter.Select(hls, isLive: false, null, backendIsReal: true, Probably)
        == PlaybackEngineKind.Vlc, "网络 m3u8 → Vlc(MF 不接 HLS)");
    Expect(PlaybackRouter.Select(url, isLive: false, null, backendIsReal: true, Probably)
        == PlaybackEngineKind.Arc, "网络 mp4 直链 → Arc");
    Expect(PlaybackRouter.Select(noExt, isLive: false, null, backendIsReal: true, Probably)
        == PlaybackEngineKind.Vlc, "无扩展名直链 → Vlc");

    // 真实环境门控:自检进程未初始化原生内核,SelectAsync 应全部落 Vlc。
    Expect(!PlaybackRouter.ArcAvailable, "自检进程 Arc 内核未就绪(simulated)");
    Expect(await PlaybackRouter.SelectAsync(url, isLive: false) == PlaybackEngineKind.Vlc,
        "SelectAsync 真实环境(simulated)落 Vlc");

    // 字幕 cue 取词:位置落段内、段间空隙、段外、空轨。
    var track = new CMusic.Playback.Subtitles.SubtitleTrack(
        [new CMusic.Playback.Subtitles.SubtitleCue(0, 1000, "第一句"),
         new CMusic.Playback.Subtitles.SubtitleCue(2000, 3000, "第二句")], "srt");
    Expect(ArcPlaybackSession.CueAt(track, 500) == "第一句", "cue 落段内");
    Expect(ArcPlaybackSession.CueAt(track, 1500) is null, "cue 段间空隙为空");
    Expect(ArcPlaybackSession.CueAt(track, 2500) == "第二句", "cue 落第二段");
    Expect(ArcPlaybackSession.CueAt(track, 4000) is null, "cue 段外为空");
    Expect(ArcPlaybackSession.CueAt(null, 500) is null, "空轨为空");
}

async Task RunVlcChecks()
{
    // 真实播放链路:生成测试片 → libvlc 无界面起播 → 数秒内进入 Playing 且时间在走。
    var paths = FfmpegPaths.Resolve();
    if (paths is null)
    {
        Console.WriteLine("  (未找到 ffmpeg,跳过 libvlc 播放链路)");
        return;
    }

    var work = Path.Combine(Path.GetTempPath(), "cmusic-vlc-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(work);
    var clip = Path.Combine(work, "tone.mp3");
    var generated = await FfmpegRunner.RunAsync(paths,
        $"-f lavfi -i sine=frequency=440:duration=2 -c:a libmp3lame -y \"{clip}\"");
    if (!generated.Success)
    {
        Expect(false, "libvlc 链路前置:生成测试音频");
        return;
    }

    LibVLCSharp.Shared.Core.Initialize();
    using var libVlc = new LibVLC();
    using var player = new MediaPlayer(libVlc);

    var playingSeen = false;
    var endedSeen = false;
    player.Playing += (_, _) => playingSeen = true;
    player.EndReached += (_, _) => endedSeen = true;

    player.Play(new Media(libVlc, new Uri(clip)));

    for (var waited = 0; waited < 10000 && !endedSeen; waited += 100)
    {
        await Task.Delay(100);
    }

    Expect(playingSeen, "libvlc 起播进入 Playing");
    Expect(endedSeen, "libvlc 播放走完到结尾(时钟推进)");

    player.Stop();

    try
    {
        Directory.Delete(work, recursive: true);
    }
    catch (IOException)
    {
        // 临时目录清理失败不作为检查失败。
    }
}

void RunSubtitleChecks()
{
    // SRT:标签剥离、逗号/点毫秒都认、无序号块也认。
    var srt = SubtitleParser.Parse(
        """
        1
        00:00:01,000 --> 00:00:04,500
        <i>Hello</i> world

        2
        00:00:05.000 --> 00:00:07,000
        第二行字幕
        多行文本

        损坏块没有时间轴,应被跳过
        """, "demo.srt");
    Expect(srt.Format == "SRT" && srt.Cues.Count == 2, "SRT 解析出 2 条并跳过坏块");
    Expect(srt.Cues[0].StartMs == 1_000 && srt.Cues[0].EndMs == 4_500, "SRT 逗号毫秒换算正确");
    Expect(srt.Cues[0].Text == "Hello world", "SRT 标签已剥离");
    Expect(srt.Cues[1].Text.Contains('\n'), "SRT 多行文本保留换行");

    // VTT:小数毫秒与 cue 设置尾巴不干扰。
    var vtt = SubtitleParser.Parse(
        """
        WEBVTT

        00:01.000 --> 00:03.000 position:50%
        Web cue
        """, "demo.vtt");
    Expect(vtt.Format == "WEBVTT" && vtt.Cues.Count == 1, "VTT 解析 1 条");
    Expect(vtt.Cues[0].StartMs == 1_000, "VTT 分钟:秒.毫秒换算正确");

    // ASS:Format 行定字段序、覆盖标签剥离、\N 折行、文本含逗号。
    var ass = SubtitleParser.Parse(
        """
        [Script Info]
        Title: demo

        [Events]
        Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
        Dialogue: 0,0:00:01.00,0:00:03.50,Default,,0,0,0,,{\pos(1,2)}你好,世界
        Dialogue: 0,0:00:04.00,0:00:06.00,Default,,0,0,0,,第一行\N第二行
        """, "demo.ass");
    Expect(ass.Format == "ASS" && ass.Cues.Count == 2, "ASS 解析 2 条 Dialogue");
    Expect(ass.Cues[0].StartMs == 1_000 && ass.Cues[0].EndMs == 3_500, "ASS 百分秒时间换算正确");
    Expect(ass.Cues[0].Text == "你好,世界", "ASS 覆盖标签剥离且文本逗号保留");
    Expect(ass.Cues[1].Text.Contains('\n'), "ASS \\N 折成换行");

    // 外挂发现:同名优先、语言尾巴在后。
    var sidecarDir = Path.Combine(Path.GetTempPath(), "cmusic-subs-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(sidecarDir);
    var mediaFile = Path.Combine(sidecarDir, "Movie.mp4");
    File.WriteAllBytes(mediaFile, []);
    File.WriteAllBytes(Path.Combine(sidecarDir, "Movie.ass"), "empty"u8);
    File.WriteAllBytes(Path.Combine(sidecarDir, "Movie.chs.srt"), "empty"u8);
    File.WriteAllBytes(Path.Combine(sidecarDir, "Unrelated.srt"), "empty"u8);
    var sidecars = SubtitleLoader.FindSidecarFiles(mediaFile);
    Expect(sidecars.Count == 2, "只发现 Movie 的 2 个外挂字幕");
    Expect(sidecars[0].EndsWith("Movie.ass", StringComparison.OrdinalIgnoreCase),
        "同名 ass 排在语言尾巴 srt 之前");

    // GB18030 兜底:非 UTF-8 中文字幕可读。
    File.WriteAllBytes(Path.Combine(sidecarDir, "Movie.srt"),
        Encoding.GetEncoding("GB18030").GetBytes("1\n00:00:01,000 --> 00:00:02,000\n中文测试\n"));
    var gbkTrack = SubtitleLoader.LoadFile(Path.Combine(sidecarDir, "Movie.srt"));
    Expect(gbkTrack is not null && gbkTrack.Cues[0].Text == "中文测试", "GB18030 字幕正确解码");

    try
    {
        Directory.Delete(sidecarDir, recursive: true);
    }
    catch (IOException)
    {
        // 临时目录清理失败不作为检查失败。
    }
}

void RunAiLoopChecks()
{
    static byte[] EncodePng(int width, int height)
    {
        using var bitmap = new SkiaSharp.SKBitmap(width, height);
        bitmap.Erase(new SkiaSharp.SKColor(90, 140, 220));
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    // 模型仓库:目录导入(取最大 onnx)→ 原子替换 → 卸载。
    var modelHome = Path.Combine(Path.GetTempPath(), "cmusic-models-" + Guid.NewGuid().ToString("N"));
    var store = new CMusic.Infrastructure.Intelligence.ModelStore(modelHome);
    Expect(!store.IsInstalled, "模型初始未安装");

    var source = Path.Combine(modelHome, "src");
    Directory.CreateDirectory(source);
    File.WriteAllBytes(Path.Combine(source, "small.onnx"), [1, 2, 3]);
    File.WriteAllBytes(Path.Combine(source, "big.onnx"), [1, 2, 3, 4, 5, 6]);
    Expect(store.ImportFromDirectory(source) == store.ModelPath && store.IsInstalled,
        "模型从目录导入成功(落位 model.onnx)");
    var installed = File.ReadAllBytes(store.ModelPath);
    Expect(installed.Length == 6, "同目录多个 ONNX 时取最大的一个");
    store.Uninstall();
    Expect(!store.IsInstalled, "卸载只删模型文件");
    Expect(store.ImportFromDirectory(Path.Combine(modelHome, "empty")) is null,
        "无 ONNX 目录导入安全返回 null");

    // 待识别照片查询:图片优先、视频排除、删除排除、分析过排除。
    var root = Path.Combine(Path.GetTempPath(), "cmusic-ai-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    File.WriteAllBytes(Path.Combine(root, "p1.png"), EncodePng(8, 8));
    File.WriteAllBytes(Path.Combine(root, "p2.png"), EncodePng(9, 9));
    File.WriteAllBytes(Path.Combine(root, "clip.mp4"), []);

    var gallery = new GalleryDatabase(root);
    var metadata = new MetadataStore(gallery);
    metadata.Initialize();
    new LibraryScanner().ScanAsync(root, metadata).GetAwaiter().GetResult();

    Expect(metadata.GetUnanalyzedAssets(10).Count == 2, "两张未分析照片在队列");
    metadata.SaveAnalysis("p1.png", [("sea", 0.9)]);
    Expect(metadata.GetUnanalyzedAssets(10).Single().Id == "p2.png", "分析过的照片出队");
    metadata.MarkDeleted(["p2.png"]);
    Expect(metadata.GetUnanalyzedAssets(10).Count == 0, "回收站照片不入识别队列");

    try
    {
        Directory.Delete(modelHome, recursive: true);
        Directory.Delete(root, recursive: true);
    }
    catch (IOException)
    {
        // 临时目录清理失败不作为检查失败。
    }
}

void RunProgressChecks()
{
    // 续看语义:5 秒内不续、接近片尾清零、中间可续、清单按时间倒序。
    var dbPath = Path.Combine(Path.GetTempPath(), "cmusic-progress-" + Guid.NewGuid().ToString("N"));
    var db = new CMusic.Infrastructure.Playback.PlaybackProgressStore(dbPath);

    Expect(db.GetResumable("a.mkv") is null, "无记录不续播");

    db.Save("a.mkv", 2_000, 120_000);
    Expect(db.GetResumable("a.mkv") is null, "不足 5 秒不续播");

    db.Save("a.mkv", 30_000, 120_000);
    var resume = db.GetResumable("a.mkv");
    Expect(resume is not null && resume!.PositionMs == 30_000 && resume.DurationMs == 120_000,
        "中间位置可续播");

    db.Save("b.mkv", 115_000, 120_000);
    Expect(db.GetResumable("b.mkv") is null, "接近片尾按看完处理(清零)");

    db.Save("a.mkv", 45_000, 120_000);
    var all = db.GetResumableAll();
    Expect(all.Count == 1 && all[0].PositionMs == 45_000, "清单只含可续播且为最新位置");

    db.Save("c.mp4", 10_000, 90_000);
    Expect(db.GetResumableAll().Count == 2, "两部影片均在续看清单");

    try
    {
        File.Delete(dbPath);
    }
    catch (IOException)
    {
        // 临时文件清理失败不作为检查失败。
    }
}

async Task RunAiChecks()
{
    // —— 请求构造:模型/消息角色/工具 schema 嵌入 ——
    var tools = new List<AiToolDef>
    {
        new("search_photos", "搜索照片", "{\"type\":\"object\",\"properties\":{}}"),
    };
    var request = LlmClient.BuildRequestJson("deepseek-chat",
    [
        AiMessage.System("系统提示"),
        AiMessage.User("找照片"),
        AiMessage.AssistantWithCalls([new AiToolCall("call_1", "search_photos", "{\"keyword\":\"海\"}")]),
        AiMessage.ToolResult("call_1", "{\"ok\":true}"),
        AiMessage.Assistant("找到了 3 张"),
    ], tools);
    Expect(request.Contains("\"model\":\"deepseek-chat\""), "请求带模型名");
    Expect(request.Contains("\"role\":\"system\"") && request.Contains("\"role\":\"user\""), "角色齐全");
    Expect(request.Contains("\"tool_call_id\":\"call_1\""), "工具结果带调用 ID");
    Expect(request.Contains("\"type\":\"function\"") && request.Contains("\"parameters\""), "工具 schema 嵌入");
    Expect(request.Contains("搜索照片"), "工具描述进入请求");

    // —— 端点归一:补 /chat/completions,完整地址原样 ——
    Expect(LlmClient.BuildEndpoint("https://api.deepseek.com") == "https://api.deepseek.com/chat/completions",
        "DeepSeek 地址补全");
    Expect(LlmClient.BuildEndpoint("https://api.moonshot.cn/v1/") == "https://api.moonshot.cn/v1/chat/completions",
        "Kimi 地址补全去尾斜杠");
    Expect(LlmClient.BuildEndpoint("http://localhost:11434/v1/chat/completions")
        == "http://localhost:11434/v1/chat/completions", "完整端点不重复拼接");

    // —— 响应解析:纯文本、带工具调用、坏 JSON ——
    var textOnly = LlmClient.ParseResponse("""
        {"choices":[{"message":{"role":"assistant","content":"你好"},"finish_reason":"stop"}]}
        """);
    Expect(textOnly.Content == "你好" && !textOnly.HasToolCalls, "纯文本响应解析");

    // 工具调用样本:外层 JSON 语法引号是普通引号,只有 arguments 值里的引号要转义。
    var argsJson = "{\"ids\":[\"a\"]}";
    var sampleJson = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":null,\"tool_calls\":[{\"id\":\"c9\",\"type\":\"function\",\"function\":{\"name\":\"delete_photos\",\"arguments\":\""
        + argsJson.Replace("\"", "\\\"")
        + "\"}}]},\"finish_reason\":\"tool_calls\"}]}";

    var withCalls = LlmClient.ParseResponse(sampleJson);
    Expect(withCalls.HasToolCalls && withCalls.ToolCalls[0].Name == "delete_photos"
        && withCalls.ToolCalls[0].ArgumentsJson.Contains("a"), "工具调用解析出名字与参数");
    var broken = LlmClient.ParseResponse("<html>bad</html>");
    Expect(broken.Content is null && !broken.HasToolCalls, "坏响应返回空结果不抛");

    // —— 工具集:77 件目录(含音乐 10 件),分档,高危 7 件,审批门禁纯逻辑 ——
    var dir = Path.Combine(Path.GetTempPath(), "cmusic-ai-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    var gallery = new GalleryDatabase(dir);
    var store = new MetadataStore(gallery);
    store.Initialize();
    File.WriteAllBytes(Path.Combine(dir, "海1.png"), EncodePng(24, 18));
    File.WriteAllBytes(Path.Combine(dir, "文档截图.png"), EncodePng(30, 12));
    File.WriteAllBytes(Path.Combine(dir, "样片.mp4"), []);
    new LibraryScanner().ScanAsync(dir, store).GetAwaiter().GetResult();

    var cinemaDb = new CinemaDatabase(Path.Combine(dir, "Cinema.db"));
    cinemaDb.ImportFolder(dir);
    var resourceDb = new ResourceDatabase(Path.Combine(dir, "Resources.db"));
    var progressDb = new PlaybackProgressStore(Path.Combine(dir, "Playback.db"));
    var tvDb = new TVDatabase(Path.Combine(dir, "Television.db"));
    tvDb.ImportPlaylist("测试源", "local",
        """
        #EXTM3U
        #EXTINF:-1 tvg-id="cctv1" group-title="央视",CCTV-1 综合
        http://g1/cctv1
        #EXTINF:-1 group-title="卫视",东方卫视
        http://g1/dongshi
        """);

    var played = new List<string>();
    var aiTools = new AiTools(store, dir, cinemaDb, tvDb, resourceDb, progressDb,
        playFile: (t, f) => played.Add(t + "|" + f));

    var specs = aiTools.Specs;
    var names = specs.Select(s => s.Def.Name).ToList();
    Expect(names.Count == 85, $"工具共 85 件(实际 {names.Count})");
    Expect(names.Distinct().Count() == 85, "工具名无重复");
    Expect(specs.All(s => s.Def.Description.Length > 0), "每个工具都有描述");
    var schemaOk = true;
    var knownTypes = new HashSet<string> { "string", "integer", "number", "boolean", "array", "object" };
    foreach (var spec in specs)
    {
        using var schema = System.Text.Json.JsonDocument.Parse(spec.Def.ParametersJson);
        var root = schema.RootElement;
        if (!root.TryGetProperty("type", out var type) || type.GetString() != "object")
        {
            schemaOk = false;
        }

        if (schemaOk && root.TryGetProperty("required", out var required))
        {
            var properties = root.GetProperty("properties");
            schemaOk = required.EnumerateArray()
                .All(r => properties.TryGetProperty(r.GetString() ?? "", out _));
        }

        // 属性类型必须标准(JSON Schema 七类);Ollama 会把 schema 编译成语法树,
        // 非标准写法(如 "array of string")让带工具的请求直接 400。
        if (schemaOk)
        {
            foreach (var property in root.GetProperty("properties").EnumerateObject())
            {
                if (!property.Value.TryGetProperty("type", out var propertyType)
                    || propertyType.GetString() is not { } typeName
                    || !knownTypes.Contains(typeName))
                {
                    schemaOk = false;
                    break;
                }

                if (typeName == "array"
                    && (!property.Value.TryGetProperty("items", out var items)
                        || items.TryGetProperty("type", out var itemType) != true
                        || !knownTypes.Contains(itemType.GetString() ?? "")))
                {
                    schemaOk = false;
                    break;
                }
            }
        }
    }

    Expect(schemaOk, "schema 全部是 object、required ⊆ properties、类型标准且 array 带 items");
    Expect(specs.Where(s => s.Kind == AiToolKind.Read).All(s => !s.NeedsApproval),
        "只读工具一律直通");
    var high = specs.Where(s => s.Risk == AiToolRisk.High).Select(s => s.Def.Name).ToHashSet();
    Expect(high.SetEquals(["delete_photos", "delete_album", "remove_movie_from_library",
            "add_resource_source", "delete_resource_source",
            "add_radio_source", "remove_radio_source"]),
        $"高危 7 件集中在删除/外部端点(实际 {high.Count})");

    int Candidates(string mode) => specs.Count(s => AiPolicy.InCandidates(s, mode));
    Expect(Candidates("fast") == 33, $"快速档 33 件(实际 {Candidates("fast")})");
    Expect(Candidates("standard") == 53, $"标准档 53 件(实际 {Candidates("standard")})");
    Expect(Candidates("deep") == 85, "深度档全量 85 件");
    var fastNames = specs.Where(s => AiPolicy.InCandidates(s, "fast")).Select(s => s.Def.Name).ToHashSet();
    var standardNames = specs.Where(s => AiPolicy.InCandidates(s, "standard")).Select(s => s.Def.Name).ToHashSet();
    Expect(fastNames.IsSubsetOf(standardNames) && standardNames.IsSubsetOf(names.ToHashSet()),
        "候选集 fast ⊆ standard ⊆ deep");
    Expect(AiPolicy.MaxRounds("fast") == 12 && AiPolicy.MaxRounds("standard") == 24
        && AiPolicy.MaxRounds("deep") == 48, "轮数预算 12/24/48");

    Expect(new[] { "each", "highrisk", "auto" }.All(mode =>
        !AiPolicy.ShouldAsk(AiToolKind.Read, AiToolRisk.Normal, mode)), "只读任何审批档都直通");
    Expect(AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.Normal, "each")
        && AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.High, "each"), "逐项档写操作全问");
    Expect(!AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.Normal, "highrisk")
        && AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.High, "highrisk"), "仅高危档只问高危");
    Expect(!AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.Normal, "auto")
        && !AiPolicy.ShouldAsk(AiToolKind.Write, AiToolRisk.High, "auto"), "自动档全免(轨迹仍可见)");
    Expect(AiPolicy.NormalizeApprovalMode(null, legacyAutoApprove: true) == "auto",
        "旧免审批开关迁移为 auto");
    Expect(AiPolicy.NormalizeApprovalMode(null) == "each"
        && AiPolicy.NormalizeApprovalMode("HIGHRISK") == "highrisk"
        && AiPolicy.NormalizeApprovalMode("bogus") == "each", "审批档归一:未知回退逐项");

    // —— 只读派发:搜索命中文件名,统计口径正确 ——
    var found = await aiTools.DispatchAsync("search_photos", "{\"keyword\":\"海\"}");
    Expect(found.Contains("海1.png") && found.Contains("\"ok\":true"), "照片搜索命中文件名");
    var stats = await aiTools.DispatchAsync("get_stats", "{}");
    Expect(stats.Contains("\"photos\":2") && stats.Contains("\"channels\":2"), "统计计数正确(照片/频道)");
    var unknown = await aiTools.DispatchAsync("nope", "{}");
    Expect(unknown.Contains("未知工具"), "未知工具给错误回报");
    var badArgs = await aiTools.DispatchAsync("search_photos", "{broken");
    Expect(badArgs.Contains("不合法") || badArgs.Contains("非法") || badArgs.Contains("JSON"),
        "坏参数给错误回报");

    // —— 写操作派发真的落库(审批闸在 AiViewModel,这里验证执行本身) ——
    var assets = store.QueryPage(0, 10);
    var ids = assets.Select(a => a.Id).ToList();
    var imageId = assets.First(a => a.FileName == "文档截图.png").Id;
    await aiTools.DispatchAsync("favorite_photos", $"{{\"ids\":[\"{ids[0]}\"],\"favorite\":true}}");
    Expect(store.GetFavoriteStates([ids[0]])[ids[0]], "收藏工具写库生效");
    await aiTools.DispatchAsync("tag_photos", $"{{\"ids\":[\"{ids[0]}\"],\"keyword\":\"海边\"}}");
    Expect(store.GetKeywords(ids[0]).Contains("海边"), "关键词工具写库生效");
    await aiTools.DispatchAsync("delete_photos", $"{{\"ids\":[\"{imageId}\"]}}");
    Expect(store.CountVisibleAssets() == 2, "删除工具软删除生效");
    await aiTools.DispatchAsync("play_media", "{\"query\":\"样片\"}");
    Expect(played.Count == 1 && played[0].Contains("样片"), "播放工具回调外壳管线");
    var playMiss = await aiTools.DispatchAsync("play_media", "{\"query\":\"不存在的片\"}");
    Expect(playMiss.Contains("没找到"), "播放无命中给错误回报");
    await aiTools.DispatchAsync("add_to_album", $"{{\"album\":\"精选\",\"ids\":[\"{ids[0]}\"]}}");
    await aiTools.DispatchAsync("add_to_album", $"{{\"album\":\"精选\",\"ids\":[\"{ids[0]}\"]}}");
    Expect(store.GetAlbums().Single(a => a.Name == "精选").Count == 1, "加相簿工具去重生效");

    // —— 新处理器抽样:相簿闭环 / 智能相簿 / 关键词统计与移除 / 回收站恢复 ——
    await aiTools.DispatchAsync("create_album", "{\"name\":\"旅行\"}");
    await aiTools.DispatchAsync("rename_album", "{\"album\":\"旅行\",\"new_name\":\"行摄\"}");
    await aiTools.DispatchAsync("set_album_cover", $"{{\"album\":\"行摄\",\"asset_id\":\"{ids[0]}\"}}");
    var coverOk = store.GetAlbums().Single(a => a.Name == "行摄").CoverAssetId == ids[0];
    await aiTools.DispatchAsync("delete_album", "{\"album\":\"行摄\"}");
    Expect(coverOk && !store.GetAlbums().Any(a => a.Name == "行摄"), "相簿改名/封面/删除闭环");

    await aiTools.DispatchAsync("create_smart_album", "{\"name\":\"收藏夹\",\"favorite\":true}");
    var smartPreview = await aiTools.DispatchAsync("preview_smart_album", "{\"name\":\"收藏夹\"}");
    Expect(smartPreview.Contains(ids[0]), "智能相簿按收藏条件命中");
    await aiTools.DispatchAsync("delete_smart_album", "{\"name\":\"收藏夹\"}");
    Expect(store.GetSmartAlbums().All(a => a.Name != "收藏夹"), "智能相簿删除生效");

    var keywords = await aiTools.DispatchAsync("list_keywords", "{}");
    Expect(keywords.Contains("海边"), "关键词统计含刚打的标签");
    await aiTools.DispatchAsync("remove_keyword", $"{{\"ids\":[\"{ids[0]}\"],\"keyword\":\"海边\"}}");
    Expect(!store.GetKeywords(ids[0]).Contains("海边"), "关键词移除生效");

    await aiTools.DispatchAsync("delete_photos", $"{{\"ids\":[\"{ids[1]}\"]}}");
    var deletedPage = await aiTools.DispatchAsync("list_deleted", "{}");
    await aiTools.DispatchAsync("restore_photos", $"{{\"ids\":[\"{ids[1]}\"]}}");
    Expect(deletedPage.Contains(ids[1]) && store.CountVisibleAssets() == 2,
        "回收站列出并恢复(早前删的文档截图仍在站)");

    var shaMiss = await aiTools.DispatchAsync("find_by_sha256", "{\"sha\":\"beef\"}");
    Expect(shaMiss.Contains("\"exists\":false"), "SHA 查重无命中干净返回");
    var months = await aiTools.DispatchAsync("list_months", "{}");
    Expect(months.Contains("\"ok\":true"), "月份统计可派发");

    // —— 影院:详情/分集/移除 ——
    var detail = await aiTools.DispatchAsync("get_movie_detail", "{\"query\":\"样片\"}");
    Expect(detail.Contains("样片") && detail.Contains("\"ok\":true"), "影片详情命中本地行");
    var episodeMiss = await aiTools.DispatchAsync("play_episode", "{\"series\":\"样片\"}");
    Expect(episodeMiss.Contains("没找到"), "对影片(非剧集)播分集给错误回报");
    var removed = await aiTools.DispatchAsync("remove_movie_from_library", "{\"query\":\"样片\"}");
    Expect(removed.Contains("\"removed\":1") && cinemaDb.GetAll().Count == 0, "影片行移除生效(文件本体不动)");

    // —— 网络资源(零网络:书签走本地库,站点源增删) ——
    await aiTools.DispatchAsync("add_resource_source",
        "{\"name\":\"测试站\",\"api_url\":\"https://cms.invalid/api.php\"}");
    var sources = await aiTools.DispatchAsync("list_resource_sources", "{}");
    Expect(sources.Contains("测试站"), "站点源添加生效");
    await aiTools.DispatchAsync("bookmark_resource", "{\"vod_id\":7,\"name\":\"手填资源\"}");
    var bookmarks = await aiTools.DispatchAsync("list_bookmarks", "{}");
    var unbookmarked = await aiTools.DispatchAsync("remove_bookmark", "{\"vod_id\":7}");
    Expect(bookmarks.Contains("手填资源") && unbookmarked.Contains("\"removed\":true"),
        "稍后看书签加入与移除");
    await aiTools.DispatchAsync("delete_resource_source", "{\"source\":\"测试站\"}");
    Expect(resourceDb.GetSources().Count == 0, "站点源删除生效");

    // —— 电视:频道搜索/收藏/播放/EPG 骨架 ——
    var channels = await aiTools.DispatchAsync("search_channels", "{\"query\":\"CCTV\"}");
    Expect(channels.Contains("CCTV-1") && channels.Contains("央视"), "频道搜索命中台名与分组");
    await aiTools.DispatchAsync("favorite_channel", "{\"query\":\"CCTV-1\",\"favorite\":true}");
    var favChannels = await aiTools.DispatchAsync("list_favorite_channels", "{}");
    Expect(favChannels.Contains("CCTV-1"), "频道收藏生效");
    var beforePlay = played.Count;
    await aiTools.DispatchAsync("play_channel", "{\"query\":\"东方卫视\"}");
    Expect(played.Count == beforePlay + 1 && played[^1].Contains("http://g1/dongshi"),
        "频道播放回调且最近观看落库");
    var epg = await aiTools.DispatchAsync("get_epg_now", "{\"channel\":\"CCTV\"}");
    Expect(epg.Contains("\"ok\":true") && epg.Contains("CCTV-1"), "EPG 骨架可派发(无节目单时空档)");

    // —— 只读工具健壮性:全量空参派发,一律返回带 ok 字段的 JSON(不抛异常) ——
    var robust = true;
    foreach (var spec in specs.Where(s => s.Kind == AiToolKind.Read))
    {
        var answer = await aiTools.DispatchAsync(spec.Def.Name, "{}");
        if (!answer.Contains("\"ok\":"))
        {
            robust = false;
            Console.WriteLine($"  只读工具 {spec.Def.Name} 异常: {answer[..Math.Min(80, answer.Length)]}");
        }
    }

    Expect(robust, "只读工具空参派发全部安全返回");

    try
    {
        Directory.Delete(dir, recursive: true);
    }
    catch (IOException)
    {
        // 临时目录清理失败不作为检查失败。
    }

    static byte[] EncodePng(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(90, 140, 190));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

void RunLocalLlmChecks()
{
    // —— 清单解析:档位/模板映射/参数合并/默认档 ——
    var manifest = """
{
  "version": 1,
  "runtime": {"release": "v0.40.19", "bytes": 0, "urls": ["https://mirror.example/ollama.zip", "https://github.example/ollama.zip"]},
  "parameters": {"num_ctx": 32768, "temperature": 0.7},
  "defaultModel": "t-qwen3vl:4b",
  "models": [
    {"id": "t-qwen2.5:1.5b", "title": "Q2.5", "template": "chatml",
     "files": [{"file": "a.gguf", "bytes": 1117320736, "urls": ["https://m/a.gguf"]}]},
    {"id": "t-qwen3vl:4b", "title": "Q3VL", "template": "builtin", "parameters": {"num_ctx": 16384},
     "files": [{"file": "b.gguf", "bytes": 2497281664, "urls": ["https://m/b.gguf"]},
               {"file": "mm.gguf", "bytes": 836180256, "urls": ["https://m/mm.gguf"]}]}
  ]
}
""";
    var data = LocalLlmCatalog.Parse(manifest);
    Expect(data is not null && data.Options.Count == 2, "清单解析出两档");
    Expect(data!.Runtime.Urls.Count == 2 && data.Runtime.Release == "v0.40.19", "运行时双源");
    Expect(data.DefaultModelId == "t-qwen3vl:4b", "默认档取 defaultModel");
    var chatml = data.Options[0];
    var builtin = data.Options[1];
    Expect(!chatml.UsesBuiltinTemplate && builtin.UsesBuiltinTemplate, "模板映射:chatml 内置 / builtin 沿用 GGUF");
    Expect(builtin.SupportsVision && !chatml.SupportsVision, "双文件档算视觉档");
    Expect(builtin.Parameters["num_ctx"] == 16384 && builtin.Parameters["temperature"] == 0.7,
        "单模型覆盖全局参数,其余继承");
    Expect(chatml.Parameters["num_ctx"] == 32768, "未覆盖档用全局默认");

    // —— Modelfile:FROM/模板/PARAMETER,整数值不带小数点 ——
    var modelfileChatml = LocalLlmCatalog.BuildModelfile(chatml, ["/tmp/a.gguf"]);
    Expect(modelfileChatml.Contains("FROM \"/tmp/a.gguf\""), "FROM 指向 GGUF 原件");
    Expect(modelfileChatml.Contains("<|im_start|>system") && modelfileChatml.Contains("PARAMETER stop \"<|im_end|>\""),
        "ChatML 模板进 Modelfile");
    Expect(modelfileChatml.Contains("PARAMETER num_ctx 32768") && !modelfileChatml.Contains("PARAMETER num_ctx 32768.0"),
        "整数值参数不带小数点");
    var modelfileBuiltin = LocalLlmCatalog.BuildModelfile(builtin, ["/tmp/b.gguf", "/tmp/mm.gguf"]);
    Expect(modelfileBuiltin.Contains("FROM \"/tmp/b.gguf\"") && modelfileBuiltin.Contains("FROM \"/tmp/mm.gguf\""),
        "视觉档双 FROM(语言 + mmproj)");
    Expect(!modelfileBuiltin.Contains("TEMPLATE"), "builtin 档不写模板(沿用 GGUF 自带)");
    var rebuild = LocalLlmCatalog.BuildParameterModelfile(builtin);
    Expect(rebuild.StartsWith("FROM t-qwen3vl:4b") && rebuild.Contains("PARAMETER num_ctx 16384"),
        "参数重建模板 FROM 现有模型");

    // —— 参数匹配:/api/show 文本多空格容忍 ——
    Expect(LocalLlmCatalog.ParameterMatches("num_ctx              16384\ntemperature           0.7", "num_ctx", 16384),
        "参数匹配容忍多空格");
    Expect(!LocalLlmCatalog.ParameterMatches("num_ctx              4096", "num_ctx", 16384),
        "参数值不符判不匹配");

    // —— 文案工具 ——
    Expect(LocalLlmCatalog.ParameterText(32768) == "32768" && LocalLlmCatalog.ParameterText(0.7) == "0.7",
        "参数文本整数/小数");
    Expect(LocalLlmCatalog.BytesText(2_497_281_664) == "2.3 GB", "字节转 GB 文案");

    // —— 版本号提取 ——
    Expect(LocalLlmRuntime.ExtractVersion("ollama version is 0.40.19") == "v0.40.19", "版本号统一 v 前缀");
    Expect(LocalLlmRuntime.ExtractVersion("not-a-version") is null, "无版本返回 null");

    // —— 兜底与随包清单:缺文件也能拿到可用档位;内置兜底单档;仓库清单 5 档 ——
    var resilient = LocalLlmCatalog.Load(Path.Combine(Path.GetTempPath(),
        "cmusic-llm-missing-" + Guid.NewGuid().ToString("N") + ".json"));
    Expect(resilient.Options.Count >= 1 && resilient.DefaultModelId is not null,
        "清单缺失也能返回可用档位(随包或内置)");
    var fallback = LocalLlmCatalog.Fallback();
    Expect(fallback.Options.Count == 1 && fallback.DefaultModelId == fallback.Options[0].Id,
        "内置兜底单档可用");
    var bundled = LocalLlmCatalog.Load();
    Expect(bundled.Options.Count == 5 && bundled.DefaultModelId == "cmusic-qwen3vl:4b",
        "随包清单 5 档,默认 Qwen3-VL 4B");

    // —— zip 解压:正常条目落位;Zip Slip 条目必须被拒 ——
    var work = Path.Combine(Path.GetTempPath(), "cmusic-llm-zip-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(work, "src", "nested"));
    File.WriteAllText(Path.Combine(work, "src", "ollama.exe"), "bin");
    File.WriteAllText(Path.Combine(work, "src", "nested", "lib.dll"), "lib");
    var zipPath = Path.Combine(work, "rt.zip");
    ZipFile.CreateFromDirectory(Path.Combine(work, "src"), zipPath);
    var dest = Path.Combine(work, "runtime");
    LocalLlmRuntime.ExtractZip(zipPath, dest);
    Expect(File.Exists(Path.Combine(dest, "ollama.exe")) && File.Exists(Path.Combine(dest, "nested", "lib.dll")),
        "zip 解压保留目录结构");
    using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Update))
    {
        archive.CreateEntry("../../evil.txt");
    }

    try
    {
        LocalLlmRuntime.ExtractZip(zipPath, dest);
        Expect(false, "Zip Slip 条目应被拒绝");
    }
    catch (LocalizedOperationException)
    {
        Expect(true, "Zip Slip 条目被拒绝");
    }

    Console.WriteLine("  本地语言模型:清单/Modelfile/参数匹配/兜底/zip 防护 断言全过");
}

async Task RunMcpChecks()
{
    // —— 令牌:64 位 hex ——
    var token = McpTokenGenerator.Generate();
    Expect(token.Length == 64 && token.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'),
        "MCP 令牌为 64 字符 hex");
    Expect(McpTokenGenerator.Generate() != token, "令牌每次随机");

    // —— 客户端配置:HTTP 与 stdio 形态可解析、字段齐全 ——
    var httpConfig = McpClientConfigBuilder.BuildHttpConfig("http://127.0.0.1:17920/mcp/", "tok");
    using (var doc = System.Text.Json.JsonDocument.Parse(httpConfig))
    {
        var server = doc.RootElement.GetProperty("mcpServers").GetProperty("cmusic");
        Expect(server.GetProperty("url").GetString() == "http://127.0.0.1:17920/mcp/"
            && server.GetProperty("headers").GetProperty("Authorization").GetString() == "Bearer tok",
            "HTTP 客户端配置带 url 与 Bearer 头");
    }

    using (var doc = System.Text.Json.JsonDocument.Parse(
        McpClientConfigBuilder.BuildStdioConfig("http://127.0.0.1:17920/mcp/", "tok", @"C:\x\bridge.py")))
    {
        var server = doc.RootElement.GetProperty("mcpServers").GetProperty("cmusic");
        Expect(server.GetProperty("command").GetString() == "python"
            && server.GetProperty("args").EnumerateArray().Any(a => a.GetString() == @"C:\x\bridge.py")
            && server.GetProperty("env").GetProperty("CMUSIC_MCP_TOKEN").GetString() == "tok",
            "stdio 客户端配置带命令/参数/环境变量");
    }

    // —— 审计:内存环容量 + JSONL 落盘 ——
    var auditPath = Path.Combine(Path.GetTempPath(), $"cmusic-mcp-audit-{Guid.NewGuid():N}.jsonl");
    var audit = new McpOperationAuditService(auditPath);
    for (var i = 0; i < 103; i++)
    {
        audit.Record(new McpOperationRecord(DateTimeOffset.Now, $"tool_{i % 3}", $"目标{i}", "read",
            RequiresConfirmation: false, Confirmed: true, Succeeded: true));
    }

    Expect(audit.GetRecent().Count == 100, $"审计内存环封顶 100 条(实际 {audit.GetRecent().Count})");
    Expect(audit.GetRecent().First().Tool == "tool_0", "环淘汰最旧记录(记录 3 的工具名)");
    var auditLines = File.ReadAllLines(auditPath);
    Expect(auditLines.Length == 103, "审计 JSONL 全量落盘");
    using (var doc = System.Text.Json.JsonDocument.Parse(auditLines[^1]))
    {
        Expect(doc.RootElement.GetProperty("tool").GetString() == "tool_0", "审计 JSONL 可回读(末条 camelCase)");
    }

    // —— 目标摘要:取首个字符串参数(数组跳过),超长截断 ——
    var targetElement = System.Text.Json.JsonSerializer.SerializeToElement(
        new Dictionary<string, object?> { ["ids"] = new[] { "p1", "p2" }, ["note"] = "备注" });
    Expect(CMusicMcpToolDispatcher.DescribeTarget(targetElement) == "备注", "目标摘要取首个字符串参数");
    var longTarget = System.Text.Json.JsonSerializer.SerializeToElement(
        new Dictionary<string, object?> { ["text"] = new string('长', 200) });
    Expect(CMusicMcpToolDispatcher.DescribeTarget(longTarget).Length == 81
        && CMusicMcpToolDispatcher.DescribeTarget(longTarget).EndsWith("…"),
        "目标摘要超长截 80 字符加省略号");

    // —— 分发器:真库 + 真工具,确认门与审计闭环 ——
    var dir = Path.Combine(Path.GetTempPath(), "cmusic-mcp-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    var gallery = new GalleryDatabase(dir);
    var store = new MetadataStore(gallery);
    store.Initialize();
    File.WriteAllBytes(Path.Combine(dir, "a.png"), McpEncodePng(16, 12));
    new LibraryScanner().ScanAsync(dir, store).GetAwaiter().GetResult();
    var aiTools = new AiTools(store, dir, null, null, null, null, null);
    var dispatcherAudit = new McpOperationAuditService(
        Path.Combine(dir, "audit.jsonl"));

    // 图库未打开:管理工具可用,业务工具报错。
    var closedDispatcher = new CMusicMcpToolDispatcher(
        () => null, () => null, () => false, AllowAllConfirmationGate.Instance, dispatcherAudit);
    var closedCall = await closedDispatcher.CallToolAsync("cmusic_get_app_status", null);
    Expect(closedCall.IsError != true, "图库未开时状态工具可用");
    var closedBiz = await closedDispatcher.CallToolAsync("search_photos", null);
    var closedBizText = (closedBiz.Content[0] as TextContentBlock)?.Text ?? string.Empty;
    Expect(closedBiz.IsError == true && closedBizText.Contains("图库未打开"),
        "图库未开时业务工具明确报错");

    var openDispatcher = new CMusicMcpToolDispatcher(
        () => aiTools, () => dir, () => false, AllowAllConfirmationGate.Instance, dispatcherAudit);

    // 工具清单:77 件助手工具 + 2 件管理工具,schema 可解析。
    var toolList = openDispatcher.ListTools();
    Expect(toolList.Tools.Count == 87, $"工具清单 87 件(实际 {toolList.Tools.Count})");
    Expect(toolList.Tools.Any(t => t.Name == "search_photos")
        && toolList.Tools.Any(t => t.Name == "cmusic_get_operation_audit"),
        "清单含助手工具与管理工具");
    var listSchemaOk = toolList.Tools.All(t => t.InputSchema.ValueKind == JsonValueKind.Object);
    Expect(listSchemaOk, "清单 schema 全部为 object");

    // 管理工具直调。
    var statusCall = await openDispatcher.CallToolAsync("cmusic_get_app_status", null);
    using (var doc = System.Text.Json.JsonDocument.Parse((statusCall.Content[0] as TextContentBlock)!.Text))
    {
        Expect(doc.RootElement.GetProperty("app").GetString() == "cmusic"
            && doc.RootElement.GetProperty("libraryOpen").GetBoolean()
            && doc.RootElement.GetProperty("toolCount").GetInt32() == 87,
            "状态工具返回库与工具信息");
    }

    // 业务只读工具真跑一轮。
    var searchCall = await openDispatcher.CallToolAsync("search_photos",
        System.Text.Json.JsonSerializer.SerializeToElement(new { query = "", limit = 5 }));
    Expect(searchCall.IsError != true, "只读工具 search_photos 直通执行");

    // 未知工具与旧点分名归一。
    var unknown = await openDispatcher.CallToolAsync("no_such_tool", null);
    Expect(unknown.IsError == true, "未知工具报错不抛");
    var dotted = await openDispatcher.CallToolAsync("cmusic.get.app.status", null);
    Expect(dotted.IsError != true, "旧点分工具名归一后可调");

    // 写操作:确认开启 + 拒绝门 → 拒绝并审计;确认关闭 → 直通。
    var writeArgs = System.Text.Json.JsonSerializer.SerializeToElement(
        new Dictionary<string, object?> { ["name"] = "外部相簿" });
    var denyingDispatcher = new CMusicMcpToolDispatcher(
        () => aiTools, () => dir, () => true, DenyAllConfirmationGate.Instance, dispatcherAudit);
    var denied = await denyingDispatcher.CallToolAsync("create_album", writeArgs);
    Expect(denied.IsError == true, "拒绝门挡下写操作");
    var allowedWrite = await openDispatcher.CallToolAsync("create_album", writeArgs);
    Expect(allowedWrite.IsError != true, "确认关闭时写操作直通");

    // 审计闭环:拒绝与成功都有痕,确认标记正确。
    var recent = dispatcherAudit.GetRecent();
    var deniedRecord = recent.FirstOrDefault(r => r.Tool == "create_album" && !r.Succeeded);
    var allowedRecord = recent.FirstOrDefault(r => r.Tool == "create_album" && r.Succeeded);
    Expect(deniedRecord is { RequiresConfirmation: true, Confirmed: false }, "拒绝记录带未确认标记");
    Expect(allowedRecord is { RequiresConfirmation: true, Confirmed: true }, "放行记录带已确认标记");

    // —— 资源:状态资源可读,未知 URI 拒绝 ——
    var resources = await openDispatcher.ListResourcesAsync();
    Expect(resources.Resources.Any(r => r.Uri == "cmusic://library/status"), "资源清单含库状态");
    var resourceText = openDispatcher.ReadResource("cmusic://library/status");
    Expect(resourceText.Contents[0] is TextResourceContents { MimeType: "application/json" },
        "状态资源 JSON 形态");
    try
    {
        openDispatcher.ReadResource("cmusic://other");
        Expect(false, "未知资源应被拒绝");
    }
    catch (InvalidOperationException)
    {
        Expect(true, "未知资源被拒绝");
    }

    // —— 主机端到端:真 Kestrel + 真 SDK Streamable HTTP ——
    var port = FreePort();
    var hostConfig = new McpServerConfig(true, "127.0.0.1", port, "cmusic_mcp_test_token_0123456789abcdef", true);
    var host = new CMusicMcpServerHost(() => hostConfig, openDispatcher);
    await host.ApplySettingsAsync();
    Expect(host.IsRunning && host.StatusText.Contains($":{port}"), $"服务运行并监听 {port}");

    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}/") };
    var (initStatus, initBody, session) = await McpPostAsync(http, hostConfig.Token!, "initialize", new Dictionary<string, object?>
    {
        ["protocolVersion"] = "2024-11-05",
        ["capabilities"] = new Dictionary<string, object?>(),
        ["clientInfo"] = new Dictionary<string, object?> { ["name"] = "Checks", ["version"] = "1.0" },
    });
    Expect(initStatus == 200 && session is { Length: > 0 }, "initialize 握手成功并分配会话");
    Expect(initBody.Contains("cmusic") && initBody.Contains("serverInfo"), "握手回 serverInfo.name=cmusic");

    var (listStatus, listBody, _) = await McpPostAsync(http, hostConfig.Token!, "tools/list", null, session);
    using (var doc = System.Text.Json.JsonDocument.Parse(ExtractSseJson(listBody)))
    {
        var tools = doc.RootElement.GetProperty("result").GetProperty("tools");
        Expect(listStatus == 200 && tools.EnumerateArray().Count() == 87, "tools/list 全量 87 件");
    }

    var (callStatus, callBody, _) = await McpPostAsync(http, hostConfig.Token!, "tools/call", new Dictionary<string, object?>
    {
        ["name"] = "cmusic_get_app_status",
        ["arguments"] = new Dictionary<string, object?>(),
    }, session);
    using (var doc = System.Text.Json.JsonDocument.Parse(ExtractSseJson(callBody)))
    {
        Expect(callStatus == 200
            && !doc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean()
            && doc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text")
                .GetString()!.Contains("cmusic"),
            "tools/call 往返带出状态 JSON");
    }

    var (resListStatus, resListBody, _) = await McpPostAsync(http, hostConfig.Token!, "resources/list", null, session);
    Expect(resListStatus == 200 && resListBody.Contains("cmusic://library/status"), "resources/list 含库状态");

    var (resReadStatus, resReadBody, _) = await McpPostAsync(http, hostConfig.Token!, "resources/read",
        new Dictionary<string, object?> { ["uri"] = "cmusic://library/status" }, session);
    Expect(resReadStatus == 200 && resReadBody.Contains("libraryOpen"), "resources/read 回库状态 JSON");

    // 鉴权:错令牌 401;规范要求的缺双 Accept 头 406。
    var (badStatus, _, _) = await McpPostAsync(http, "wrong_token_000000000000", "tools/list", null, session);
    Expect(badStatus == 401, "错令牌 401");
    var noAccept = new HttpRequestMessage(HttpMethod.Post, "/mcp/")
    {
        Content = new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"X","version":"1"}}}""",
            Encoding.UTF8, "application/json"),
    };
    noAccept.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", hostConfig.Token);
    var noAcceptResponse = await http.SendAsync(noAccept);
    Expect((int)noAcceptResponse.StatusCode == 406, "缺双 Accept 头 406");

    await host.StopAsync();
    Expect(!host.IsRunning, "停用后服务不再监听");

    var disabledHost = new CMusicMcpServerHost(
        () => new McpServerConfig(false, "127.0.0.1", FreePort(), "tok_tok_tok_tok_tok_tok_tok", true),
        openDispatcher);
    await disabledHost.ApplySettingsAsync();
    Expect(disabledHost.State == McpServerState.Stopped, "开关关闭保持已停止");

    Console.WriteLine("  MCP 服务:配置/审计/分发/确认门/主机端到端 断言全过");
}

/// <summary>找一个空闲回环端口(绑定后释放,存在极小竞态,测试场景足够)。</summary>
static int FreePort()
{
    var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
    listener.Start();
    try
    {
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }
    finally
    {
        listener.Stop();
    }
}

/// <summary>造一张最小 PNG(纯色),供扫描器识别为图片资产。</summary>
static byte[] McpEncodePng(int width, int height)
{
    using var bitmap = new SkiaSharp.SKBitmap(width, height);
    bitmap.Erase(SkiaSharp.SKColors.CornflowerBlue);
    using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 80);
    return data.ToArray();
}

/// <summary>POST 一条 JSON-RPC;带双 Accept 头与可选令牌/会话,回状态码、正文与会话 id。</summary>
static async Task<(int Status, string Body, string? Session)> McpPostAsync(
    HttpClient http, string token, string method, Dictionary<string, object?>? parameters, string? session = null)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp/");
    request.Headers.TryAddWithoutValidation("Accept", "application/json");
    request.Headers.TryAddWithoutValidation("Accept", "text/event-stream");
    request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    if (session is not null)
    {
        request.Headers.TryAddWithoutValidation("Mcp-Session-Id", session);
    }

    var payload = new Dictionary<string, object?>
    {
        ["jsonrpc"] = "2.0",
        ["id"] = Guid.NewGuid().ToString("N"),
        ["method"] = method,
    };
    if (parameters is not null)
    {
        payload["params"] = parameters;
    }

    request.Content = new StringContent(
        System.Text.Json.JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
    using var response = await http.SendAsync(request);
    var body = await response.Content.ReadAsStringAsync();
    return ((int)response.StatusCode, body, response.Headers.TryGetValues("Mcp-Session-Id", out var values)
        ? values.FirstOrDefault()
        : null);
}

/// <summary>Streamable HTTP 以 SSE 帧回包时提取 data 行 JSON;纯 JSON 原样返回。</summary>
static string ExtractSseJson(string body)
{
    foreach (var line in body.Split('\n'))
    {
        var trimmed = line.TrimEnd('\r');
        if (trimmed.StartsWith("data:", StringComparison.Ordinal))
        {
            return trimmed["data:".Length..].Trim();
        }
    }

    return body;
}
