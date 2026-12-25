<div align="center">

<img src="GenHub/GenHub/Assets/Icons/generalshub-icon.png" width="112" alt="GenHub icon" />

# GenHub — Live Mode & Download Workflow Fork

**一个不太正经、但确实好用的 Community Outpost GenHub 分支。**

Live 开发源 · 下载任务中心 · 断点续传 · 配置首页改造 · 更好的中文体验

[![License](https://img.shields.io/github/license/community-outpost/GenHub)](LICENSE)
[![Upstream](https://img.shields.io/badge/upstream-community--outpost%2FGenHub-blue)](https://github.com/community-outpost/GenHub)
[![Fork](https://img.shields.io/badge/fork-dogefly233%2FGenHub__Symlink--Mode-green)](https://github.com/dogefly233/GenHub_Symlink-Mode)

</div>

> [!IMPORTANT]
> 这是 [Community Outpost GenHub](https://github.com/community-outpost/GenHub) 的**非官方分支**，基于上游 `development` 继续折腾。
> 新功能属于实验性内容，不代表上游官方版本。本项目沿用上游 **GPL-3.0** 许可证，原始许可证、版权和署名都好好地留着。
> 本分支没有 PR，只有分叉之后的自由发挥。

---

## 先来灵魂拷问：这些是不是你的日常？

> [!IMPORTANT]
> **你是否还在为无法同时装下几个 Mod、游戏目录被改得面目全非、装完 Mod 就启动不了、Mod 更新却永远慢半拍而发愁？**
>
> 想让几个 Mod 一起玩，结果它们互相覆盖，最后谁也没共存成功？想试试新 Mod，原版游戏目录却被一遍遍修改，想回滚却发现已经记不得它最初长什么样？昨天还能进游戏，今天多装一个东西就报错、黑屏、闪退三连？Mod 明明更新了，你却还在翻旧链接、重新下载、重新导入，快乐永远迟到一步？

**别急，这个分支就是来收拾这些烂摊子的。**

GenHub 用独立工作区和 CAS，把游戏本体、不同配置和 Mod 隔开：这个配置翻车，不代表另一个配置和原版游戏一起陪葬。本分支再往这套地基上加了 Live 开发源、下载任务与断点续传、GenLauncher Live 直下、配置首页改造，以及——更适合中国宝宝体质的系统代理支持。

想隔离就隔离，想换配置就换配置；Mod 更新了，下载可以暂停、继续、取消，还能直接把 GenLauncher 内容下成 Live 开发源。至少，别再让一个装错的 Mod 毁掉你整个晚上的好心情。

---

## 0. 先救网：系统代理（更适合中国宝宝体质）

> [!TIP]
> 如果你在中国大陆，开着 Clash、mihomo 或其他系统代理，结果 GenLauncher 目录一直转圈、下载请求直连失败——**这个开关就是给你准备的。**
>
> `设置 → Downloads → 允许受保护请求使用系统代理`
>
> 它默认关闭；有需要的朋友请手动点亮。没在用代理的话，保持关闭就行，少一个开关少一份负担。

这不是“帮你配置代理”的按钮，也不会自动生成 Clash 配置。它解决的是另一个很具体的问题：

GenHub 有一批 HTTP 请求带着 SSRF 防护，会老老实实校验目标 IP。到了本机代理环境，请求要连接的是 `127.0.0.1:7890` 之类的代理地址——安全校验一看：回环地址，不放心，拒绝。于是代理明明开着，GenLauncher 还是在那里干瞪眼。

打开这个开关后：

- 受 SSRF 保护的请求，在目标**确实是当前 Windows 系统代理端点**时，可以连接到该代理
- 端点会按主机和端口与系统代理配置比较，不是随便放行所有回环或内网地址
- 非代理目标仍然执行原来的 SSRF / 安全地址检查
- 涉及 GenLauncher 目录与下载、Catalog、部分工具和回放相关 HTTP 客户端，以及图片缓存请求
- 设置会保存；点“恢复默认设置”会把它关回去

> [!WARNING]
> 别看到“绕过 SSRF”就兴奋。代理地址本身可能是 `127.0.0.1`、内网地址或 Clash/mihomo 的混合端口，这项放行会让受保护请求通过它连接。**只在你信任本机代理软件时开启**；关掉后，代理端点也要按默认 SSRF 规则接受检查。
>
> 推荐食用方式：确定自己在用本机系统代理 → 打开这个开关 → 去 GenLauncher 页面刷新目录 / 继续下载 → 如果还有问题再查代理软件本身。

---

## 1. 这分支到底加了点啥

| 功能 | 用大白话说 |
| --- | --- |
| **系统代理** | Clash/mihomo 环境下，让受保护请求不再一根筋地直连。更适合中国宝宝体质，默认关闭。 |
| **Live 开发源** | 改完 Mod 不用反复导入、复制，工作区直接看你的源目录。 |
| **GenLauncher Live 直下** | 符合条件的内容直接下到 Live 目录，不先塞进 CAS。 |
| **下载任务中心** | 侧栏看进度，暂停、继续、取消都摆出来。 |
| **真·断点续传** | 断网别砸键盘：服务器支持时接着下，并行分块也有 `.chunks` 检查点。 |
| **手动下载到文件夹** | 单纯想放普通文件夹？可以，但不注册成 Live 内容。 |
| **配置首页改造** | 全页封面、Mod 介绍、内嵌已启用内容面板、目录快捷按钮。 |
| **更丰富的中文** | 继续补中文化；至少 Discord 现在叫 Discord，不叫“不和谐”了。 |

上游的 GenHub 基础能力——多工作区、CAS、一键安装、地图/回放管理、多人游戏支持——都还是原班人马。

---

## 2. Live 开发源：改一行，不用再导入一遍

> [!NOTE]
> 添加本地内容时的 Live 模式选择入口、GenLauncher 下载页的 Live 模式勾选和“导出为 Live 开发源”默认隐藏。需要时到 `设置 → 游戏配置 → 显示 Live 开发选项` 打开。已经注册的 Live 内容仍会显示 LIVE 标识并保持可编辑；关闭时只隐藏 Live 模式选择、下载和导出入口，以及已有 Live 内容的“快照导入”选项。

Live 模式面向**本地未打包的 Mod 文件夹**。它不把源文件复制进 CAS，而是在准备配置工作区的时候，把源目录里的文件链接进去：

```text
本地 Mod 文件夹（源）
        │
        └── 符号链接 / 文件链接 ──► 配置工作区
```

你改源文件，工作区那边就能通过同步机制看到变化。对 Mod 开发者来说，这比“每次改一点就重新导入一轮”少掉很多仪式感。

### 怎么添加

在 **Add Local Content** 里选：

```text
实时链接（Live，开发者模式）
```

目前支持的 Content Type：

- Mod
- Patch
- Addon

普通压缩包、在线内容和不支持的 Content Type，请继续走原来的 Snapshot / CAS 流程。不是所有东西都适合裸奔。

### 同步面板

Content 页面里的 Live 内容会显示同步状态，并提供：

- 当前是否已连接 watcher
- 是否处于暂停
- 是否正在同步
- 上次同步时间
- 错误状态
- 待处理变更数量
- 暂停同步 / 恢复同步
- 立即重新同步

同步控制只管 Live 内容，不会把普通 CAS 内容一起按暂停。内部会收集变更路径做增量处理；目录变更、watcher 出错或部分删除之类的场景，会退回到更稳妥的全量检查。断掉的符号链接也只有在确认指向 Live 根目录后才会清理。

文件系统同步归同步，游戏本身什么时候重新读文件是另一回事：已经加载进游戏进程的资源不会自动热重载。该重载地图就重载，该重启游戏就重启，别对游戏引擎许愿。

### 写入风险，别装看不见

- 游戏会写入的配置文件（`.ini`、`.cfg` 等）会复制一份进入工作区，不直接改源文件
- 被链接的资产仍有**写穿风险**：游戏或工具直接写入链接目标，源文件也会跟着变
- Live 内容属于本机开发内容；包含 Live 内容的配置不能导出 / 分享
- 在 Windows 上需要当前账户有创建符号链接的权限（通常需要开启开发者模式，或以管理员身份运行）

---

## 3. GenLauncher Live 直接下载：不是每份 Mod 都值得住进 CAS

GenLauncher 现在可以跳过 CAS，直接下载为 Live 开发源。

### 先把地址设置好

```text
设置 → Downloads → Live 开发源目录
```

默认：

```text
文档\GenHub\LiveSources
```

每次下载会在这个父目录下创建一个独立子目录。碰到同名目录会自动改用 `-2`、`-3` 等新名字，不会枚举或覆盖旧的同名目录。

### 然后……点那个框

打开 GenLauncher 来源页面，顶部会有一个持久化的：

```text
☐ Live 开发模式
```

勾上之后会写进用户设置，重启不丢；GenLauncher 页面和内容详情页的勾选状态会同步。

符合条件的 GenLauncher 主内容：

1. 勾选 `Live 开发模式`
2. 点正常下载按钮
3. 内容直接下载、解压到 Live 目录
4. 注册为 Live 源
5. **本次下载不创建 CAS 快照**

仅支持 GenLauncher 的 Mod / Patch / Addon 主内容。别的来源、别的 Content Type 还是走普通流程——毕竟老办法也没犯什么错。

已下载到 CAS 的内容不显示这个直接下载按钮，而是走详情页里的 **导出为 Live 开发源**。暂停会保留本次下载目录，继续时复用；取消会清理未完成的自动创建目录。

---

## 4. 下载管理：断网时，先别急着砸键盘

### 侧栏里的下载任务

Downloads 页面左侧发布者列表下方现在有下载进度区，浏览器和内容详情页都能看到。每个任务显示：

- 内容名称
- 进度条
- 当前状态
- 暂停 / 继续
- 取消

支持：

- ContentDownloadCoordinator 管理的普通下载
- GenLauncher Live 直接下载
- 手动下载到文件夹的自定义直下 / 复制任务

### 暂停、继续、取消

- **暂停**：停住当前传输，保留可恢复状态
- **继续**：复用原来的下载任务和暂存目录接着来
- **取消**：停掉传输，清理未完成的临时内容

断点续传也有认真做：

- 单线程下载走 ETag + Range
- 并行分块下载会写 `.chunks` 检查点，只补没下完的分块
- 下载源或服务器不支持 Range / ETag 时，会自动回退为从头下载

服务器不支持断点续传的话，神仙也没办法；本分支的自动回退至少不会让你卡死。

### 下载临时目录

```text
设置 → Downloads → 下载临时目录
```

留空时使用：

```text
%TEMP%\GenHub\Staging
```

每次 acquisition 使用唯一的任务子目录，完成后清理。暂停的任务会把可恢复的 staging 留在 `Resume` 子目录，成功或取消后再清。

---

## 5. 手动下载到文件夹：真的只是放到文件夹

以下位置提供：

```text
More Actions → 下载到文件夹...
```

行为说明：

- **未下载的 GenLauncher 内容**：直接下载并解压到手动目录，不写 CAS、不注册 Live
- **未下载的其他来源**（ModDB、CNCLabs、GitHub、Community Outpost 等）：走正常流程写 CAS，再复制到手动目录
- **已下载内容**：不显示该入口；想折腾 Live 就用“导出为 Live 开发源”

手动目录下载不会注册 Live。目标目录已有同名且非空的文件夹时会拒绝覆盖。想找某个 Mod 的普通文件夹副本可以这么用；想开发它，请移步 Live 模式。

---

## 6. 下载设置里还有啥

除了上面已经单开小灶的系统代理，设置 → Downloads 里还有：

- **下载临时目录**
- **Live 开发源目录**

系统代理的具体玩法和注意事项在最上面 [“先救网：系统代理”](#0-先救网系统代理更适合中国宝宝体质) ——别翻回去了，它就在前面。

---

## 7. 配置首页与图书馆：图书馆也得有排面

### 全页封面背景

打开一个带“开始游戏”按钮的配置后：

- 封面图变成整页半透明背景
- 覆盖深色渐变，文字和按钮都能看清
- `开始游戏`、`停止`、最后启动时间、原有更多操作菜单都还在

不是只给顶部贴条横幅打发你了。

### Mod 介绍

配置首页名称下方会显示可编辑的 **Mod 介绍**；没有内容就不显示。

编辑位置：

```text
配置设置 → 常规 → Mod 介绍
```

保存后回配置首页就能看到。配置本身已经带的 Description（官方内容或自动填充内容）会直接显示。

### 已启用内容

目录快捷按钮旁边有一个同名待遇的普通按钮：

```text
已启用内容
```

点开后在页面内容流里直接展开，不悬浮，不挡东西，也不强占固定右侧面板。里面显示：

- 引擎
- Mod / Patch 数量
- 插件 / 皮肤 / 语言包数量
- 其他内容数量

数量下面会列出已启用的 Mod 和插件名称及类型。名称从 manifest pool 读取；没读完前先显示由 manifest ID 推导的临时名称。列表刷新时所有配置共享一次 manifest 查询，避免一个配置问一遍、问到最后大家都尴尬。

面板会在点击按钮、切换配置或开始游戏时收起。内容多时面板自然长高，由页面滚动兜底。

### 文件夹快捷按钮

和“已启用内容”并排的还有：

- 游戏目录
- 地图文件夹
- 截图文件夹
- 数据文件夹

“游戏目录”会依次尝试：

- 自定义执行文件路径
- 配置执行文件路径
- 游戏客户端执行文件路径
- 游戏客户端工作目录
- 配置工作目录

这些都不行才回退到游戏数据目录。地图和截图目录不存在会自动创建。注意：目前地图和截图还没有逐配置自定义路径编辑器，用的是对应游戏的默认用户数据目录。

### 配置设置页

图书馆模式下的配置设置页保留了原来的侧栏、主题、字体和卡片风格，但宽屏布局更紧凑：

- 常规设置：配置名称、Mod 介绍、Steam 启动和配置摘要双列排布
- 内容设置：内容列表与摘要面板并排
- 游戏选择：安装位置与游戏客户端双列排布
- 下载 / 内容详情：侧栏下载进度面板

“我的下载”侧栏分组改叫：

```text
我的已下载与已注册内容
```

---

## 8. 简体中文：这次不是野生机翻

本分支继续扩展 `Strings.zh-Hans.resx`，覆盖新增的：

- Live 模式导入与同步状态
- 下载任务、暂停 / 继续 / 取消、目录设置
- 配置首页、启用内容摘要、文件夹按钮
- 相关通知与错误提示

四种语言资源保持 key parity，缺少翻译时按现有机制回退。Discord 也有名有姓了，不再被强行翻译成“不和谐”——这大概是本轮最有文化的一处修改。

---

## 9. 先把丑话说在前：已知边界

- 这是**非官方实验性分支**；自定义功能主要在 Windows 环境开发和验证
- Live 模式需要可用的符号链接权限
- 已加载进游戏进程的资源不会自动热重载，通常要重载地图或重启游戏进程
- 含 Live 内容的配置不能导出或分享
- 断点续传依赖服务器支持 Range / ETag；不支持的话只能重新下载
- GenLauncher 直接 Live 下载只支持主内容的 Mod / Patch / Addon
- 地图和截图目录目前使用默认游戏用户数据路径，还没有逐配置编辑器
- `.chunks` 检查点只适用于本分支带检查点的并行下载流程
- 系统代理开关只负责“允许连接系统代理端点”，不负责修代理软件、不负责发明网络、不负责让服务器支持 Range

---

## 10. 想自己跑起来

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

目录以实际 SDK / 目标框架输出为准。

---

## 11. 上游有更新？继续跟

当前远程关系：

```text
origin   → dogefly233/GenHub_Symlink-Mode
upstream → community-outpost/GenHub
```

`upstream` 只用来拉更新，推送是禁用的，防止手滑给上游送温暖。当前功能分支基于上游 `development`，上游历史和 GPL 许可证都保留。

同步流程：

```powershell
git status --short
git fetch upstream --prune
git merge upstream/development
```

有冲突就解决，重新构建测试，提交后推送到 `origin`。详细 fork 和许可证说明见 [FORK_NOTICE.md](FORK_NOTICE.md)。

---

## 12. 文档和谢谢

- Live 模式技术设计与边界：[docs/dev/live-symlink-mode.md](docs/dev/live-symlink-mode.md)
- 更新日志：[CHANGELOG.md](CHANGELOG.md)
- Fork 与许可证说明：[FORK_NOTICE.md](FORK_NOTICE.md)
- 上游项目：[community-outpost/GenHub](https://github.com/community-outpost/GenHub)

感谢 GenHub 上游作者、Community Outpost 和所有社区贡献者。没有他们打下的地基，这边也没法愉快地加功能。  
本分支的 Live 模式、下载流程、配置首页、中文本地化以及相关测试 / 文档工作使用了 **DeepSeek Agent** 辅助开发。

---

## English Overview

This is an unofficial fork of [Community Outpost GenHub](https://github.com/community-outpost/GenHub) based on its `development` branch. It keeps the upstream architecture and GPL-3.0 license, and adds:

- **Windows system-proxy support for SSRF-protected requests** — because sometimes the proxy is running, the internet is fine, and the launcher still refuses to connect. The opt-in setting `Settings → Downloads → Allow protected requests to use the system proxy` permits connections only to the actual configured system-proxy endpoint, while non-proxy targets keep the normal SSRF checks. Default: off. Enable it only if you trust your local proxy.
- **Live development sources** for unpacked Mod / Patch / Addon folders: link source files into a workspace, incrementally watch changes, pause/resume/resync through the content page, and guard against broken links
- **GenLauncher Live downloads** with a persistent Live-mode checkbox and a configurable Live source directory; eligible downloads go directly to the Live folder without creating a CAS snapshot
- **Download task management** in the Downloads sidebar: progress, pause/resume, cancel, with ETag/Range resumption and parallel `.chunks` checkpoints
- **Manual download to folder** for sources that have not been downloaded yet, without registering Live content
- **Configurable download staging directory**
- **Redesigned profile home page** in Library mode: full-page semi-transparent cover background, editable mod introduction, an inline enabled-content panel with engine/mod/addon/other counts and mod/addon names, and folder shortcuts for game, maps, screenshots and game data
- **Expanded Simplified Chinese localization** and a renamed “My downloaded & registered content” library section

For technical details and limitations, see the sections above, [docs/dev/live-symlink-mode.md](docs/dev/live-symlink-mode.md) and [FORK_NOTICE.md](FORK_NOTICE.md).

---

## License

This project is licensed under the **GNU General Public License v3.0**. See [LICENSE](LICENSE) for the full text.

The original project and this fork remain under GPL-3.0; original copyright and license notices are retained. This is an unofficial fork and is not endorsed by the upstream project.
