<div align="center">

<img src="GenHub/GenHub/Assets/Icons/generalshub-icon.png" width="112" alt="GenHub icon" />

# GenHub — Live Mode & Download Workflow Fork

Community Outpost GenHub 的非官方中文开发分支，重点加入 **Live 开发源**、下载任务管理和配置首页改进。

[![License](https://img.shields.io/github/license/community-outpost/GenHub)](LICENSE)
[![Upstream](https://img.shields.io/badge/upstream-community--outpost%2FGenHub-blue)](https://github.com/community-outpost/GenHub)
[![Fork](https://img.shields.io/badge/fork-dogefly233%2FGenHub__Symlink--Mode-green)](https://github.com/dogefly233/GenHub_Symlink-Mode)

</div>

> [!IMPORTANT]
> 本仓库是 [Community Outpost GenHub](https://github.com/community-outpost/GenHub) 的**非官方分支**，基于上游 `development` 分支继续开发。
> 这里的新增功能属于实验性开发内容，不代表上游官方版本。
> 本项目沿用上游的 **GPL-3.0** 许可证，原始许可证、版权和上游署名均保留。

---

## 这个分支是什么

这个分支保留上游的 GenHub 工作区、内容库和游戏启动架构，在此之上增加了一套面向 **Mod 开发、下载管理和中文使用体验** 的功能：

- 不改打包内容的普通 Snapshot 流程
- 为未打包的 Mod / Patch / Addon 增加 Live 开发源模式
- 增加可配置的下载目录、下载任务管理、暂停/继续/取消
- 增加 GenLauncher 的 Live 直接下载
- 增加手动下载到普通文件夹
- 改造配置图书馆首页和配置设置页面
- 扩展简体中文本地化

> 上游基础功能（多工作区、CAS、一键安装社区内容、地图/回放管理、多人游戏支持等）仍来自 Community Outpost GenHub。

---

## Live 开发源

### 什么是 Live 模式

Live 模式面向**本地未打包的 Mod 文件夹**。它不把源文件复制进 CAS，而是在准备配置工作区时把源目录里的文件链接到工作区：

```text
本地 Mod 文件夹（源）
        │
        └── 符号链接 / 文件链接 ──► 配置工作区
```

编辑源文件夹里的文件后，工作区可以通过本分支的同步机制看到变化。

### 添加 Live 内容

在 **Add Local Content** 中选择：

```text
实时链接（Live，开发者模式）
```

目前只支持：

- Mod
- Patch
- Addon

普通压缩包、在线内容以及不支持的 Content Type 仍使用原来的 Snapshot / CAS 流程。

### 同步面板

Content 页面的 Live 内容会显示同步状态和操作：

- 当前是否已连接 watcher
- 当前是否处于暂停
- 当前是否正在同步
- 上次同步时间
- 错误状态
- 待处理变更数量
- 暂停同步 / 恢复同步
- 立即重新同步

同步控制只影响 Live 内容，不会暂停普通 CAS 内容。

内部行为：

- watcher 会收集变更路径并增量处理
- 目录变更、watcher 错误或部分删除等情况会回退到安全的全量检查
- 断掉的符号链接只有在确认指向 Live 根目录时才会被清理
- 文件系统变更最终能看到的效果取决于游戏何时重新读取文件；已经加载进游戏进程的资源不会自动热重载

### 写入风险

- 游戏会写入的配置文件（如 `.ini`、`.cfg`）会使用复制方式进入工作区，避免直接改写源文件
- 被链接的资产仍然存在**写穿风险**：如果游戏或工具直接写入链接指向的文件，源文件也会变化
- Live 内容属于本机开发内容，包含 Live 内容的配置不能导出/分享
- Live 模式需要当前 Windows 账户具备创建符号链接的权限（通常需要开启开发者模式或以管理员身份运行）

---

## GenLauncher Live 直接下载

本分支为 **GenLauncher** 增加了不写 CAS 的 Live 下载路径。

### 设置

在：

```text
设置 → Downloads → Live 开发源目录
```

设置一个父目录。默认位置为：

```text
文档\GenHub\LiveSources
```

实际下载会创建内容子目录。若同名目录已存在，会自动改用 `-2`、`-3` 等新目录，不会枚举或覆盖旧的同名目录。

### 使用

打开 GenLauncher 来源页面，顶部会显示持久化的：

```text
☐ Live 开发模式
```

勾选后会保存到用户设置，重启后仍然保留。GenLauncher 页面和内容详情页中的 Live 勾选状态会同步。

未下载且符合条件的 GenLauncher 主内容：

1. 勾选 `Live 开发模式`
2. 点击正常下载按钮
3. 内容会直接下载、解压到上面设置的 Live 目录
4. 注册为 Live 源
5. 本次下载**不创建 CAS 快照**

仅支持 GenLauncher 的 Mod / Patch / Addon 主内容。其他来源和其他 Content Type 仍走普通下载流程。

已下载到 CAS 的内容不会显示这个直接下载按钮，而是使用详情页中的 **导出为 Live 开发源**。

暂停时会保留本次下载目录，继续时复用该目录；取消会清理未完成的自动创建目录。

---

## 下载管理

### 侧栏下载任务

Downloads 页面左侧发布者列表下方现在有下载进度区域，浏览器和内容详情页都能看到。

每个任务显示：

- 内容名称
- 进度条
- 当前状态
- 暂停 / 继续
- 取消

支持的任务包括：

- 通过 ContentDownloadCoordinator 管理的普通下载
- GenLauncher Live 直接下载
- 手动下载到文件夹的自定义直下/复制任务

除了 GenLauncher Live 直接下载外，任务面板主要覆盖 DownloadCoordinator 管理的下载流程。

### 暂停、继续和取消

- **暂停**：停止当前传输并保留可恢复状态
- **继续**：复用原下载任务和暂存目录继续
- **取消**：停止传输并清理未完成的临时内容
- 开始游戏、切换配置时会自动收起相关面板

断点续传行为：

- 单线程下载使用 ETag + Range 续传
- 并行分块下载会记录 `.chunks` 检查点，只重新下载未完成分块
- 下载源或服务器不支持 Range / ETag 时，会自动回退为重新下载

### 下载临时目录

在：

```text
设置 → Downloads → 下载临时目录
```

可以指定下载过程中使用的 staging 根目录；留空使用：

```text
%TEMP%\GenHub\Staging
```

每次 acquisition 都会使用唯一的任务子目录，并在完成后清理。暂停中的任务会把可恢复的 staging 保留在 `Resume` 子目录，成功或取消后再清理。

---

## 手动下载到文件夹

以下位置提供：

```text
More Actions → Download to folder...
```

行为：

- **未下载的 GenLauncher 内容**：直接下载并解压到手动目录，不写 CAS、不注册 Live
- **未下载的其他来源**（ModDB、CNCLabs、GitHub、Community Outpost 等）：走正常下载流程写入 CAS，再复制到手动目录
- **已下载内容**：不显示这个入口；已下载内容使用“导出为 Live 开发源”

手动目录下载不会注册 Live。目标目录已有同名且非空文件夹时会拒绝覆盖；默认使用内容名创建子文件夹。

---

## 下载设置

设置 → Downloads 中还包含：

- **下载临时目录**
- **Live 开发源目录**
- **允许受保护请求使用系统代理**（默认关闭）

### 系统代理

位置：

```text
设置 → Downloads → 允许受保护请求使用系统代理
```

这个开关**默认关闭**，适合本机使用 Clash / mihomo 等系统代理来访问 GenLauncher 目录、下载源或其他受保护请求的用户。

开启后的行为：

- 受 SSRF 防护的 HTTP 请求在目标**确实是当前 Windows 系统代理端点**时，可以连接到该代理地址
- 代理端点会按主机和端口与系统代理配置逐项比较，不会放行任意回环或内网地址
- 非代理目标仍执行原来的 SSRF 与安全地址校验
- 此设置只改变能否连接到配置的系统代理，不改变下载目录、CAS 或工作区行为
- 参与这项设置的请求包括 GenLauncher 目录与下载、Catalog、部分工具和回放相关 HTTP 客户端，以及图片缓存请求

> [!WARNING]
> 开启后，受保护请求的连接会经过系统代理；由于代理地址本身可能是 `127.0.0.1`、内网地址或 Clash/mihomo 的混合端口，这会绕过该代理连接上的 SSRF 限制。只应在你信任本机代理软件时开启。关闭后，系统代理端点不会再获得这项放行，仍按默认 SSRF 规则校验。

该设置会保存到用户设置中，“恢复默认设置”会将其清除（恢复为关闭）。

---

## 配置首页与图书馆界面

### 全页封面背景

打开一个配置后，带“开始游戏”按钮的配置首页会：

- 使用配置封面图作为整页半透明背景
- 覆盖深色渐变，保证文字和按钮可读
- 保留 `开始游戏`、`停止`、最后启动时间和原有更多操作菜单

### Mod 介绍

配置首页名称下方显示可编辑的 **Mod 介绍**；没有内容时不显示。

在：

```text
配置设置 → 常规 → Mod 介绍
```

编辑，保存后返回配置首页即可显示。配置本身已带有的 Description（例如某些官方内容或自动填充内容）会直接显示。

### 已启用内容

目录快捷按钮旁边提供一个同样式按钮：

```text
已启用内容
```

点击后在实际页面流中展开，不是悬浮菜单，也不占用固定的右侧面板：

- 引擎
- Mod / Patch 数量
- 插件 / 皮肤 / 语言包数量
- 其他内容数量

数量下方会列出已启用的 Mod 和插件名称及类型。名称从 manifest pool 读取；列表加载前先显示由 manifest ID 推导的临时名称。名称查询会在配置列表刷新时共享一次 manifest pool 查询，避免每个配置重复扫描。

面板会在点击按钮、切换配置或开始游戏时收起；它占用页面自然高度，内容多时由页面滚动承载。

### 文件夹快捷按钮

与“已启用内容”并排的还有：

- 游戏目录
- 地图文件夹
- 截图文件夹
- 数据文件夹

游戏目录会依次尝试：

- 自定义执行文件路径
- 配置执行文件路径
- 游戏客户端执行文件路径
- 游戏客户端工作目录
- 配置工作目录

只有这些都找不到时才回退到游戏数据目录。地图、截图文件夹不存在时会自动创建。当前地图和截图路径没有单独的逐配置自定义字段，使用对应游戏的默认用户数据目录。

### 配置设置页

图书馆模式下的配置设置页保留原有侧栏、主题、字体和卡片样式，同时把宽屏里的表单排布改得更集中：

- 常规设置：配置名称、Mod 介绍、Steam 启动与配置摘要双列排布
- 内容设置：内容列表和摘要面板并排
- 游戏选择：安装位置与游戏客户端双列排布
- 下载/内容详情：侧栏下载进度面板

“我的下载”侧栏分组现在叫：

```text
我的已下载与已注册内容
```

---

## 简体中文本地化

本分支扩展了 `Strings.zh-Hans.resx`，覆盖新增的：

- Live 模式导入与同步状态
- 下载任务、暂停/继续/取消、目录设置
- 配置首页、启用内容摘要、文件夹按钮
- 相关通知与错误提示

本地化资源保持四种语言文件的 key parity，缺失或未翻译项按现有机制回退到英文或默认文本。

---

## 已知边界

- 这是**非官方实验性分支**；自定义功能主要在 Windows 环境开发和验证
- Live 模式需要可用的符号链接权限
- 已加载进游戏进程的资源不会自动热重载，通常需要重新载入地图或重启游戏进程
- Live 内容不能导出或分享包含它的配置
- 断点续传依赖下载源支持 Range / ETag；不支持时只能重新下载
- GenLauncher 直接 Live 下载只支持主内容的 Mod / Patch / Addon
- 地图和截图目录目前使用默认游戏用户数据路径，尚未提供逐配置自定义路径编辑器
- 并行分块的 `.chunks` 检查点只适用于本分支带检查点的下载流程

---

## 构建

需要 .NET 8 SDK。Windows 目标项目：

```powershell
dotnet build GenHub/GenHub.Windows/GenHub.Windows.csproj -c Release
```

输出目录：

```text
GenHub/GenHub.Windows/bin/Release/net8.0-windows/
```

主要可执行文件：

```text
GenHub.Windows.exe
```

目录请以实际 SDK / 目标框架输出为准。

---

## 与上游同步

当前远程关系：

```text
origin   → dogefly233/GenHub_Symlink-Mode
upstream → community-outpost/GenHub
```

`upstream` 只用于拉取上游更新，不能也不会用于推送。当前功能分支基于上游 `development` 分支，保留上游提交历史和 GPL 许可证。

同步流程：

```powershell
git status --short
git fetch upstream --prune
git merge upstream/development
```

解决冲突、重新构建并测试后，提交并推送到 `origin`。更详细的 fork 与许可证说明见 [FORK_NOTICE.md](FORK_NOTICE.md)。

---

## 文档与致谢

- Live 模式技术设计与范围边界：[docs/dev/live-symlink-mode.md](docs/dev/live-symlink-mode.md)
- Fork 与许可证说明：[FORK_NOTICE.md](FORK_NOTICE.md)
- 上游项目：[community-outpost/GenHub](https://github.com/community-outpost/GenHub)

感谢 GenHub 上游作者、Community Outpost 以及所有社区贡献者。  
本分支的 Live 模式、下载流程、配置首页、中文本地化和相关测试/文档工作使用了 **DeepSeek Agent** 辅助开发。

---

## English Overview

This is an unofficial fork of [Community Outpost GenHub](https://github.com/community-outpost/GenHub) based on its `development` branch. It keeps the upstream architecture and GPL-3.0 license, and adds:

- **Live development sources** for unpacked Mod / Patch / Addon folders: link source files into a workspace, incrementally watch changes, pause/resume/resync through the content page, and guard against broken links
- **GenLauncher Live downloads** with a persistent Live-mode checkbox and a configurable Live source directory; eligible downloads go directly to the Live folder without creating a CAS snapshot
- **Download task management** in the Downloads sidebar: progress, pause/resume, cancel, with ETag/Range resumption and parallel `.chunks` checkpoints
- **Manual download to folder** for sources that have not been downloaded yet, without registering Live content
- **Configurable download staging directory** and an opt-in system-proxy setting for protected requests
- **Redesigned profile home page** in Library mode: full-page semi-transparent cover background, editable mod introduction, an inline enabled-content panel with engine/mod/addon/other counts and mod/addon names, and folder shortcuts for game, maps, screenshots and game data
- **Expanded Simplified Chinese localization** and a renamed “My downloaded & registered content” library section

For technical details and limitations, see the sections above, [docs/dev/live-symlink-mode.md](docs/dev/live-symlink-mode.md) and [FORK_NOTICE.md](FORK_NOTICE.md).

---

## License

This project is licensed under the **GNU General Public License v3.0**. See [LICENSE](LICENSE) for the full text.

The original project and this fork remain under GPL-3.0; original copyright and license notices are retained. This is an unofficial fork and is not endorsed by the upstream project.
