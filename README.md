<!--markdownlint-disable MD001 MD033 MD041 MD051-->

<div align="center">

# <img src="ClassIsland/Assets/AppLogo_AppLogo.svg" height="30" width="30" alt="ClassFabric Logo" /> ClassFabric

![Banner](https://res.classisland.tech/banners/banner-v2-1.webp)

[![Stars](https://img.shields.io/github/stars/Ansoukin/ClassFabric?style=flat-square&label=Stars)](https://github.com/Ansoukin/ClassFabric)
[![正式版 Release](https://img.shields.io/github/v/release/Ansoukin/ClassFabric?style=flat-square&color=%233fb950&label=正式版)](https://github.com/Ansoukin/ClassFabric/releases/latest)
[![测试版 Release](https://img.shields.io/github/v/release/Ansoukin/ClassFabric?include_prereleases&style=flat-square&label=测试版)](https://github.com/Ansoukin/ClassFabric/releases/)
[![下载量](https://img.shields.io/github/downloads/Ansoukin/ClassFabric/total?style=flat-square&label=下载量&logo=github)](https://github.com/Ansoukin/ClassFabric/releases/latest)
<br/>
![.NET 版本](https://img.shields.io/badge/.NET-10-512bd4?style=flat-square)
![GitHub Repo size](https://img.shields.io/github/repo-size/Ansoukin/ClassFabric?style=flat-square&color=3cb371)
[![主要语言](https://img.shields.io/github/languages/top/Ansoukin/ClassFabric?style=flat-square)](https://github.com/Ansoukin/ClassFabric/search?l=c%23)
[![翻译进度](https://hosted.weblate.org/widget/classfabric/svg-badge.svg)](https://hosted.weblate.org/engage/classfabric/)

**专为班级多媒体大屏打造的 Windows 课表信息显示工具**

简洁呈现课表、提醒、天气与倒计日等日常信息。名字中的 “Fabric” 取自 Minecraft 模组加载器 Fabric，寓意将社区与个人的灵感连接在一起。

**[🌐 官网](https://cf.ansoukin.top)** · **[📚 文档](https://cf.ansoukin.top/docs/)** · **[📥 下载](https://github.com/Ansoukin/ClassFabric/releases/)** · **[🇨🇳 国内镜像](https://gitcode.com/Ansoukin/ClassFabric/releases)** · **[🌍 参与翻译](https://hosted.weblate.org/engage/classfabric/)** · **[🐛 反馈问题](https://github.com/Ansoukin/ClassFabric/issues/new/choose)**

<sub>快速浏览：[核心差异](#与上游-classisland-的核心差异) · [基础功能](#基础功能一览) · [软件截图](#软件截图) · [开始使用](#开始使用) · [参与翻译](#参与翻译) · [开发与贡献](#开发与贡献)</sub>
<br/>
<sub>上游资源：[ClassIsland 官网](https://classisland.tech/) · [上游文档](https://docs.classisland.tech) · [上游功能投票](https://github.com/ClassIsland/voting/discussions?discussions_q=is%3Aopen+sort%3Atop) · [上游介绍视频 →](https://www.bilibili.com/video/BV12fFoefEGn/)</sub>

</div>

> [!NOTE]
> **与 ClassIsland 的关系**：ClassFabric 是 [ClassIsland](https://github.com/ClassIsland/ClassIsland) 的个人维护修改版，持续同步上游进展，并在自动化、多语言、云端备份、更新分发与日常体验上做了大量独立增强。
>
> 自 `2.1.1.4` 起工程实名回归上游命名体系，**无需兼容垫片即可直接加载上游插件市场插件**；已有的课表、自动化与主题同样可以直接沿用。文中标明「上游」的站点与 QQ 群组仍适用于日常交流；但**下载 ClassFabric 请使用本仓库的 GitHub Releases 或 GitCode 国内镜像**，上游下载页提供的是 ClassIsland 本体。

---

## 与上游 ClassIsland 的核心差异

在完整保留 ClassIsland 基础体验的同时，ClassFabric 针对教室大屏长期值守、国内网络环境与多语言使用场景，增加了以下专属能力与打磨：

### 自动化与系统工具

- **原生内置「系统工具」**：无需再单独安装插件，主程序直接内置 **37 项行动**（模拟操作、显示设置、电源选项、文件操作、系统个性化、实用工具、媒体工具）与 **4 个触发器**（全局热键、USB 存储设备接入、长时间未操作、悬浮窗按钮点击），ID 沿用原插件值。
- **全屏分类浮层选择器**：点击行动或触发器打开全屏浮层，支持按分类分组浏览、实时搜索、按压/悬停动效与窄栏自动图标化，也可一键切回旧版下拉菜单。
- **第四代自动化编辑器翻新**：重做定时触发（Cron）、收到信号、Uri 调用、特定时间点前、广播信号、计时关机、删除文件、切换壁纸等多项编辑界面；定时触发器改由主时钟驱动，消除系统休眠盲区。
- **高级计时关机与命令提权**：升级「高级计时关机」，支持仅在无人操作时执行并优化超过 1 小时时的倒计时显示；命令行动在权限不足时支持弹窗确认后自动以管理员身份重跑。

### 多语言与本地化

- **全界面三语支持**：通过 [Weblate](https://hosted.weblate.org/engage/classfabric/) 协作本地化，完整覆盖**简体中文、繁體中文与 English**（46 组资源、3,763 条文案，涵盖设置页、档案编辑器、主界面组件、自动化编辑器、弹窗与向导）。
- **区域文化细节适配**：新增**繁体中文默认预置档案模板**（新建档案自动匹配繁体学科与课表群组名）及**三语入门教程**，并针对英文与窄列按钮做了布局防截断优化。

### 云端备份、更新与分发

- **WebDAV 云端备份与跨设备恢复**：桌面端内置 WebDAV 备份与跨设备恢复能力，提供凭据保护、归档校验、重试超时、防覆盖与失败回滚机制；完全重置应用时会一并清理凭据与待恢复标记。
- **四级更新通道**：正式启用 **正式版 / 候选版（RC）/ 测试版（Beta）/ 开发预览版（Alpha）** 四级通道，采用标准 SemVer 预发布版本号，预览用户可在正式版发布后无缝转正。
- **GitCode 国内镜像源**：新增 **GitCode Releases** 国内直连更新源，历史配置了 Gitee 源的用户会自动平滑迁移。
- **原生卡片化更新日志与更稳的升级**：更新提示改为卡片化原生结构化渲染并内置版本切换面板；安装程序升级前会检测运行中实例，升级完成后自动清理旧版本部署目录。

### 设置、天气与提醒特效

- **设置项全局搜索**：设置窗口输入即搜，命中设置项标题、描述、页面名与页面 ID，点击结果直接跳转并定位到目标控件。
- **多天气源与用量保护**：除内置的小米天气外，新增 **OpenWeather** 与 **和风天气（QWeather）**；支持多源请求失败自动回退（回退不计入原源配额），并提供 API 用量限制与直观进度条（默认开启）。
- **时间服务器多源回退**：预置多个时间源下拉选择，同步失败时自动切换备用源重试，全部不可用时才报错。
- **原生提醒特效整合**：将 **FancyAnima 涟漪特效**与 **PixelFlow 像素流动主题**原生整合进主程序，精简多余内置插件封装层，并支持提醒行动单独覆盖全局特效风格。

### 体验打磨与生态兼容

- **现代化首次启动向导（OOBE）**：全新翻新迎新流程，支持实时切换语言、原生矢量动效，并一站式集成数据迁移、备份恢复与加入集控入口。
- **插件市场详情页与诊断升级**：重构插件详情页，支持 README 安全清洗渲染、SVG 图片与媒体轮播；插件加载失败时给出通俗易懂的诊断结论，并提供「复制诊断信息」按钮；严格校验插件/主题包清单 ID 并修复主题启用/排序后不即时重载的问题。
- **大屏稳定性与系统集成**：根治教室大屏长时间运行后拖拽调整设置窗口严重滞后的问题；支持**以管理员身份开机自启动**；临时目录运行警告新增明确的「我就要运行」风险确认按钮；移除开发者预览提示弹窗与倒卖警告横幅。
- **全新关于页与专属文档站**：响应式重做关于页（贡献者名单改为多镜像源自动顺序回退）；应用内全部帮助入口统一接入 [ClassFabric 官方文档站](https://cf.ansoukin.top/docs/)。

> **规划中**：更多云端能力（远程提醒、云端集中管理等）正在规划中，欢迎在 [GitHub Discussions](https://github.com/Ansoukin/ClassFabric/discussions) 交流想法。

<details>
<summary><strong>升级与迁移须知（从旧版 ClassFabric 或 ClassIsland 切换前必读）</strong></summary>

- **旧数据目录迁移窗口**：自 `2.1.1.4` 起，首次启动会自动将旧版 `%APPDATA%\ClassFabric` 迁至标准目录 `%APPDATA%\ClassIsland`（旧目录保留不删除）。该自动迁移机制将在 **`2.1.1.7`** 移除，仍在使用 `2.1.1.4` 以下版本的用户请尽快升级。
- **SystemTools 插件冲突提醒**：由于「系统工具」已原生内置进主程序且沿用原 ID，此前单独安装过 `SystemTools` 插件的用户请**先卸载该插件再升级**，未安装过的用户不受影响。
- **旧自动化 ID 处理**：从极早期版本升级后，若自动化列表出现 `classfabric.xxx` 之类无法识别的条目，删除重建即可，或在 `%APPDATA%\ClassIsland\Config\Automations\` 的 JSON 文件中将 `classfabric.` 替换为 `classisland.`。
- **旧更新源平滑迁移**：此前选择 Gitee 镜像更新源的用户，升级后会自动迁移至 **GitCode Releases**；若选择 ClassIsland 分发中心源，则会弹出明确警告（更新将转为上游 ClassIsland）。

</details>

---

## 基础功能一览

> [!TIP]
> 以下基础功能与上游保持一致，日常使用可查阅 [ClassFabric 官方文档](https://cf.ansoukin.top/docs/) 或上游 [ClassIsland 文档](https://docs.classisland.tech)。

- **课表显示与提醒**
  - 清晰展示当天课表与当前正在进行的课程信息。
  - 在上下课等关键时间点发出 [提醒](https://docs.classisland.tech/app/notifications)，自由组合音效、强调特效、语音与置顶样式，打造 [强调提醒](https://docs.classisland.tech/app/notifications#强调提醒)。
  - 自定义隐藏条件，支持临时隐藏与鼠标穿透，不打扰正常授课。
- **课表编辑与管理**
  - 简洁直观的 [档案与课表编辑器](https://cf.ansoukin.top/docs/app/profile/)，支持多周轮换与快速录入时间表。
  - 支持从 Excel 表格、[CSES](https://github.com/SmartTeachCN/CSES) 等来源 [导入课表](https://docs.classisland.tech/app/profile/#%E4%BB%8E%E8%A1%A8%E6%A0%BC%E5%AF%BC%E5%85%A5)，也可导出为 Excel。
  - 支持单日或跨天临时换课、提前预定需要临时启用的课表。
- **个性化与扩展**
  - 通过 [组件](https://docs.classisland.tech/app/basic#组件)（日期、时间、天气简报、倒计日等）自由编排显示内容，支持多行显示、轮播与滚动。
  - 支持插件扩展与主题定制，按班级喜好打造专属外观。
- **实用工具与体验**
  - 通过 [自动化](https://cf.ansoukin.top/docs/app/automation.html) 在指定时间或事件发生时自动执行操作（发送提醒、打开应用/文件/网页等）。
  - 内置[天气](https://docs.classisland.tech/app/advanced#天气)信息、降水提示、6 小时 / 3 天预报与极端天气预警。
  - 支持自动校时、手动对齐铃声、密码保护设置、系统主题色适配、流畅过渡动画与自动更新。

---

## 软件截图

> 截图来自上游 ClassIsland，实际界面请以 ClassFabric 当前版本为准。背景图片来自 [Pixiv@辰暮 sora](https://pixiv.net/artworks/110847880)。

**主界面效果**

![软件截图 - 整体效果](https://res.classisland.tech/screenshots/ClassIsland/Snipaste_2025-03-28_11-47-04.png)

**上课提醒演示**

<video src="https://res.classisland.tech/screenshots/ClassIsland/notifications.mp4" loop label="软件截图 - 上课提醒" autoplay muted></video>

<details>
<summary><strong>展开查看更多界面截图</strong></summary>

### 档案编辑器

**课表编辑**

![软件截图 - 课表编辑](https://res.classisland.tech/screenshots/ClassIsland/1.png)

**时间表编辑**

![软件截图 - 时间表编辑](https://res.classisland.tech/screenshots/ClassIsland/3.png)

**科目编辑**

![软件截图 - 科目编辑](https://res.classisland.tech/screenshots/ClassIsland/4.png)

**预定调课与跨天换课**

![软件截图 - 跨天换课](https://res.classisland.tech/screenshots/ClassIsland/5.png)

![软件截图 - 预定课表](https://res.classisland.tech/screenshots/ClassIsland/6.png)

### 设置界面

**基本设置**

![软件截图 - 应用设置](https://res.classisland.tech/screenshots/ClassIsland/Snipaste_2025-03-29_09-33-56.png)

**组件设置**

![软件截图 - 组件设置](https://res.classisland.tech/screenshots/ClassIsland/Snipaste_2025-03-28_11-47-25.png)

</details>

---

## 开始使用

### 1. 系统与运行环境

- **操作系统**：推荐使用 **Windows 10 或更高版本**。
- **安装版本选择**：
  - `full`（框架依赖版）：体积更小，需先安装 [.NET 10.0 桌面运行时](https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0)。
  - `selfContained`（自包含版）：已内置运行时，解压或安装后即可直接运行，适合不便额外安装运行环境的班级电脑。

> [!WARNING]
> **兼容性提示**
>
> - ClassFabric 与部分会修改窗口材质的窗口美化工具（如 Mica For Everyone）**不兼容**。如需同时使用，请将 ClassFabric 加入这些工具的排除列表。
> - 不建议在低于 Windows 10 的系统上运行。在 Windows 7 中，.NET 运行时会出现**严重的内存泄漏问题**；如仍需使用，请参阅上游指南：[在 Windows 7 中安装 ClassIsland](https://docs.classisland.tech/app/setup#检查系统需求)。

### 2. 下载 ClassFabric

请根据网络环境选择以下**官方下载渠道**（在对应版本的 Assets 中获取安装包）：

- [**GitHub Releases（推荐）**](https://github.com/Ansoukin/ClassFabric/releases/)
- [**GitCode Releases（国内镜像）**](https://gitcode.com/Ansoukin/ClassFabric/releases)

首次安装后，可在软件内按需选择**正式版 / RC / Beta / Alpha** 更新通道并自动接收更新。详细安装步骤亦可参考上游的 [安装指南](https://docs.classisland.tech/app/setup)。

> 提示：上游 [ClassIsland 官网下载页](https://classisland.tech/download) 提供的是 ClassIsland 本体，并非 ClassFabric。

---

## 获取帮助与社区

遇到使用问题时，建议先查阅文档：

- **[ClassFabric 官方文档](https://cf.ansoukin.top/docs/)**（应用内帮助默认入口）
- [ClassIsland 上游文档](https://docs.classisland.tech/app)（基础功能说明同样适用）

需要反馈 Bug、提出建议或与大家交流，欢迎前往以下渠道（QQ 频道与群组为上游 ClassIsland 社区）：

[![GitHub Issues](https://img.shields.io/github/issues-search/Ansoukin/ClassFabric?query=is%3Aopen&style=flat-square&logo=github&label=Issues&color=%233fb950)](https://github.com/Ansoukin/ClassFabric/issues)
[![GitHub Discussions](https://img.shields.io/github/discussions/Ansoukin/ClassFabric?style=flat-square&logo=Github&label=Discussions)](https://github.com/Ansoukin/ClassFabric/discussions)
[![加入 QQ 频道](https://img.shields.io/badge/ClassIsland_QQ_%E9%A2%91%E9%81%93-classisland-%230066cc?style=flat-square&logo=TencentQQ)](https://pd.qq.com/s/grr6qwqwj)
[![加入 QQ 群](https://img.shields.io/badge/ClassIsland_QQ_%E7%BE%A4_1-958840932-%230066cc?style=flat-square&logo=TencentQQ)](https://qm.qq.com/q/4NsDQKiAuQ)
[![加入 QQ 群](https://img.shields.io/badge/ClassIsland_QQ_%E7%BE%A4_2-769582982-%230066cc?style=flat-square&logo=TencentQQ)](https://qm.qq.com/q/MhWCvrk7mu)

如果确定遇到的是 **Bug** 或想提**新功能建议**，可以直接[提交 Issue](https://github.com/Ansoukin/ClassFabric/issues/new/choose)。

---

## 参与翻译

ClassFabric 的界面本地化通过 [Weblate](https://hosted.weblate.org/engage/classfabric/) 协作完成，以简体中文为源语言，现已全面覆盖简体中文、繁體中文与 English。欢迎帮助我们校对措辞、让译文更自然！

<div align="center">

[![ClassFabric 翻译总览](https://hosted.weblate.org/widget/classfabric/open-graph.png)](https://hosted.weblate.org/engage/classfabric/)

[![翻译进度](https://hosted.weblate.org/widget/classfabric/multi-blue.svg)](https://hosted.weblate.org/engage/classfabric/)

</div>

- **在线参与**：前往 [Weblate 项目页](https://hosted.weblate.org/projects/classfabric/) 选择对应组件即可开始翻译或校对。
- **覆盖范围**：已接入全界面共 46 组本地化资源（设置页、档案编辑器、主界面组件、自动化编辑器、向导与提示弹窗等）。
- **同步机制**：译文随源码保存在本仓库 `ClassIsland/Assets/Localization/` 目录下，随版本发布。

---

## 开发与贡献

**主要分支**

- [`master`](https://github.com/Ansoukin/ClassFabric/tree/master) — 发布分支，保存当前稳定版本。 [![Build](https://github.com/Ansoukin/ClassFabric/actions/workflows/build_release.yml/badge.svg?branch=master)](https://github.com/Ansoukin/ClassFabric/actions/workflows/build_release.yml)
- [`V2.2-Mikhail`](https://github.com/Ansoukin/ClassFabric/tree/V2.2-Mikhail) — 当前活跃开发分支（推进 2.2 · Mikhail 系列与 `2.1.1.6` 正式版）。 [![Build](https://github.com/Ansoukin/ClassFabric/actions/workflows/build_release.yml/badge.svg?branch=V2.2-Mikhail)](https://github.com/Ansoukin/ClassFabric/actions/workflows/build_release.yml)

**参与方式**

- **贡献指南**：提 Issue、改文案或发起 PR 前请先阅读 [CONTRIBUTING.md](CONTRIBUTING.md)（包含分支与四级发布流程、品牌边界与本地构建说明）。
- **本地构建**：可配合上游文档[配置开发环境](https://docs.classisland.tech/dev/get-started/development.html)，提交 PR 至 [Ansoukin/ClassFabric](https://github.com/Ansoukin/ClassFabric/pulls)。对上游同样有价值的改动，我们也会择机整理后反馈给上游。
- **结构导览**：可通过 DeepWiki 快速了解仓库结构：[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/Ansoukin/ClassFabric)

---

## 致谢

<!-- ALL-CONTRIBUTORS-BADGE:START - Do not remove or modify this section -->
[![All Contributors](https://img.shields.io/badge/all_contributors-53-orange.svg?style=flat-square)](#contributors-)
<!-- ALL-CONTRIBUTORS-BADGE:END -->

上游项目 ClassIsland 受到 [DuguSand/class_form](https://github.com/DuguSand/class_form) 的启发而开发。

感谢以下同学为 ClassIsland 及本项目的开发提供支持（[✨](https://allcontributors.org/docs/zh-cn/emoji-key)）：

<!-- autocorrect-disable -->
<!-- ALL-CONTRIBUTORS-LIST:START - Do not remove or modify this section -->
<!-- prettier-ignore-start -->
<!-- markdownlint-disable -->
<table>
  <tbody>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/HelloWRC"><img src="https://avatars.githubusercontent.com/u/55006226?v=4?s=100" width="100px;" alt="HelloWRC"/><br /><sub><b>HelloWRC</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=HelloWRC" title="Code">💻</a> <a href="#design-HelloWRC" title="Design">🎨</a> <a href="https://github.com/Ansoukin/ClassFabric/commits?author=HelloWRC" title="Documentation">📖</a> <a href="#ideas-HelloWRC" title="Ideas, Planning, & Feedback">🤔</a> <a href="#maintenance-HelloWRC" title="Maintenance">🚧</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Doctor-yoi"><img src="https://avatars.githubusercontent.com/u/106463935?v=4?s=100" width="100px;" alt="Doctor-yoi"/><br /><sub><b>Doctor-yoi</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Doctor-yoi" title="Code">💻</a> <a href="#question-Doctor-yoi" title="Answering Questions">💬</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://www.jiangyin14.top/"><img src="https://avatars.githubusercontent.com/u/106649516?v=4?s=100" width="100px;" alt="姜胤"/><br /><sub><b>姜胤</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=jiangyin14" title="Documentation">📖</a> <a href="#ideas-jiangyin14" title="Ideas, Planning, & Feedback">🤔</a> <a href="https://github.com/Ansoukin/ClassFabric/issues?q=author%3Ajiangyin14" title="Bug reports">🐛</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Ansoukin"><img src="https://github.com/Ansoukin.png?size=100" width="100px;" alt="Ansoukin"/><br /><sub><b>Ansoukin</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Ansoukin" title="Code">💻</a> <a href="#ideas-Ansoukin" title="Ideas, Planning, & Feedback">🤔</a> <a href="#maintenance-Ansoukin" title="Maintenance">🚧</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://fossa.com/"><img src="https://avatars.githubusercontent.com/u/29791463?v=4?s=100" width="100px;" alt="fossabot"/><br /><sub><b>fossabot</b></sub></a><br /><a href="#infra-fossabot" title="Infrastructure (Hosting, Build-Tools, etc)">🚇</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://allcontributors.org/"><img src="https://avatars.githubusercontent.com/u/46410174?v=4?s=100" width="100px;" alt="All Contributors"/><br /><sub><b>All Contributors</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=all-contributors" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/TV-ZHU"><img src="https://avatars.githubusercontent.com/u/88492699?v=4?s=100" width="100px;" alt="DSZDev"/><br /><sub><b>DSZDev</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=TV-ZHU" title="Documentation">📖</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/LiuYan-xwx"><img src="https://avatars.githubusercontent.com/u/66517348?v=4?s=100" width="100px;" alt="流焰xwx"/><br /><sub><b>流焰xwx</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=LiuYan-xwx" title="Documentation">📖</a> <a href="https://github.com/Ansoukin/ClassFabric/commits?author=LiuYan-xwx" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/TuanZiGit"><img src="https://avatars.githubusercontent.com/u/46892455?v=4?s=100" width="100px;" alt="团子"/><br /><sub><b>团子</b></sub></a><br /><a href="#example-TuanZiGit" title="Examples">💡</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://www.gusui.site/"><img src="https://avatars.githubusercontent.com/u/170245818?v=4?s=100" width="100px;" alt="吕璟辰"/><br /><sub><b>吕璟辰</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=GusuiCommunity" title="Documentation">📖</a> <a href="#promotion-GusuiCommunity" title="Promotion">📣</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/jizilin6732"><img src="https://avatars.githubusercontent.com/u/162853646?v=4?s=100" width="100px;" alt="jizilin6732"/><br /><sub><b>jizilin6732</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=jizilin6732" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://www.khyan.top/"><img src="https://avatars.githubusercontent.com/u/56215525?v=4?s=100" width="100px;" alt="clover_yan"/><br /><sub><b>clover_yan</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=clover-yan" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/DryIce-cc"><img src="https://avatars.githubusercontent.com/u/165131008?v=4?s=100" width="100px;" alt="干冰DryIce"/><br /><sub><b>干冰DryIce</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=DryIce-cc" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/RoboMico"><img src="https://avatars.githubusercontent.com/u/59791306?v=4?s=100" width="100px;" alt="RoboMico"/><br /><sub><b>RoboMico</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=RoboMico" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/user111192"><img src="https://avatars.githubusercontent.com/u/67212831?v=4?s=100" width="100px;" alt="user111192"/><br /><sub><b>user111192</b></sub></a><br /><a href="#example-user111192" title="Examples">💡</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://lyrin-owo.top/"><img src="https://avatars.githubusercontent.com/u/141834038?v=4?s=100" width="100px;" alt="零音LyRin"/><br /><sub><b>零音LyRin</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=LyRin-owo" title="Documentation">📖</a> <a href="#promotion-LyRin-owo" title="Promotion">📣</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://lipoly.ink"><img src="https://avatars.githubusercontent.com/u/110595296?v=4?s=100" width="100px;" alt="LiPolymer"/><br /><sub><b>LiPolymer</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=LiPolymer" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://www.mczhiguang.icoc.me/"><img src="https://avatars.githubusercontent.com/u/53519310?v=4?s=100" width="100px;" alt="Amiya"/><br /><sub><b>Amiya</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=mcAmiya" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://xiaowuap.com"><img src="https://avatars.githubusercontent.com/u/44547885?v=4?s=100" width="100px;" alt="Enzo Wu"/><br /><sub><b>Enzo Wu</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=xiaowuap" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://itshenryz.com"><img src="https://avatars.githubusercontent.com/u/58730749?v=4?s=100" width="100px;" alt="itsHenry"/><br /><sub><b>itsHenry</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=itsHenry35" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://blog.tsxc.xyz"><img src="https://avatars.githubusercontent.com/u/94750616?v=4?s=100" width="100px;" alt="星澜曦光"/><br /><sub><b>星澜曦光</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=tsxc-github" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/kaokao221"><img src="https://avatars.githubusercontent.com/u/88539021?v=4?s=100" width="100px;" alt="kaokao221"/><br /><sub><b>kaokao221</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=kaokao221" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/AWDNDWindowsXP"><img src="https://avatars.githubusercontent.com/u/132193112?v=4?s=100" width="100px;" alt="爱玩电脑的WindowsXP"/><br /><sub><b>爱玩电脑的WindowsXP</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=AWDNDWindowsXP" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/FengzihangCode"><img src="https://avatars.githubusercontent.com/u/91676896?v=4?s=100" width="100px;" alt="DannyFeng"/><br /><sub><b>DannyFeng</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=FengzihangCode" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/garyxxxx2021"><img src="https://avatars.githubusercontent.com/u/106256371?v=4?s=100" width="100px;" alt="garyxxxx2021"/><br /><sub><b>garyxxxx2021</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=garyxxxx2021" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/wjj-8283"><img src="https://avatars.githubusercontent.com/u/82750345?v=4?s=100" width="100px;" alt="wjj"/><br /><sub><b>wjj</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=wjj-8283" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/diann34"><img src="https://avatars.githubusercontent.com/u/95152427?v=4?s=100" width="100px;" alt="Nikoa"/><br /><sub><b>Nikoa</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=diann34" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Griseo-bh3rd"><img src="https://avatars.githubusercontent.com/u/121101691?v=4?s=100" width="100px;" alt="【繁星】格蕾修"/><br /><sub><b>【繁星】格蕾修</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Griseo-bh3rd" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/sjzyQwQ"><img src="https://avatars.githubusercontent.com/u/68456645?v=4?s=100" width="100px;" alt="Misaka10072"/><br /><sub><b>Misaka10072</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=sjzyQwQ" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/HuYihe2008"><img src="https://avatars.githubusercontent.com/u/76118866?v=4?s=100" width="100px;" alt="JamYido"/><br /><sub><b>JamYido</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=HuYihe2008" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://cszj.wang/"><img src="https://avatars.githubusercontent.com/u/41245552?v=4?s=100" width="100px;" alt="吕舒君"/><br /><sub><b>吕舒君</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Lvshujun0918" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/tlnkmc"><img src="https://avatars.githubusercontent.com/u/122972130?v=4?s=100" width="100px;" alt="Mux_Yang"/><br /><sub><b>Mux_Yang</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=tlnkmc" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://www.pizero.top/"><img src="https://avatars.githubusercontent.com/u/71167373?v=4?s=100" width="100px;" alt="Pizero"/><br /><sub><b>Pizero</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=pizeroLOL" title="Code">💻</a> <a href="#platform-pizeroLOL" title="Packaging/porting to new platform">📦</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/lrsgzs"><img src="https://avatars.githubusercontent.com/u/99574908?v=4?s=100" width="100px;" alt="lrs2187"/><br /><sub><b>lrs2187</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=lrsgzs" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://im.baiyao105.top/"><img src="https://avatars.githubusercontent.com/u/121741105?v=4?s=100" width="100px;" alt="白杳"/><br /><sub><b>白杳</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=baiyao105" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Pulsar33550336"><img src="https://avatars.githubusercontent.com/u/226428598?v=4?s=100" width="100px;" alt="Pulsar"/><br /><sub><b>Pulsar</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Pulsar33550336" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://blog.lao-shui.top/"><img src="https://avatars.githubusercontent.com/u/79132480?v=4?s=100" width="100px;" alt="LaoShui"/><br /><sub><b>LaoShui</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=laoshuikaixue" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/windflag-studio"><img src="https://avatars.githubusercontent.com/u/143715287?v=4?s=100" width="100px;" alt="Ivan"/><br /><sub><b>Ivan</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=windflag-studio" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/denglihong2007"><img src="https://avatars.githubusercontent.com/u/98096191?v=4?s=100" width="100px;" alt="denglihong2007"/><br /><sub><b>denglihong2007</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=denglihong2007" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/unDefFtr"><img src="https://avatars.githubusercontent.com/u/83688818?v=4?s=100" width="100px;" alt="谭麒峰"/><br /><sub><b>谭麒峰</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=unDefFtr" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/IsHPDuwu"><img src="https://avatars.githubusercontent.com/u/120182813?v=4?s=100" width="100px;" alt="HPD HE"/><br /><sub><b>HPD HE</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=IsHPDuwu" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://yusancky.github.io/"><img src="https://avatars.githubusercontent.com/u/83524927?v=4?s=100" width="100px;" alt="yusancky"/><br /><sub><b>yusancky</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=yusancky" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/oldernewbee"><img src="https://avatars.githubusercontent.com/u/209997500?v=4?s=100" width="100px;" alt="oldernewbee"/><br /><sub><b>oldernewbee</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=oldernewbee" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Hongbro886"><img src="https://avatars.githubusercontent.com/u/185684679?v=4?s=100" width="100px;" alt="Hongbro886"/><br /><sub><b>Hongbro886</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Hongbro886" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://xfyweb.cn/home"><img src="https://avatars.githubusercontent.com/u/194925706?v=4?s=100" width="100px;" alt="xfy2412"/><br /><sub><b>xfy2412</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=xfy2412" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Chineseshuaji"><img src="https://avatars.githubusercontent.com/u/173371838?v=4?s=100" width="100px;" alt="SyntaxError"/><br /><sub><b>SyntaxError</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Chineseshuaji" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/OutHimic"><img src="https://avatars.githubusercontent.com/u/136602369?v=4?s=100" width="100px;" alt="OutHimic"/><br /><sub><b>OutHimic</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=OutHimic" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/wan-an-zz"><img src="https://avatars.githubusercontent.com/u/158546327?v=4?s=100" width="100px;" alt="晚安"/><br /><sub><b>晚安</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=wan-an-zz" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Akiyama-Mizuki-44"><img src="https://avatars.githubusercontent.com/u/63501294?v=4?s=100" width="100px;" alt="Lewis Hamilton"/><br /><sub><b>Lewis Hamilton</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Akiyama-Mizuki-44" title="Code">💻</a></td>
    </tr>
    <tr>
      <td align="center" valign="top" width="14.28%"><a href="http://jbyc.cc"><img src="https://avatars.githubusercontent.com/u/177214309?v=4?s=100" width="100px;" alt="Jbyccc"/><br /><sub><b>Jbyccc</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Braydenccc" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/Victory-Aogu"><img src="https://avatars.githubusercontent.com/u/294148985?v=4?s=100" width="100px;" alt="TZ^"/><br /><sub><b>TZ^</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=Victory-Aogu" title="Documentation">📖</a></td>
      <td align="center" valign="top" width="14.28%"><a href="http://winddrift.top"><img src="https://avatars.githubusercontent.com/u/115442729?v=4?s=100" width="100px;" alt="浮笙-WindDrift"/><br /><sub><b>浮笙-WindDrift</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=WindDrift" title="Code">💻</a></td>
      <td align="center" valign="top" width="14.28%"><a href="https://github.com/HickoryTrail"><img src="https://avatars.githubusercontent.com/u/80823417?v=4?s=100" width="100px;" alt="HickoryTrail"/><br /><sub><b>HickoryTrail</b></sub></a><br /><a href="https://github.com/Ansoukin/ClassFabric/commits?author=HickoryTrail" title="Code">💻</a></td>
    </tr>
  </tbody>
</table>

<!-- markdownlint-restore -->
<!-- prettier-ignore-end -->

<!-- ALL-CONTRIBUTORS-LIST:END -->
<!-- autocorrect-enable -->
<!--markdownlint-disable MD001 MD033 MD041 MD051-->

本项目使用了[这些第三方库和框架](./doc/Dependencies.md)。

感谢 [JetBrains](https://www.jetbrains.com.cn/) 为本项目的开发人员提供的[开源开发许可证](https://www.jetbrains.com.cn/community/opensource/)。

感谢 [Weblate](https://weblate.org/) 提供的免费翻译平台。

更详细的致谢信息请在[【应用设置】→【关于 ClassFabric】](classisland://app/settings/about)界面中查看。

---

## 服务支持

<p>
  <a href="https://qvps.top"><img alt="qvps.top" src="https://www.qvps.top/assets/logo-mark.svg?v=7d2eedfd" width="32" align="absmiddle" /></a>
  &nbsp;由 <a href="https://qvps.top">qvps.top</a> 为本项目提供云服务器支持。
</p>

---

## 隐私政策与许可证

- **隐私政策**：请参阅 [隐私政策](./doc/Privacy.md)。
- **LGPL-3.0**：以下组件基于 GNU Lesser General Public License v3.0 获得许可：
  - [ClassIsland.PluginSdk](ClassIsland.PluginSdk)
  - [ClassIsland.Core](ClassIsland.Core)
  - [ClassIsland.Shared.IPC](ClassIsland.Shared.IPC)
  - [ClassIsland.Shared](ClassIsland.Shared)
- **GPL-3.0**：本项目的其余部分（包括但不限于应用本体）基于 [GNU General Public License v3.0](LICENSE.txt) 获得许可。

---

<div align="center">

如果这个项目对您有帮助，欢迎点亮 Star ⭐

</div>
