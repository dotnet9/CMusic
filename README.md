# 卡带 CMusic

中文名「卡带」:像一盘老卡带,把自己的歌收在自己手里;slogan——**「自己的歌,自己收着」**。品牌标识见 `brand/cmusic/`(白「C」取景弧家族,中心为声波,珊瑚绯 #E85570,由 `tools/make-product-icons` 生成)。

本地优先的音乐库:本地曲库(TagLib 标签扫描/专辑歌手归组/播放队列/均衡器/LRC 歌词/播放统计/歌单导出)、电台 M3U 源容器、AI 助手与 MCP 服务。C# + Avalonia + TKCode.Arc(视觉复刻拾光 CMusic 2.0),目标桌面(Windows / Linux / macOS)与移动端(Android / iOS)。

> 本仓原为「晰览 CMusic」三产品仓库(相纸 CMusicer / 包场 CVideo / 卡带 CMusic)中的卡带,现已独立成仓:共享层(Core / Playback / Content / Infrastructure / Shell)随本仓分发,三个仓库互不引用、各自演进。名字/标题/slogan/配色/模块/端口/推荐模型的唯一权威源是 `brand/cmusic/product.json`(运行时 `ShellProductFileLoader` 加载,用户目录 `product.cmusic.json` 可覆盖);Android/iOS 桌面名由 `tools/sync-product-manifests.ps1` 从 product.json 盖章,勿手改。数据目录 `%LOCALAPPDATA%\CMusic`(设置文件 `settings.cmusic.json`),MCP 端口 17920,AI 工具面 = 音乐 17 件。

## 分层

| 项目 | 职责 |
| --- | --- |
| `CMusic.Core` | 纯算法:网格布局、缩略图档位、感知哈希;不依赖 UI |
| `CMusic.Playback` | 播放内核:引擎抽象(libvlc / Arc 系统内核)、ffmpeg 管道、字幕解析;不依赖 UI |
| `CMusic.Content` | 内容契约:源 → 内容 → 播放目标、搜索、任务接口 |
| `CMusic.Infrastructure` | 音乐 SQLite、AI 工具目录、MCP 调度、平台文件监听(含全部产品的领域服务,运行时按产品过滤) |
| `CMusic.Shell` | 共享壳层:数据驱动侧栏、播放窗、AI 面板、设置核心、主题 |
| `CMusic.Modules.Music` | 功能层:音乐模块视图 + 产品外壳 VM |
| `CMusic.App` | 产品薄壳宿主(桌面 WinExe;Android/iOS 按开关多目标) |
| `CMusic.Checks / CMusic.Snaps` | 逻辑断言自测 / 无头界面快照 |

> 工程边界契约(依赖矩阵/产品接缝)见 [docs/architecture.md](docs/architecture.md);`tests/CMusic.Architecture.Tests`(标准 xunit,`dotnet test` 的一部分)每次都验证矩阵、共享层纯净度与解决方案组织,越界引用直接红。

## 构建

需要 .NET 11 SDK。

```sh
dotnet build CMusic.slnx                          # 构建全部(桌面)
dotnet test CMusic.slnx                           # 标准单元测试(xunit.v3;可按工程 / 类 / 用例筛)
dotnet run --project src/CMusic.App              # 启动卡带
dotnet run --project tests/CMusic.Checks          # 逻辑自检
dotnet run --project tests/CMusic.Snaps           # 界面快照
pwsh build.ps1                                   # 打包(-FetchFfmpeg 先补 ffmpeg)
pwsh scripts/package-CMusic-windows.ps1          # Windows 安装包(Inno Setup)+ 便携 zip
```

全仓库视图是 `CMusic.slnx`(含跨工程守门工具 Checks / Snaps);单独开发卡带打开 `CMusic.slnx`,只装这一个产品用得到的工程。解决方案的工程清单由 `tests/CMusic.Architecture.Tests` 按引用闭包守着:新增工程漏归直接红。

### 移动端

单工程多目标:桌面批(`net11.0`)与移动批(`net11.0-android` / `net11.0-ios`)按构建开关切换,窗口展示统一走 `AppDialogs`,移动端单视图生命周期挂 `ProductShellView`。

```sh
dotnet workload install android                  # 首次:Android 工作负载
dotnet build src/CMusic.App -p:CMUSIC_MOBILE=true -f net11.0-android   # Windows 可构建
dotnet workload install ios                      # iOS 工作负载(Windows 仅编译,打包须 macOS)
```

移动端现状:壳层与音乐模块 UI 可起,MCP 服务端在移动端为同签名 stub(桌面提供完整 MCP);播放内核(libvlc 原生包、Arc.Video)、ffmpeg 管线尚未进移动批——相关入口运行时降级提示。

## 路线

共享基座(原三产品共同沉淀,随本仓保留):

- [x] M0 骨架:分层 / Arc 主题(视觉复刻拾光 CMusic 2.0)
- [x] M2 播放内核:libvlc 引擎、ffmpeg 探针与直连判定、外挂字幕(srt/vtt/ass/ssa)
- [x] M8 壳层:欢迎页 + 建库向导(模块可插拔)、设置页、播放器进度条/倍速/音轨/画面比例
- [x] M14 AI 助手:OpenAI 兼容协议(DeepSeek/Kimi/GLM/Ollama 预设)、写操作审批、执行轨迹全量可见
- [x] M26 Arc 直读内核(双后端决策链):系统内核(Windows=Media Foundation / macOS=AVFoundation / Linux=GStreamer)+ libvlc,PlaybackRouter 选路,起播早期失败自动换 libvlc 重开
- [x] M28 播放器深水区:音量滑杆+静音、外挂字幕多轨选择、画中画、进度条悬停缩略图
- [x] M29 跨端与清单互导:ShellView 桌面/移动共用,单工程多目标出 Android APK / iOS 编译
- [x] M30 AI 助手效果界面:Arc Markdown 富文本、执行轨迹折叠卡、跟进建议 chips、重新生成
- [x] M37 AI 工作台:模块开关=AI 能力边界(候选集收窄+提示词只列已开启模块+越界拒绝);ask_user 追问工具;角色提示词
- [x] M37.5 本地模型按硬件智能推荐:GPU 探测 + LocalLlmAdvisor 判定 + 档位徽标(卡带推荐 Qwen2.5 1.5B)
- [x] M39c 单元测试工程体系:xunit.v3 每工程一个 *.Tests,slnx 归组,架构守门测试

卡带专属:

- [x] M35 卡带首版:TagLibSharp 标签扫描/专辑歌手归组/播放队列/电台 M3U 源容器(iptv-org 音乐台内置源);MCP 按产品划分工具面;数据目录共享零迁移,设置按产品分文件
- [x] M46 歌词(LRC 旁挂/内嵌):LrcParser 纯逻辑 + LyricsLookup(同目录 .lrc 优先 → TagLib 内嵌 USLT/LYRICS/©lyr);播放器右侧歌词面板逐行高亮、当前行自动滚动
- [x] M47 播放统计与歌单导出:play_count/last_played、「最常听」分类、「⬇ 导出歌单」M3U(M3UWriter 纯逻辑)
- [x] M52 均衡器:LibVLCSharp Equalizer 预置循环,播放器「音效」按钮(libvlc 会话专属)
- [x] M90–M98 原型定稿与音乐馆深水区:draft 原型(design/)+ 缺陷修复包 + 音乐馆首页(统计卡/整库随机播放/快速进入/精选/最近在听)+ 电台源芯片(移动端选源闭环)+ 播放收藏键 + 播放页「问问 AI」+ AI 音乐工具 10→17 件 + 键盘控制(空格/媒体键)+ 曲库目录监听自动重扫 + 播放页音效(EQ)入口
