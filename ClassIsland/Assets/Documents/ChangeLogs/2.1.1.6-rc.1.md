# ClassFabric 2.2 - Mikhail（米哈伊尔） 2.1.1.6-rc.1

这是 ClassFabric 2.2 “Mikhail（米哈伊尔）”的 2.1.1.6 首个候选发布版本（Release Candidate 1），也是 ClassFabric 历史上规模最大的一次版本更新，将作为首个次世代正式版 2.1.1.6 的发布前最终验收版本，准备取代旧时代的 2.1.0.1。本版本起正式启用 Alpha / Beta / RC / 正式版 四级更新通道，并全面完成全界面三语多语言化、第四代自动化编辑器翻新、GitCode 国内镜像更新源、官方文档站接入以及电子大屏长时间运行后窗口拖拽卡顿的底层根治。

> [!NOTE]
> 本版本为 Release Candidate（候选发布版），核心功能已全部冻结并完成首轮实机验收，稳定性已接近正式版。但仍建议在公开课、录播课、重要考试等关键场合使用前先行测试；若发现任何问题，欢迎随时反馈以便在 2.1.1.6 正式版发布前修复。

> [!IMPORTANT]
> 自 2.1.1.4 起引入的旧版数据目录迁移脚本将在 2.1.1.7 移除，届时 2.1.1.4 以下版本将无法自动迁移到新版数据目录。请尽快升级至本版本或更高版本，以免旧版数据目录无法自动搬迁。

## 🚀 新增功能与优化

### 全界面三语多语言与翻译生态

- 【多语言】完成 ClassFabric 全项目三语本地化（简体中文 / 繁體中文 / English），覆盖全部设置页、档案编辑窗口、主视图与各类弹窗、全部应用内控件与自动化编辑器、ClassIsland.Core 公共共享控件、内置组件/提醒/自动化注册项以及更新、天气、插件、集控、档案迁移等运行时服务提示，累计建成 47 组资源、3,582 个词条键（[ccbb1f7](https://github.com/Ansoukin/ClassFabric/commit/ccbb1f7de63cf30c6635c101e70f02ae14ffb7b4)、[16f6877](https://github.com/Ansoukin/ClassFabric/commit/16f68771a015c1e96b7cde9838d03b388d6879db)、[56bafe9](https://github.com/Ansoukin/ClassFabric/commit/56bafe95117adfee0318eeaad8a2410d2ac94e47)、[fffdff5](https://github.com/Ansoukin/ClassFabric/commit/fffdff5266b93a5c0e3bb4d0962a1bc06de2b78c)、[759a106](https://github.com/Ansoukin/ClassFabric/commit/759a106eb34aabcdb0e4bcfa927ba76c69bcc3dd)、[b68c123](https://github.com/Ansoukin/ClassFabric/commit/b68c1230dcee55b40128dcd20acb68e3ef51e361)、[01dad18](https://github.com/Ansoukin/ClassFabric/commit/01dad18c46078f68412d78b36e4ee498f3eeded2)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【档案】新增繁体中文默认预置档案模板（default.zh-Hant.json），繁体中文界面新建档案时自动按当前界面文化加载对应学科与课表群组名称（[68cccb7](https://github.com/Ansoukin/ClassFabric/commit/68cccb77043564a8813a142c6d521a23e769532d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【翻译】将常规设置页与 README 的翻译协作入口全面迁移至 Weblate，采用官方矢量图标与原生跳转按钮（[b16e0e9](https://github.com/Ansoukin/ClassFabric/commit/b16e0e9d90209f1ea2d9d62bdafc8451df152725)、[d29b161](https://github.com/Ansoukin/ClassFabric/commit/d29b161ce83fec080e98829863017d8d19024de0)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 更新通道、版本号体系与镜像源

- 【更新】正式引入四段 SemVer 预发布版本体系与 正式版 / 候选版（RC）/ 测试版（Beta）/ 开发预览版（Alpha） 四级递进更新通道，RC / Beta / Alpha 预发布用户可在正式版推出后无缝升级转正，老预览通道用户自动平滑衔接 by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】将国内镜像更新源从受限的 Gitee 全面切换为 GitCode Releases，移除旧 Gitee 同步工作流，历史配置了 Gitee 源的用户自动迁移至 GitCode（[dafcd35](https://github.com/Ansoukin/ClassFabric/commit/dafcd356bc4a9c07b9b8e7f2506352fa6b157110)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 第四代自动化与高级计时关机

- 【自动化】推进第四代自动化编辑器卡片体系（CardKit）基建升级，全面翻新定时触发（Cron）、收到信号、Uri 调用、特定时间点前、广播信号、计时关机、删除文件与切换壁纸等多项触发器与行动编辑器（[7761633](https://github.com/Ansoukin/ClassFabric/commit/7761633fcdd4d4aadf2dd10a94d400162b95c6cb)、[b8ae58e](https://github.com/Ansoukin/ClassFabric/commit/b8ae58e4dc1dbd5e6046f05c24c3b34fe375974e)、[ddb36c7](https://github.com/Ansoukin/ClassFabric/commit/ddb36c7a25c564c724a872f70bacee4ed30f6631)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】全面翻新「高级计时关机」：支持配置无人操作时是否自动关机、改用与主界面风格一致的自定义弹窗外观，并优化超过 1 小时时的倒计时时间格式显示（[a7d33fe](https://github.com/Ansoukin/ClassFabric/commit/a7d33feef24428cec294781ffd12e1ca1f14c8c9)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 界面与文档站

- 【设置】全新重做关于页视觉与响应式排版布局（[7cad73b](https://github.com/Ansoukin/ClassFabric/commit/7cad73b1d4d54fb2fab16a27025e46292dc040b9)、[1da930c](https://github.com/Ansoukin/ClassFabric/commit/1da930ce59da9cfc35bdc03d93e84bd8a0901521)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【文档】应用内所有帮助文档入口统一指向全新上线的 ClassFabric 官方文档站（https://cf.ansoukin.top/docs）（[6e6c0f3](https://github.com/Ansoukin/ClassFabric/commit/6e6c0f3d17b9b672d582d6d7a0d1af6039ad2bb2)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【界面】根治应用长时间运行后拖拽调整设置窗口大小严重滞后与「不跟手」的问题：消除 WindowViewHost 拖拽缩放时的尺寸双向回写回环，并异步合并 Windows 前台窗口钩子事件、跳过拖拽起始通知（[fc8c440](https://github.com/Ansoukin/ClassFabric/commit/fc8c440ddf15f02849b19525bb49f6c4a5813704)、[453b6d6](https://github.com/Ansoukin/ClassFabric/commit/453b6d68d9e03a758923eaebbb82adc7d1b1a9f4)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】修复关于页贡献者名单因单点代理失效无法拉取的问题，改为 jsDelivr / GitHub / 备用镜像多源顺序回退（[9ae7122](https://github.com/Ansoukin/ClassFabric/commit/9ae712285793515c382b9d353b5ecebeb875b422)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】去除关于页超链接常驻下划线，修复版本代号复制按钮失效的问题（[1632cf9](https://github.com/Ansoukin/ClassFabric/commit/1632cf9d05e88f91a4c27bcdc69e49ade03a2bf5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】修复 StickyScrollViewer 吸顶头部被下方滚动区域遮挡的问题（[f7c0ada](https://github.com/Ansoukin/ClassFabric/commit/f7c0ada437a2b08ef7c9d73d945cfcc060e21f91)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【多语言】修正早期英文译文与品牌词偏移，修复英文界面下窄列头、下拉框与周视图「新建课表」按钮文字被截断的问题，修复多语言区域文化、设置页标题与天气页内联链接显示异常（[5e25e85](https://github.com/Ansoukin/ClassFabric/commit/5e25e85e49f9070717eec5bdbbc5a9bc9c5df9be)、[79759ac](https://github.com/Ansoukin/ClassFabric/commit/79759aca4908f87a6e141d34653baa886974f3ee)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】将高级计时关机子进程终止与取消命令移出 StateLock，避免锁内同步等待阻塞（[f19e8bf](https://github.com/Ansoukin/ClassFabric/commit/f19e8bf1d140ba5067fe70013cdaec135bbc3450)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 其它变更

- 【插件】移除冗余的内置插件包装层，将 PixelFlow 与 FancyAnima 直接原生化合入主程序（[cd48d5f](https://github.com/Ansoukin/ClassFabric/commit/cd48d5f9203bc5085d6dd906f84fa0ee14c28de5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【构建】新增双轨 MSBuild 版本生成器，自动将纯四段数字写入程序集版本、完整 SemVer 写入信息版本，避免预发布标签引发编译错误并修复预发布版插件市场更新检测 by [**@Ansoukin**](https://github.com/Ansoukin)
- 【文档】同步仓库根 doc/Privacy.md 隐私政策主体、联系邮箱与数据跨境条款至最新版本（[a496fd8](https://github.com/Ansoukin/ClassFabric/commit/a496fd8ba3bc83986e0a558734d46e778325f36d)）by [**@Ansoukin**](https://github.com/Ansoukin)
