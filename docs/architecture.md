# 工程划分与可拆性宪章

卡带(CMusic)单产品仓。本仓原为三产品同仓(相纸/包场/卡带共养一套平台),2026-12 按下文拆分手册独立成仓:共享五层随本仓分发,三仓互不引用。本文仍是工程边界的**契约**:
哪些层允许依赖什么、产品接缝在哪里、什么行为算越界(Checks 自动断言,越界即红)。

## 分层与依赖矩阵

```
产品薄壳   CMusic.App                                 (product.json + 入口类,零业务逻辑)
功能层     CMusic.Modules.Music                        (音乐领域功能)
共享UI层   CMusic.Shell                                 (壳架/AI助手/本地模型/MCP/播放器窗口/i18n引导)
平台服务   CMusic.Infrastructure                        (AI工具目录/各库Database/扫描/备份/硬件探测;含全部产品的领域服务,运行时按产品过滤)
解析层     CMusic.Content                               (M3U/CMS/网页目录/字幕等外部格式解析)
媒体内核   CMusic.Playback                              (libvlc/ffmpeg 封装,唯一允许碰内核的层)
领域层     CMusic.Core                                  (成像/匹配/媒体记录,纯计算零依赖)
测试       CMusic.Architecture.Tests / CMusic.Checks / CMusic.Snaps   (集成点,允许引用一切;Architecture.Tests 是标准 xunit,只读仓库文件)
```

依赖只准向下,**矩阵以 `tests/CMusic.Architecture.Tests/Dependencies/DependencyMatrixTests.cs` 为唯一事实源**(标准 xunit 用例,`dotnet test` 的一部分,越界即红):

- Core:无项目引用;禁 Avalonia / TKCode.Arc / LibVLCSharp 任何包
- Playback:→ Core;允许 LibVLCSharp(媒体内核边界)
- Content:→ Core, Playback;禁 UI 包
- Infrastructure:→ Core, Playback, Content;禁 UI 包
- Shell:→ 四个共享层;**永不**引用任何 Module
- Modules.*:→ 共享五层;**模块互引零容忍**(横向协作只经 Shell)
- 宿主:→ Shell + **仅自家** Module

额外红线:`Core/Content/Infrastructure/Shell` 的 .cs/.axaml 源码(注释除外)不得出现
`CMusic` 字样——产品身份只经 `ShellProduct` 配置对象进入共享层。

## 模块内部分层(以 CMusic.Modules.Music 为样板)

模块内部再按 DDD 四层分目录,命名空间跟目录走,一类型一文件:

```
Domain/          子域端口 + 值对象 + 领域事件 + 领域服务(ITrackLibrary / IPlaylistRepository / IStationDirectory / 站点墙取数 StationWall / 在线搜歌 IOnlineSongSearch 与值对象 OnlineSong / 音源词汇 MusicSourceKinds、源地址合法性 MusicSourceAddress 与失败契约 MusicSourceException / 播放顺序 PlaySequence / 播放设置 IPlaybackSettingsStore …,纯 C#)
Application/     用例(收藏用例、搜歌用例 MusicSearch:本地命中 + 范围内各源并发检索,单源超时按失败计),只依赖 Domain
Infrastructure/  端口的适配器(SQLite 持久化 / TagLib 重扫 / HTTP 探测 / 音源 Provider 与配置 MusicSourceConfig / 搜歌源检索 OnlineSongSearch),只依赖 Domain
ViewModels/      展示层:页面 VM(各自实现 IMusicPage 策略)+ 行/卡片 + 事件 + 契约 + 组合根;外壳只做编排,派生状态单成类(面包屑 / 播放页占位 = ShellContentState);播放中心只编排,会话宿主 / 打开条目 / 封面 / 桌面歌词 / 当前曲目收藏各自成类;搜歌页只管状态与编排,来源芯片 / 历史芯片 / 推荐歌手芯片 / 结果行装配 / AI 点歌数据面各自成类;电台页同理,浏览范围(选源 + 分组过滤,连同两行芯片)= RadioScope;设置页(ViewModels/Settings)只做编排,每张设置卡一个小类(Cards/),「键面显示当前档、点一下换下一档」的单键循环是通用件 CyclingOption<T>(自己不存状态,读写经委托落到真正的持有者——播放中心 / 外壳,与播放条、标题栏月亮钮天然同源);「添加音源」的表单状态与输入校验单成 SourceAddForm(入库 / 拉取交源清单 MusicSourceListViewModel;「什么算合法源地址」是领域规则 MusicSourceAddress,只判一处);
「AI 助理」卡(AiCard)的三颗循环键点一下即生效、即落盘(状态在外壳 VM 上),它的「接口配置」是 AiConfigForm(打开抄草稿,保存才写回外壳并落盘,取消即丢)
```

toast 宿主(`ViewModels/Toast/`:`MusicToastViewModel` 只管「亮一句、到点收起、新来的顶掉旧的」,什么时候收由外面给的时钟决定,产品给 `MusicToastClock`、单测给假件):
原型 `toast()` 同时写侧栏状态行,所以外壳订阅总线上的 `MusicStatusEvent`(每条都写状态行)与 `MusicToastEvent`(要提醒的才弹,`notify`);页面只管发事件,不知道有没有人在弹。
AI 的播放反馈也从这里走:起播弹「正在播放:…」,结果卡上的播放请求被拒绝弹「已拒绝播放请求」(共享层经 `AiAssistantOptions.ResultActionResolved` 把「拍了板」告诉产品)。

外壳版式跟窗口宽度走(原型三档媒体查询:>1050 宽 / ≤1050 中 / ≤700 窄):`ViewModels/Shell/ShellLayoutState` 只算数——档位、侧栏列宽、主区留白、顶栏搜索框宽、AI 浮窗几何;
产品壳视图把窗口客户区尺寸喂进来(`SizeChanged`),视图按它的属性绑。窄档侧栏收起、那一列归零(内层 Grid 的 Auto 列,没有跨列元素压着),底部出五 Tab 条
(`ViewModels/Shell/TabBar/`:结构在 `MusicMobileTabs`,点亮在 `MusicTabBarViewModel`,点了走外壳给的路由;原型高亮是「视图键精确相等」,最近播放 / 收藏 / 歌单 / 详情 / 播放中心页没有一枚亮着)。
侧栏高亮与底部 Tab 是同一条规则(`MusicSidebarItems.CurrentAction`):停在音乐馆亮「音乐馆」,曲库页亮「本地曲库」——壳层「行 = 当前模块」的点亮只对模块级行生效,页面级行由卡带自己落。
手机 / 平板(`AppDialogs.IsMobile`)不看宽度恒按窄档。
常驻播放条吃同样的档位(`MiniPlayerBar` 的 `Medium` / `Narrow` 两根输入,产品壳把版式状态绑上来,测试直接驱动):中档收起工具区、窄档两行(控制排 + 进度整行落第二行、封面 38、控制排间距 16)——三档的行列分配全在样式里(附加属性 `Grid.Row` / `Grid.ColumnSpan` 也由样式落,内联值会压住样式,槽位不要写内联列号)。

共享层的设置分区(`CMusic.Shell/Views/Settings/`):外观 / AI 助理 / 本地语言模型 / MCP 各自成视图,`SettingsCoreView` 只是按序摆开四块的组合体;
产品设置页需要自带卡片版式时,单独嵌某几块并关掉分区外壳(附加属性 `SettingsChrome.ShowChrome="False"`),不要复制分区内容。

AI 服务预设目录在共享层 `CMusic.Infrastructure/Intelligence/Presets/`(`AiServicePreset` / `AiServicePresets`:各家的接口地址与模型名只写这一份,
共享层的 AI 分区与卡带设置页的 `AiCard` 都从它取;「当前是哪家预设」按接口地址反查,查不到即「自定义」)。

卡带设置页的网格是自写的 `Views/Settings/Controls/SettingsGrid`(原型 CSS Grid:每行按该行最高的卡取高、卡在格里撑满、不可见的卡不占格);
不要换回 `UniformGrid`——它的格子尺寸取全部子项的最大值,一张高卡会把每一行都撑到一样高。

卡带的 AI 浮窗(原型 `.ai-panel`:标题栏 AI 按钮 / 侧栏「AI 助理」入口开合,贴右浮在播放条之上)是模块自己的视图 `CMusic.Modules.Music/Views/Ai/MusicAiDockView`,
只换一张皮,不复制助手的会话逻辑——对话循环、审批闸门、`ask_user` 暂停、轨迹折叠全在共享层 `CMusic.Shell/ViewModels/Ai/AiViewModel`。
共享层不认识 `play_music`,也不该认识,所以留了两处接缝、由模块注入(`AiAssistantOptions`):
- `LlmClient` / 欢迎语:宿主把设置里的接口配置递进来,模块把产品自己的欢迎语递进来;欢迎建议键是 `product.json` 的 `welcomeCases`(与原型四枚建议键一致),发出去就是一条用户消息。
- `IAiToolPresenter`(`Ai/Presenting/`):模块用自己的话解释一次工具调用(「播放《…》」「搜索「…」」),审批卡与工具行显示的是这句话而不是裸参数 JSON;
  卡带的实现是 `CMusic.Modules.Music/ViewModels/Ai/Presenting/MusicAiToolPresenter`。
审批卡的「批准 / 拒绝」按钮是否出现看 `IsAwaitingApproval`(卡片未结案),不是看卡片上写没写「待批准」——写状态文案与结案是两件事。
挂起的审批批是 `Ai/Cards/AiPendingApproval`(调用 + 对话流里那张卡 + 「是不是用户从结果卡上点出来的」),`AiViewModel` 只持有一个这样的对象。

结果卡(原型 `.ai-result`):只读工具的返回不只喂给模型,也讲成回复气泡里的结构化行。第二个接缝 `IAiResultPresenter`(`Ai/Presenting/`)把返回 JSON 讲成一张卡
(`Ai/Cards/AiResultCard`:若干行,每行标题 / 小字 / 图标位 / 可选动作);卡带的实现 `MusicAiResultPresenter`:搜到的 / 收藏的曲目一行一首带「播放」键、曲库统计一行概览,
专辑 / 歌手 / 歌单 / 电台站点一行一条不带动作。`AiTurnTrace` 攒一轮的轨迹与结果卡,交给这一轮的最终回复(中间的工具行收进轨迹;批准后才执行的调用同样记在轨迹里,不因为循环续跑而丢)。
行上的动作是一次**用户点出来的**工具调用请求(`AiResultAction`:工具名 + 参数),走与模型发起的调用同一道审批闸门:该问就出审批卡,免审直接做;
它不是模型的回合——结果不回喂模型、不续跑循环。卡带的 `play_music` 为此认 `file`(精确一首)与 `queue`(同一次返回里的整列,从 file 起播)。
`AiViewModel` 只留编排(对话循环、审批、ask_user 暂停);三块不带界面状态的逻辑各自成类、可直接单测:`Ai/Input/AiInputHistory`(输入历史翻查:翻到哪一句由它定)、
`Ai/Input/AiActionChoices`(从回复正文抽行动候选)、`Ai/Prompting/AiPromptBuilder`(系统提示词拼装:角色提示词 → 身份 → 能力边界 → 工具规则)。
浮窗头部小字显示「当前来源 + 模型」(`AiViewModel.SourceHeadline`,Shell 自家资源;开浮窗与每轮对话开头刷新)。

播放与队列(音乐模块):常驻播放条吃 `MiniPlayerBar` 的 `Medium`/`Narrow` 两根输入(中档收工具区,窄档两行);播放页吃 `MusicTiers.IsPlayerCompact`
(≤950 单列,断点独立于三档位);曲目行窄列见曲目行一节。队列管理:清空(保留正在播放)与行内 ↑/↓ 移动(`NowPlayingViewModel.MoveAt`,越界按队首尾钳制,
游标与随机序列随移——原型拖动排序的按钮等价);键盘 ←/→ 跳 5 秒(`PlayerViewModel.NudgeSeek`,与拖动同一 seeking 闸门)、↑/↓ 音量 ±5(播放页展开时接管)。
浮窗的回复气泡贴着内容宽度(原型 `.bubble` 的 max-width 语义):Arc Markdown 量出来永远是可用宽度,靠 `Views/Ai/HugMarkdown` 在 `DocumentReady` 之后把宽度收到正文的自然宽度
(不要用 `LayoutUpdated` 触发:它只在点击 / 滚动引发排版时才轮到,回调里改布局会让随后的点击落在过期坐标上)。
界面自动化在 `CMusic.Modules.Music.UiTests/Ai/`:`ScriptedLlmHandler`(TestSupport 里应答脚本化的假 LLM)把对话时序钉死,在真实的 `ProductShellView` 上点建议键 / 回车发送 / 批准 / 拒绝 / 问一句的选项键。

菜单一律走 Arc 菜单——三个产品都只挂 Arc 主题,Avalonia 原生 `ContextMenu` / `MenuItem` 没有控件模板,开了也画不出来:
挂在目标上用附加属性 `arc:ContextMenu.Menu` + `arc:MenuSurface`(右键、菜单键都在指针处开;行控件 `MusicTrackRow` 即此);
菜单内容是行 VM 的菜单模型(`ViewModels/Rows/Menu/`:`TrackMenuEntry` = 动作 / 分隔线 / 分组小标题,拼装走 `TrackMenu`,每次打开现装),
行控件 `MusicTrackRow` 只认 `IMusicTrackRowModel`(曲库行与搜歌结果行各实现一份,共用一份版式、一套样式、同一张菜单——别再另写行模板),
视图用 `TrackMenuRowsConverter` 把它投影成 Arc 菜单行(Arc 菜单面对现成的 `MenuEntry` 原样使用,数据项只会变成没有命令的行头);
要「先问一句」的动作(如 ＋ 新歌单)不绑命令,由行控件在 `ItemClicked` 里先弹输入框。
代码里临时拼的菜单走共享层 `CMusic.Shell/Views/ArcMenu.cs`(壳层侧栏的「删除源」右键菜单即此;机制由卡带的 `ArcMenuUiTests` 无头背书)。
别再 `new Avalonia.Controls.ContextMenu()`。

- 依赖只朝一个方向:ViewModels → Application → Domain;Infrastructure 实现领域的端口。库曲目 → 队列条目这类映射属于展示层(`MusicQueueItems`),领域值对象不返回展示层类型
- 页面之间、页面与宿主之间只经进程内事件总线(CodeWF.Toolkit.EventBus)协作;订阅一律经 `EventBusSubscriptions` 登记、Dispose 解除
- 对象图由组合根 `MusicModuleServices` 建(Microsoft.Extensions.DependencyInjection,`ValidateOnBuild`),宿主注入 `IEventBus`,换库整棵销毁
- 以上三条规矩由 `CMusic.Modules.Music.Tests/Architecture/MusicModuleArchitectureTests` 机器守门(标准 xunit,随 `dotnet test` 跑,随 CMusic.slnx 单跑也行),越界即红:分层方向(Domain / Application 不得引用模块的 Infrastructure 与 ViewModels,Infrastructure 不得引用 ViewModels)、一类型一文件、命名空间跟目录走

仓库级的守门在 `tests/CMusic.Architecture.Tests`(同样只读仓库文件、不引用产品工程):工程依赖矩阵、算法/平台层不引 UI 包、共享层不出现产品名、解决方案组织(全仓库解决方案 `CMusic.slnx` 不漏工程;`CMusic.slnx` 单产品解决方案正好是自家的引用闭包 + 相关测试,期望集从各 csproj 的 ProjectReference 现算)。

测试工程(与源码同目录,一工程一 *.Tests):

```
CMusic.Modules.Music.Tests       单元测试(领域端口适配器 / 用例 / 总线协作 / 页面 VM;夹具在 TestSupport)
CMusic.Modules.Music.TestSupport 测试夹具(临时库 + 假播放会话 + 组合根建的完整对象图),单测与界面自动化共用
CMusic.Modules.Music.UiTests     界面自动化:无头 Avalonia 渲染真实主区(内容顶栏 + 页面区 + 播放页 + 播放条,MusicTestShell),鼠标/键盘走真实输入管线后断言 VM 状态
```

## 产品接缝点(拆分时的切割线)

所有"因产品而异"的东西都必须落在以下接缝,禁止在共享层写产品分支:

| 接缝 | 载体 |
|---|---|
| 产品身份 | `brand/<id>/product.json`(中文名/slogan/主题色/默认外观/模块集/MCP 端口/向导标签),`ShellProductFileLoader` 加载,用户数据目录可覆盖 |
| 主题 | `ShellProgram.ConfigureApp(builder, accentHex, productId, preset, appearance)`:共享层缺省拾光预设与浅色,产品宿主传自家预设与默认外观(卡带 `CMusicThemePreset` = 原型 `design/CMusic.html` 的 CSS 变量,深浅各一套);`CMusic.App.Tests` 的原型契约测试逐项比对令牌与品牌画刷,原型改了这里没跟即红 |
| 外观偏好 | `AppSettings.Appearance`(light / dark,空 = 产品默认外观);`AppearancePreference` 启动套到 Arc 主题、切换即落盘、主题在别处被改(设置页切换钮)也回写——下次启动还是用户选的那套 |
| 设置文件 | `settings.<id>.json`(旧 settings.json 首启回落迁移) |
| MCP 端口/审计 | 17920,审计文件随产品 |
| AI 工具面 | `AiToolSpec.Module` 登记 + 宿主 `ProductToolModules()` 声明边界,助手候选与 MCP ListTools 按此过滤 |
| 模块开关 | `ShellProduct.AlwaysModules / OptionalModules` + `AppSettings.EnabledModules` |
| 数据库门控 | `LibrarySession` 按产品建库(只跳过创建,绝不删已有库) |
| i18n | 双库各自 `Localization/ + I18n/`(Shell 与 Music),宿主输出按 `I18n/<项目名>/` 子目录防覆盖 |
| 品牌/图标 | `brand/<id>/`(logo.svg/png/ico 由 tools/make-product-icons 生成) |

## 模块键注册表

`gallery` `tv` `cinema` `resources` `netcinema` `ai` `music`——模块键是**数据**不是逻辑:
导航项、模块开关、AI 工具面、数据库门控都以字符串键对齐;新增模块先在此注册,
再加进 `AppSettings.AllModules` 默认集,禁止在共享层按模块键写 if/switch 业务分支
(键路由表除外,如 `SetEnableOf`)。

## 拆分手册(2026-12 已按此拆分)

**触发器**:产品要独立运营(issue 区/发布节奏分家)/ 外部协作者只参与单一产品 /
某产品需要独占重依赖 / 共享层冻结且产品间速度分化。

**实际执行(2026-12-08)**:
1. 整仓复制到各产品仓(不带 git 历史),各自删除别家产品工程、模块、品牌与文档
2. 共享五层原样保留在各仓(不做领域瘦身,运行时按产品过滤),三仓互不引用、各自演进
3. `tests/CMusic.Architecture.Tests` 各仓自留一份,矩阵/纯净度/解决方案组织按本仓工程集裁剪
4. 接缝点全部外置为数据(product.json/设置文件/工具面声明),没有藏在代码里的产品分支要理
