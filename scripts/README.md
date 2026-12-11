# CMusic release scripts

本目录存放 CMusic / CMusic 的发布、安装包与压缩包制作脚本。发布脚本按产品命名，平台打包脚本按 RID / 平台拆分；不要把 Vex 的产品名、项目路径或专属安装行为直接复制过来。

## CMusic · Windows x64

| 脚本 | 用途 | 输出 |
| --- | --- | --- |
| `publish-CMusic-win-x64.bat` | 仅发布 Windows x64 自包含目录 | `artifacts/publish/win-x64/CMusic/` |
| `publish-CMusic-win-x64-installer.bat` | 发布 + Inno Setup 安装包 + 便携 ZIP + SHA-256 | `artifacts/release/` |

依赖：
- .NET SDK 11（版本由仓库根目录 `global.json` 固定）
- Windows x64 构建环境
- Inno Setup 6（仅制作安装包时需要；可通过 `-InnoSetupCompiler` 指定 `ISCC.exe`）

输出文件示例：
- `CMusic-v0.0.1-win-x64-setup.exe`
- `CMusic-v0.0.1-win-x64-portable.zip`
- 上述两个文件各自对应的 `.sha256` 文件

### 设计约定

- 发布输出与最终发行文件分开：`artifacts/publish` 存放未安装的发布目录，`artifacts/release` 存放可分发文件。
- 安装包和便携 ZIP 使用同一份发布载荷，避免两套文件内容漂移。
- Windows 当前使用 .NET 自包含发布，**未启用 NativeAOT**；仓库尚未配置 CMusic 专用 AOT 发布配置，不冒用 Vex 的 AOT 构建方式。
- 安装器默认按当前用户安装到 `%LOCALAPPDATA%\Programs\CMusic`，不要求管理员权限。
- Inno Setup 隐藏欢迎页与安装确认页，不显示可选任务页；保留安装位置、进度与完成反馈，尽量贴近简洁安装器原型。
- 当前只落地 Windows x64。Linux / macOS 的安装包、便携包和校验脚本后续按各平台实际发行机制补齐；不要用 Windows 的安装器流程模拟其他平台。

## 后续平台规划

| 平台 | 安装包 | 便携 / 压缩包 |
| --- | --- | --- |
| Windows x64 | Inno Setup `.exe` | `.zip` |
| macOS | `.dmg` | `.zip` |
| Linux | `.deb` / `.rpm` / AppImage（按发行策略确定） | `.tar.gz` |

Vex 的 `scripts` 中还包含 Markdown 编辑器专属 UI 验证、上下文菜单、文档压力测试、资源同步等工具。这些不属于 CMusic 的产品发布链路，不应机械复制；CMusic 自身已有的 `build.ps1` 与 `tools/` 工具继续保留各自职责。
