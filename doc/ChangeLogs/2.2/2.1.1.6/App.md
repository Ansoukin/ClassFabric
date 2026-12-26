# ClassFabric 2.1.1.6 · MikHail（米哈伊尔）

距离上一个正式版（KapoKali 世代）发布，转眼已过去近四个月。历经六个预览与候选版本的沉淀打磨，**ClassFabric 2.1.1.6「MikHail（米哈伊尔）」正式版**在 2026 年的尾声如约而至。

这四个月里，我们没有盲目堆砌噱头，而是沉下心把教室一线最在意的几块拼图一块块补齐——从零重构的国际化（i18n）与现代上手向导、不打断课堂的后台静默更新与 WebDAV 云端备份、更好用的第四代自动化与原生系统工具，以及针对教室大屏长期稳定性的彻底治理。愿这份跨年更新，为「MikHail」这一阶段画上一个扎实而体面的句号。

> [!NOTE]
> 本版本是「MikHail（米哈伊尔）」系列的收官正式版，完整汇聚了 `2.1.1.1` 至 `2.1.1.6-rc.1` 及收尾阶段的全部新特性与稳定性修复，推荐所有正式版与预览版用户升级。下一版本 `2.1.1.7` 起将开启全新「SoulGlad（苏乐达）」生态篇章，感谢上游 ClassIsland、Sentry 以及每一位测试反馈者的陪伴与支持！

> [!WARNING]
> 自动化「系统工具」现已原生内置（行动与触发器 ID 沿用原插件值）。若此前手动安装过 SystemTools 插件，请先卸载该插件后再升级，以免因 ID 冲突报错；未安装过该插件的用户不受影响。

> [!IMPORTANT]
> 自 `2.1.1.4` 起引入的旧版数据目录（`%APPDATA%\ClassFabric`）与 `classfabric://` 协议过渡迁移机制将于 `2.1.1.7` 移除。仍在使用 `2.1.1.4` 以下版本的用户请尽快升级至本版本（升级前建议先备份旧数据目录），以免后续无法自动迁移配置。

## 🚀 新增功能与优化

### 国际化（i18n）与全新上手体验

- 【国际化（i18n）】完整落地应用级多语言国际化架构，原生支持简体中文、繁體中文与 English，覆盖全部设置页、档案编辑器、主界面组件、自动化编辑器与各类提示弹窗；同步新增繁体中文预置档案模板，并接入 Weblate 社区翻译协作平台（[ccbb1f7](https://github.com/Ansoukin/ClassFabric/commit/ccbb1f7de63cf30c6635c101e70f02ae14ffb7b4)、[01dad18](https://github.com/Ansoukin/ClassFabric/commit/01dad18c46078f68412d78b36e4ee498f3eeded2)、[68cccb7](https://github.com/Ansoukin/ClassFabric/commit/68cccb77043564a8813a142c6d521a23e769532d)、[d29b161](https://github.com/Ansoukin/ClassFabric/commit/d29b161ce83fec080e98829863017d8d19024de0)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【首次向导】重做现代化 OOBE 配置向导，支持向导内实时热切换语言与原生矢量动效，新装教室大屏几步即可完成初始化（[e33b69e](https://github.com/Ansoukin/ClassFabric/commit/e33b69eade74caaf10b342e5deedc3bc6b8cf942)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置与文档】设置窗口新增全局搜索与精准定位（[d23aa85](https://github.com/Ansoukin/ClassFabric/commit/d23aa85e04b1527e7f46d8d2f7292019649f71be)）；重做响应式关于页（[7cad73b](https://github.com/Ansoukin/ClassFabric/commit/7cad73b1d4d54fb2fab16a27025e46292dc040b9)）；重构插件市场详情页并支持媒体轮播（[3edb5ae](https://github.com/Ansoukin/ClassFabric/commit/3edb5ae890df7ea11ed787751efe79307f0eaa96)）；应用内帮助入口统一接入 [ClassFabric 官方文档站](https://cf.ansoukin.top/docs)（[6e6c0f3](https://github.com/Ansoukin/ClassFabric/commit/6e6c0f3d17b9b672d582d6d7a0d1af6039ad2bb2)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【视觉与提醒】升级至 Avalonia 12.1.4，新增 Rectangles 主题、提醒特效框架、可滑消 Toast、手势抽屉及壁纸/屏幕取色（[02ffacb](https://github.com/Ansoukin/ClassFabric/commit/02ffacb175b0c275055a6159a6ed5d6a42b64b61)、[24422da](https://github.com/Ansoukin/ClassFabric/commit/24422dae8d581156e7990ee9180bfb508d2028b7)、[475f206](https://github.com/Ansoukin/ClassFabric/commit/475f2062a5663960c5ba1552dfcd4d151791a3a1)、[68a2512](https://github.com/Ansoukin/ClassFabric/commit/68a2512f9d56558b60faa165228e80767d4b7c04)）by [**@HelloWRC**](https://github.com/HelloWRC)；并将 PixelFlow 与 FancyAnima 提醒特效原生整合进主程序（[cd48d5f](https://github.com/Ansoukin/ClassFabric/commit/cd48d5f9203bc5085d6dd906f84fa0ee14c28de5)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 不打扰课堂的运维：无感更新与云端备份

- 【静默更新与上课禁装】安装版升级改为 Inno Setup 后台无感静默安装并在完成后自动拉起新版，告别弹窗打断教学；同时立下强制保护规则——**正在上课时禁止安装更新包**（检查与下载照常进行），开启自动安装后将在课间自动补装（[db5f9c7](https://github.com/Ansoukin/ClassFabric/commit/db5f9c73cf5e8c0f488df72e8201d175e95f76ee)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新体系】启用 正式版 / 候选版（RC）/ 测试版（Beta）/ 开发预览版（Alpha） 四级更新通道，国内镜像源切换为 GitCode Releases；取消应用内嵌打包历史日志，改为从在线更新源按需拉取（复用缓存与 ETag、支持断网缓存兜底），并采用原生卡片化结构渲染（[87a88d6](https://github.com/Ansoukin/ClassFabric/commit/87a88d6a996e052b1f28bbe9aa098825561da092)、[dafcd35](https://github.com/Ansoukin/ClassFabric/commit/dafcd356bc4a9c07b9b8e7f2506352fa6b157110)、[2d795f7](https://github.com/Ansoukin/ClassFabric/commit/2d795f786369fffe934e052a6f01c66d1e285ce7)、[db5f9c7](https://github.com/Ansoukin/ClassFabric/commit/db5f9c73cf5e8c0f488df72e8201d175e95f76ee)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【云端备份】新增 WebDAV 云端备份与恢复，在「设置 → 存储」提供完整的连接配置、备份与带自动回滚保护的冷恢复管理（[a9a6ce8](https://github.com/Ansoukin/ClassFabric/commit/a9a6ce8d63065f616640f71654eefe04946d501a)、[513a95d](https://github.com/Ansoukin/ClassFabric/commit/513a95db56fb7e6f09861d105df3d338e7ac3bd9)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【系统运维】支持以管理员身份开机自启动（[5a9b533](https://github.com/Ansoukin/ClassFabric/commit/5a9b5334820b348a44c276d2010e79b9afd9a9d3)）；时间服务器支持下拉选择预置源并在同步失败时自动轮询容灾（[af66d08](https://github.com/Ansoukin/ClassFabric/commit/af66d08c571e0e7ef40b228156e5f0ff6cdb74b4)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 第四代自动化与原生系统工具

- 【系统工具内置】原生内置 37 项「系统工具」行动（模拟操作、显示、电源、文件、个性化、媒体等）与全局热键、USB 接入、长时间未操作等触发器，命令行动支持权限不足时智能提权（[756723b](https://github.com/Ansoukin/ClassFabric/commit/756723b28a590d74303edbb2b6b7474aa4d76b60)、[ab6d358](https://github.com/Ansoukin/ClassFabric/commit/ab6d3588f5e9effb97f562cccc5f76fcc6d71638)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【第四代编辑器】行动与触发器选择面板升级为全屏分组卡片选择器；翻新 Cron 定时、收到信号、Uri 调用、特定时间点前、广播信号、删除文件、切换壁纸与「高级计时关机」（支持无人操作检测与超 1 小时倒计时显示）等核心编辑器（[8bb24ff](https://github.com/Ansoukin/ClassFabric/commit/8bb24ff2a52b1c07e673e85d4e5dc841932bdc43)、[7761633](https://github.com/Ansoukin/ClassFabric/commit/7761633fcdd4d4aadf2dd10a94d400162b95c6cb)、[ddb36c7](https://github.com/Ansoukin/ClassFabric/commit/ddb36c7a25c564c724a872f70bacee4ed30f6631)、[a7d33fe](https://github.com/Ansoukin/ClassFabric/commit/a7d33feef24428cec294781ffd12e1ca1f14c8c9)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 课表、天气与日常细节打磨

- 【天气】支持多天气数据源与失败自动回退，接入和风天气并提供可视化 API 用量限制（[4b92e3f](https://github.com/Ansoukin/ClassFabric/commit/4b92e3f937b3c1f29c79a9ec45a088993502040b)、[25d3280](https://github.com/Ansoukin/ClassFabric/commit/25d3280c3c61f7709d78fbefd8ad481791d6d12f)、[8b765f3](https://github.com/Ansoukin/ClassFabric/commit/8b765f3af6d07146e21f1480e6be1d27901b2636)）；新增「同时显示天气文字」开关（默认关闭），在任意图标包旁同步显示文字说明，告别看不懂纯图标的困扰（[5ebe927](https://github.com/Ansoukin/ClassFabric/commit/5ebe9270613566750e10d283a0b0b8eeff146e1b)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【课表与档案】科目支持主题色、图标与上课地点并在课表组件与上课提醒中展示；日程课表支持调课、禁用、临时覆盖与手势缩放，时间启用规则支持排除与附加特定日期（[49a5a86](https://github.com/Ansoukin/ClassFabric/commit/49a5a86eee778e3451501867ae8de147859d4a85)、[8cf88d7](https://github.com/Ansoukin/ClassFabric/commit/8cf88d72f23bfdfd36830fe50e8c43c5621bee5c)、[30c5858](https://github.com/Ansoukin/ClassFabric/commit/30c5858d20937f0c664da882558ab91e7af2ef70)、[4fe5954](https://github.com/Ansoukin/ClassFabric/commit/4fe595418cb574fb3094a0f6c37307e80e39aa99)）by [**@HelloWRC**](https://github.com/HelloWRC)

## 🐛 重点 Bug 修复

- 【大屏流畅度】根治电子大屏长时间运行后拖拽调整设置窗口严重滞后、不跟手的顽疾（[fc8c440](https://github.com/Ansoukin/ClassFabric/commit/fc8c440ddf15f02849b19525bb49f6c4a5813704)、[453b6d6](https://github.com/Ansoukin/ClassFabric/commit/453b6d68d9e03a758923eaebbb82adc7d1b1a9f4)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化可靠性】定时触发器改由主时钟驱动，根除电脑休眠唤醒后的触发盲区，同时修复时间偏移重复触发、超长等待溢出与高级计时关机偶发阻塞（[9b69a82](https://github.com/Ansoukin/ClassFabric/commit/9b69a82d56f0b7f58a6272d90ede6d7a1d2a88bc)、[df81b02](https://github.com/Ansoukin/ClassFabric/commit/df81b0239d2eb8f2e6ee11d691f8d038bbe5471e)、[b806560](https://github.com/Ansoukin/ClassFabric/commit/b806560a4f4b130694076ef611a550f10609c145)、[f19e8bf](https://github.com/Ansoukin/ClassFabric/commit/f19e8bf1d140ba5067fe70013cdaec135bbc3450)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【安装与快捷方式】修正开机自启、开始菜单与桌面快捷方式文件名为 `ClassFabric.lnk` 并自动清理历史残留，消除开始菜单「最近添加」旧名条目（[2097b7e](https://github.com/Ansoukin/ClassFabric/commit/2097b7e9ecb07da5d40f180aaac54b142a2ab336)）；安装程序覆盖升级后自动清扫旧版本目录（[430bffd](https://github.com/Ansoukin/ClassFabric/commit/430bffd0edbefcfc2beeaf8f126972e9fb9aa964)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【云备份与恢复】补全 WebDAV 恢复的回滚快照、重试超时、防覆盖与归档校验，并在「完全重置应用」时一并清理凭据与待恢复标记（[b8df9c6](https://github.com/Ansoukin/ClassFabric/commit/b8df9c6092c54a893fcf93625c33e63f4e874013)、[b558743](https://github.com/Ansoukin/ClassFabric/commit/b5587431717c415d6f6730acc6aeb1a83acb3a90)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件、主题与天气】修复社区插件装载、主题实时重载、和风天气源异常、天气源空数据覆盖旧值及切换主题后天气数值消失等问题（[c440d06](https://github.com/Ansoukin/ClassFabric/commit/c440d06a14ae4f64c7ff510888ad99c7a8ab9352)、[ff1d333](https://github.com/Ansoukin/ClassFabric/commit/ff1d3338327b5f10ac23fbfae0aad50f8fc2fc30)、[2d3d575](https://github.com/Ansoukin/ClassFabric/commit/2d3d5750f3bdd662697a7baaecd27a73bea860b6)、[aeccc65](https://github.com/Ansoukin/ClassFabric/commit/aeccc65abe7de00a31b56be9d67df9950beb0c4d)、[b19d0d1](https://github.com/Ansoukin/ClassFabric/commit/b19d0d151b861d49492370775bc7fcce1ba7cabf)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【稳定性与界面】修复视图与流泄漏、EdgeTTS 无法朗读、字体列表崩溃、关于页贡献者加载失败、吸顶标题栏遮挡、自动化须知标题重叠以及多处英文译文与窄列按钮截断问题（[dff09a7](https://github.com/Ansoukin/ClassFabric/commit/dff09a76e7bda6794dfaef81e60367ad9bdf50fc)、[f98ef49](https://github.com/Ansoukin/ClassFabric/commit/f98ef493d7e25c259f8947c991f66af49e85d9c0)、[2731629](https://github.com/Ansoukin/ClassFabric/commit/273162985976719b0767de224bd682cf11b9b7d7)、[9ae7122](https://github.com/Ansoukin/ClassFabric/commit/9ae712285793515c382b9d353b5ecebeb875b422)、[f7c0ada](https://github.com/Ansoukin/ClassFabric/commit/f7c0ada437a2b08ef7c9d73d945cfcc060e21f91)、[e92b60e](https://github.com/Ansoukin/ClassFabric/commit/e92b60ebf8feb72d6f019fd4dccacf73d093f68e)、[79759ac](https://github.com/Ansoukin/ClassFabric/commit/79759aca4908f87a6e141d34653baa886974f3ee)）by [**@HelloWRC**](https://github.com/HelloWRC)、[**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 架构与其它变更

- 【生态兼容】工程实名回归 `ClassIsland.*` 并移除插件兼容垫片，直接原生兼容上游社区插件市场，同时保留 `ClassFabric` 用户可见品牌体验（[94e34b5](https://github.com/Ansoukin/ClassFabric/commit/94e34b54b4b8701fc04788359c85ffc1c050f17d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【工程与构建】引入 Blob 资产系统、拆分重构应用启动与核心服务流程，并完善双轨 SemVer 预发布打包链路（[4f9d228](https://github.com/Ansoukin/ClassFabric/commit/4f9d22809e32db19677010223a0a53be10e28133)、[973608d](https://github.com/Ansoukin/ClassFabric/commit/973608d3906a6fe107fc704b283af8fdb72228d5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【社区与致谢】完善 README、重写贡献指南与发布路线、更新隐私政策，并正式加入 Sentry 开源公益赞助鸣谢（[4843395](https://github.com/Ansoukin/ClassFabric/commit/484339575228ab3b5fd7a3d0e886f9b69958136a)、[eacdd48](https://github.com/Ansoukin/ClassFabric/commit/eacdd48623ef7b2ac6d5a71ac672d13eb6c74de5)、[567f038](https://github.com/Ansoukin/ClassFabric/commit/567f038fae71956c54e5fbeacf5aa8d1fd3db82f)）by [**@Ansoukin**](https://github.com/Ansoukin)
