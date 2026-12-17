# 新增功能

2.2 - Mikhail（米哈伊尔） 的新增功能。

## 移动端支持

本版本为 ClassFabric 引入了移动端支持。现在，您可以在支持的手机、平板等安卓设备上运行 ClassFabric 了！

## 框架升级

本版本将 .NET 升级到了 10.0，Avalonia 升级到了 12.1，一定程度上可提升应用的性能与稳定性。

***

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
***

# ClassFabric 2.2 - MikHail（米哈伊尔） Developer Preview 5
这是 ClassFabric 2.2 “MikHail（米哈伊尔）”的第五个开发者预览版本，包含自上个版本以来的多项功能更新与问题修复。部分功能仍在开发中，尚未完成。开发者预览版本可能存在不稳定或功能不完整的情况，建议在测试环境中使用。

> [!WARNING]
> 自动化「系统工具」的行动与触发器已内置进主程序（ID 沿用插件原值）。此前安装过 SystemTools 插件的用户请先卸载该插件再升级，否则会因 ID 冲突报错；未装过插件的用户不受影响。

> [!IMPORTANT]
> 自 2.1.1.4 起引入的旧版数据目录迁移脚本将在 2.1.1.7 移除，届时 2.1.1.4 以下版本将无法自动迁移到新版数据目录。请避免继续使用 2.1.1.4 以下版本，并尽快升级至本版本或更高版本，以免数据目录无法自动搬迁。

## 🚀 新增功能与优化

### 自动化与系统工具

- 【自动化】内置「系统工具」行动与触发器：37 项行动（模拟操作、显示设置、电源选项、文件操作、系统个性化、实用工具、媒体工具）与全局热键、USB 存储设备接入、长时间未操作、悬浮窗按钮点击 4 个触发器，行动 ID 沿用 SystemTools 插件原值，装过插件的旧配置升级后直接生效（[756723b](https://github.com/Ansoukin/ClassFabric/commit/756723b28a590d74303edbb2b6b7474aa4d76b60)、[ca87a42](https://github.com/Ansoukin/ClassFabric/commit/ca87a42a88fe5285dcd8e12425c629ae2781aa44)、[d4bb18c](https://github.com/Ansoukin/ClassFabric/commit/d4bb18c07b42d2655b19e176a93b31cfa9c1bca7)、[fefbdd1](https://github.com/Ansoukin/ClassFabric/commit/fefbdd1d7ffacba43a6cbee9400d752d36440692)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】行动与触发器选择面板全面翻新：点条目打开全屏浮层选择器，按分类分组展示、支持搜索与按压/悬停动效，可一键切回旧版下拉菜单；全屏面板适配窄窗口，窄栏自动图标化（[8bb24ff](https://github.com/Ansoukin/ClassFabric/commit/8bb24ff2a52b1c07e673e85d4e5dc841932bdc43)、[5989811](https://github.com/Ansoukin/ClassFabric/commit/5989811668814dc131d688e3304bffb2146b9623)、[3566525](https://github.com/Ansoukin/ClassFabric/commit/35665254120fb42c6d8546a0b1345f264d9aad77)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】命令行动支持以管理员身份运行：命令因权限不足失败时弹窗询问，确认后自动提权重跑并将该命令标记为管理员运行（[ab6d358](https://github.com/Ansoukin/ClassFabric/commit/ab6d3588f5e9effb97f562cccc5f76fcc6d71638)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】默认禁用自动恢复功能（[82a7427](https://github.com/Ansoukin/ClassFabric/commit/82a74277f032cb76e39284d5b643821c292cceaf)）；移除「系统工具」悬浮窗功能（[e5de031](https://github.com/Ansoukin/ClassFabric/commit/e5de0313859d3922e26429e81845fd0052d9336f)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 界面与提醒

- 【提醒】新增提醒特效框架：支持注册自定义提醒特效，内置彩带、星星喷泉特效与 FancyAnima 涟漪特效、像素流动主题（[475f206](https://github.com/Ansoukin/ClassFabric/commit/475f2062a5663960c5ba1552dfcd4d151791a3a1)、[55c3704](https://github.com/Ansoukin/ClassFabric/commit/55c37046dac2b663348d477107b060ab5cf11b3e)、[071fb33](https://github.com/Ansoukin/ClassFabric/commit/071fb334f861391c0d550aa8a058d197d4eedbca)）by [**@HelloWRC**](https://github.com/HelloWRC)；特效来源 FancyAnima @Tiny-Nick、PixelFlow @GordonYoung（[fc816fa](https://github.com/Ansoukin/ClassFabric/commit/fc816faae24bd451a981f5e489ec0d21b70b924b)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【提醒】新增提醒特效风格选择器，允许提醒行动覆盖全局提醒特效（[1926977](https://github.com/Ansoukin/ClassFabric/commit/19269774e0c14f3b6b3403cb49cd4342aabf36fe)、[d915929](https://github.com/Ansoukin/ClassFabric/commit/d9159297dfb1331ae48e96e39092ba4c1c565686)）by [**@Ansoukin**](https://github.com/Ansoukin)、[**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】重新移植壁纸和屏幕取色功能（[68a2512](https://github.com/Ansoukin/ClassFabric/commit/68a2512f9d56558b60faa165228e80767d4b7c04)）；支持通过 MainView 自定义页面注册扩展主界面（[385a3d0](https://github.com/Ansoukin/ClassFabric/commit/385a3d0b517465ad6dc3dd3551f13f806c434e14)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【设置】应用设置导航容器重构为 NavigationPage，界面设置从主界面外观设置中拆分为独立页面（[5b9f949](https://github.com/Ansoukin/ClassFabric/commit/5b9f949cba4b741787d2cefede11bb164ce4287c)、[793f255](https://github.com/Ansoukin/ClassFabric/commit/793f255bf92078ab814e109cc25ccb817f6adada)）；新增移动端应用设置导航页（[6a42672](https://github.com/Ansoukin/ClassFabric/commit/6a426721f96426b3cb28acf5fc0a008f2df6e82d)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【移动端】优化安卓实时通知内容（[eaaa0b2](https://github.com/Ansoukin/ClassFabric/commit/eaaa0b22c538506f529e4aac89aadbb7badb78dd)）by [**@HelloWRC**](https://github.com/HelloWRC)

### 更新与分发

- 【更新】更新日志改为原生控件渲染，新增版本切换面板（[d549f42](https://github.com/Ansoukin/ClassFabric/commit/d549f42c01bef022f08e89bfe8850a06408bee8f)、[7a1f9ba](https://github.com/Ansoukin/ClassFabric/commit/7a1f9ba5cae51cbc23f572d9698c282cff71da55)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】新增 Gitee Releases 直连更新源（[8b9b5c1](https://github.com/Ansoukin/ClassFabric/commit/8b9b5c12f7f7ae97ee4fb30339795083563d6787)）；选择 ClassIsland 分发中心源时展示切换警告（更新将转为官方 ClassIsland）并使用分发中心自有通道清单（[5f702ae](https://github.com/Ansoukin/ClassFabric/commit/5f702aec46e5a377fcb3c7ba1aa3c1a3a3bb657d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【CI】新增 Gitee 自动同步脚本并支持 Release 同步（[ac9ab83](https://github.com/Ansoukin/ClassFabric/commit/ac9ab832db2da3d0886e0defd88c035582107377)、[4fc5164](https://github.com/Ansoukin/ClassFabric/commit/4fc516429b62f3f4c024f099b8c80cb834be9d6c)、[179fb53](https://github.com/Ansoukin/ClassFabric/commit/179fb535967423fd7d335791c9e4a3c1be2c8332)、[dd152e9](https://github.com/Ansoukin/ClassFabric/commit/dd152e99bc249c6d3243d8c8f099516e85c842e1)、[5edaf36](https://github.com/Ansoukin/ClassFabric/commit/5edaf363f9cb83ad97a5fb457fbc24bf8105af93)）by [**@Jiang Shuai**](https://github.com/Ansoukin)；接入 Repowise 运行时证据上传（[3bdaac4](https://github.com/Ansoukin/ClassFabric/commit/3bdaac4c404402b72c3169432435ca84203a1d9b)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 设置与天气

- 【天气】天气源设置项按所选源显隐，API 用量限制新增直观进度条，用量限制默认开启（[8b765f3](https://github.com/Ansoukin/ClassFabric/commit/8b765f3af6d07146e21f1480e6be1d27901b2636)、[6152450](https://github.com/Ansoukin/ClassFabric/commit/6152450f87fdccbf6154e48295862aeeee1b204b)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【时钟】时间服务器改为下拉选择预置源，同步失败自动换用其它源重试，全部无效才报告错误（[af66d08](https://github.com/Ansoukin/ClassFabric/commit/af66d08c571e0e7ef40b228156e5f0ff6cdb74b4)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件】引入基础内置插件机制与设置呈现层，内置插件列表显示真实图标，完善内置插件详情展示（[06da073](https://github.com/Ansoukin/ClassFabric/commit/06da073c2bc164d3013fa5244402db6220b7f042)、[2a26d8d](https://github.com/Ansoukin/ClassFabric/commit/2a26d8df76b4ecf0ff3b7fab1cadd7d98929c693)、[73f7c1c](https://github.com/Ansoukin/ClassFabric/commit/73f7c1c646b4cc936f9d3e0da80c07b460983393)、[633d3a0](https://github.com/Ansoukin/ClassFabric/commit/633d3a0177f94a22c6c5397a32fe9687145386e1)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【平台】支持以管理员身份开机自启动（[5a9b533](https://github.com/Ansoukin/ClassFabric/commit/5a9b5334820b348a44c276d2010e79b9afd9a9d3)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【天气】修复和风天气源不可用的问题（[2d3d575](https://github.com/Ansoukin/ClassFabric/commit/2d3d5750f3bdd662697a7baaecd27a73bea860b6)）；天气源回退获取时不计入原数据源用量（[95cfa26](https://github.com/Ansoukin/ClassFabric/commit/95cfa269282b32e55ac41eba814f7ff0523a6d99)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件】修复社区插件无法装载的问题（[c440d06](https://github.com/Ansoukin/ClassFabric/commit/c440d06a14ae4f64c7ff510888ad99c7a8ab9352)）；增加插件与主题包清单 Id 的合法性校验（[4ffd63c](https://github.com/Ansoukin/ClassFabric/commit/4ffd63c148ad8254c2accf03d5a399482af10bd5)）；修复主题启用与排序变更后不即时重载的问题（[ff1d333](https://github.com/Ansoukin/ClassFabric/commit/ff1d3338327b5f10ac23fbfae0aad50f8fc2fc30)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】修正隐私政策主体与数据跨境说明（[f6e5130](https://github.com/Ansoukin/ClassFabric/commit/f6e513052181f65f4367b7de5c6cd1570d6df2f5)）、开源声明中的仓库链接（[4eaccd2](https://github.com/Ansoukin/ClassFabric/commit/4eaccd2f62d291804a36d8264a5a0fef0fd67916)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】修复特定情况下过度滚动动画无法正确触发的问题（[4013443](https://github.com/Ansoukin/ClassFabric/commit/40134434872f1504dd05e50868a0bd66d71dfdb8)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【应用】修复 macOS 托盘菜单初始化导致的启动停滞（[b744d99](https://github.com/Ansoukin/ClassFabric/commit/b744d9959a2b8b8eabe25813219369473e2fe774)，上游 [#2058](https://github.com/ClassIsland/ClassIsland/pull/2058)）by [**@Programmer-MrWang**](https://github.com/Programmer-MrWang)
- 【诊断】替换 Sentry 上报端点（[8d151e1](https://github.com/Ansoukin/ClassFabric/commit/8d151e17031f28eb21eda3d9da2e06c9c7b60079)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 其它变更

- 【工程】App 启动、服务注册、天气查询、更新下载部署、插件加载、设置导航等主流程拆分为独立方法；理清课表拖拽排序校验逻辑，简化标签页内容宿主注册判断，提取提权进程输出解析（[eafde8b](https://github.com/Ansoukin/ClassFabric/commit/eafde8b4388b9508b07653a9c5ddef6e17dbcba6)、[f032b00](https://github.com/Ansoukin/ClassFabric/commit/f032b0003cbd57df9324d0cb2436d9cf6c4299e3)、[74f24da](https://github.com/Ansoukin/ClassFabric/commit/74f24da91286470a825329636ac0b0f8632ff2b1)、[fd2c8a8](https://github.com/Ansoukin/ClassFabric/commit/fd2c8a8b7138a7c967e395b339296253dfb22c99)、[955673c](https://github.com/Ansoukin/ClassFabric/commit/955673c2f20733d8be0be1b0b6ba1edd92a7814d)、[491c361](https://github.com/Ansoukin/ClassFabric/commit/491c361602bc610fc34365a8c79cd8ef88e263db)、[a558191](https://github.com/Ansoukin/ClassFabric/commit/a5581919fb08ae4509ece182f3a0d3ca1c9a7c0c)、[7ddec66](https://github.com/Ansoukin/ClassFabric/commit/7ddec66bbc69445cd363f56882f00202dde0ca0d)、[044f9ef](https://github.com/Ansoukin/ClassFabric/commit/044f9ef70669f778c69f3c43ec0b11d5d6aa84c4)）；将抽屉视图重构为独立的 IViewHost（[bd1a311](https://github.com/Ansoukin/ClassFabric/commit/bd1a311000e5d07edce01c82c1c0011db4388734)）by [**@Ansoukin**](https://github.com/Ansoukin)、[**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】引入文本渲染对比性能基准测试（[7e4ebe9](https://github.com/Ansoukin/ClassFabric/commit/7e4ebe9c24e62b2fcca6cbd8bff0ebddd0665cf6)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【仓库】清理仓库杂项：删除失效的 CODEOWNERS、.idea 目录移出跟踪、新增 .editorconfig、统一 secrets 脚本路径（[e6f88dc](https://github.com/Ansoukin/ClassFabric/commit/e6f88dcf6f1fa0f022bb117762d8fdfc473cfa2d)）；重写部分 README 文案（[bc5d5b2](https://github.com/Ansoukin/ClassFabric/commit/bc5d5b25b80ef7c23ae4d1cef5e5ce59c82b6fc2)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】暂时禁用实时通知设置页（[5950c6e](https://github.com/Ansoukin/ClassFabric/commit/5950c6ed8910167e5f5512cdd6ff760bfc7c55c2)）；修正新版菜单选择器的图标与说明文案（[9f2551b](https://github.com/Ansoukin/ClassFabric/commit/9f2551bb1c7cf777954682f12aa8c8ce41ed4fef)）；提醒特效与关于页鸣谢文案调整（[9270c21](https://github.com/Ansoukin/ClassFabric/commit/9270c2133ca17cfaca43a1785906ba4893fe7bb0)、[a955f66](https://github.com/Ansoukin/ClassFabric/commit/a955f668fcd696c372c3888d9636b36e06224381)）；更新源说明文案精简（[c927d63](https://github.com/Ansoukin/ClassFabric/commit/c927d631c50666076739b338b67aeda887d70647)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【CI】为 pdcc 引入并行数与重试数配置（[a9dfa83](https://github.com/Ansoukin/ClassFabric/commit/a9dfa83eb68c57b043b4c66781ad6a775065c186)）by [**@HelloWRC**](https://github.com/HelloWRC)；修复发布工作流拉取完整历史、标签与子模块（[0ec05f4](https://github.com/Ansoukin/ClassFabric/commit/0ec05f4239739c2e36552ed38a54344bdd39b4cc)、[de2bc9d](https://github.com/Ansoukin/ClassFabric/commit/de2bc9db3a0936068b4658991d10f0b37c4523eb)）by [**@Ansoukin**](https://github.com/Ansoukin)

***

# ClassFabric 2.2 - MikHail（米哈伊尔） Developer Preview 4

这是 ClassFabric 2.2 “MikHail（米哈伊尔）”的第四个开发者预览版本，包含自上个版本以来的多项功能更新与问题修复。部分功能仍在开发中，尚未完成。开发者预览版本可能存在不稳定或功能不完整的情况，建议在测试环境中使用。

> [!WARNING]
> 强烈建议仍在使用 2.1.1.4 以下版本的用户尽快升级至此版本：此版本包含多项重要修复，并包含工程实名回归（移除插件兼容垫片）等对后续使用有影响的破坏性变更。

> [!IMPORTANT]
> 自本版本起，用户数据目录更名：首次启动时，旧目录（`%APPDATA%\ClassFabric` 与对应的本地数据目录）将自动迁移至标准目录名（`ClassIsland`），配置、档案与插件数据原样搬迁，开机自启快捷方式同步更名；旧版注册的 `classfabric://` 协议在过渡期与新 `classisland://` 协议同时有效。迁移失败时应用将在新目录按首次启动流程运行，旧目录数据原样保留，不会丢失。

> [!CAUTION]
> 升级前请手动备份 `%APPDATA%\ClassFabric` 整个目录，迁移脚本并非万能。
>
> 升级后若自动化列表出现 `classfabric.xxx` 之类无法识别的条目，删除对应自动化后重新配置即可；也可以在 `%APPDATA%\ClassIsland\Config\Automations\` 的 JSON 文件中，把 `classfabric.` 前缀手动替换为 `classisland.`。其他迁移问题欢迎在 Issue 中反馈。

## 🚀 新增功能与优化

### 主界面与课表

- 【主界面（实验性）】推进主页日程课表编辑功能：新增主页日程课表的编辑视图与课程、科目编辑子页面（[fd780c4](https://github.com/Ansoukin/ClassFabric/commit/fd780c4b20f75923c1700802dce1df4e2442ed4b)、[f0cfbdc](https://github.com/Ansoukin/ClassFabric/commit/f0cfbdc4ff70520ba0f78eca0801e1393453c8b9)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【档案】日程课表支持调课功能（[8cf88d7](https://github.com/Ansoukin/ClassFabric/commit/8cf88d72f23bfdfd36830fe50e8c43c5621bee5c)）、日程课程支持禁用（[9d05ac4](https://github.com/Ansoukin/ClassFabric/commit/9d05ac47d51fb7a18d5065e34da8cf7a57e43fd4)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【档案】课程支持临时覆盖另一个课程（[fa52477](https://github.com/Ansoukin/ClassFabric/commit/fa52477fef6bf15484997bf76a1f2f603af2ee11)），支持在课程层级覆盖科目设置的上课地点（[0e6a182](https://github.com/Ansoukin/ClassFabric/commit/0e6a182edba007a84700bb56dd18ea68bfd031a7)，上游 [#339](https://github.com/ClassIsland/ClassIsland/issues/339)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【档案】临时课程操作逻辑抽取到 ProfileService 统一管理（[ba51668](https://github.com/Ansoukin/ClassFabric/commit/ba51668d345600acad7a8b9216d840abe70afd72)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【课表编辑】日程课表视图窄屏幕适配（[4f3d0f9](https://github.com/Ansoukin/ClassFabric/commit/4f3d0f9a752e66ac81b343a8f5724c76f744f6c4)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【课表视图】当周课程获取逻辑整合进课表控件（[94373d2](https://github.com/Ansoukin/ClassFabric/commit/94373d2bd867cbf51cc98897d0034ea5da94dad6)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【主界面】日程课表编辑器支持手势缩放（[4adffff2](https://github.com/Ansoukin/ClassFabric/commit/4adffff2f1cdb9d85b437f919e9adb64112ea79b)）by [**@HelloWRC**](https://github.com/HelloWRC)

### 档案与时间规则

- 【档案】允许在时间启用规则中排除和附加特定日期（[30c5858](https://github.com/Ansoukin/ClassFabric/commit/30c5858d20937f0c664da882558ab91e7af2ef70)），并引入日期多选控件（[da84175](https://github.com/Ansoukin/ClassFabric/commit/da84175eae0b5fadd63b9b905be7cbabbbeab806)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【档案】优化档案编辑器在日程模式和经典模式下的行为（[607a4d9](https://github.com/Ansoukin/ClassFabric/commit/607a4d9f24ddc760bd62c91d8f75e8cac2872a43)）by [**@HelloWRC**](https://github.com/HelloWRC)

### 界面与主题

- 【主题】新增 Rectangles 主题（[24422da](https://github.com/Ansoukin/ClassFabric/commit/24422dae8d581156e7990ee9180bfb508d2028b7)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】支持通过滑动消除界面 toast（[519ce2d](https://github.com/Ansoukin/ClassFabric/commit/519ce2d069120598bb84f195433bca96d82cfbaf)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【课表组件】课表组件支持显示科目图标（[8fb47f7](https://github.com/Ansoukin/ClassFabric/commit/8fb47f7b748ee6ce4c67b3d872d642d7fe8ccd29)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【提醒】上课提醒和准备上课提醒显示科目图标（[4fe5954](https://github.com/Ansoukin/ClassFabric/commit/4fe595418cb574fb3094a0f6c37307e80e39aa99)，上游 [#85](https://github.com/ClassIsland/ClassIsland/issues/85)），支持选择显示上课地点、任课教师和持续时间（[417e265](https://github.com/Ansoukin/ClassFabric/commit/417e2658cdae82db2b0095c74aa1a27b82e0e3ca)）；为实时通知设置页面添加示意图（[340beb2](https://github.com/Ansoukin/ClassFabric/commit/340beb24ef0cfbef48c168fe62c0a14c376b170c)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】升级 Avalonia 到 12.1.4（[02ffacb](https://github.com/Ansoukin/ClassFabric/commit/02ffacb175b0c275055a6159a6ed5d6a42b64b61)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】竖直抽屉支持手势控制，并引入全高度模式（[2f2311b7](https://github.com/Ansoukin/ClassFabric/commit/2f2311b735d426ca4667d1c55134cfd6b6897671)、[3351ccf8](https://github.com/Ansoukin/ClassFabric/commit/3351ccf8d78e9f081c6eaa4eb7c74db2c0f6f9bd)）by [**@HelloWRC**](https://github.com/HelloWRC)

### 设置与插件市场

- 【设置】设置窗口新增设置项搜索：输入即搜，命中设置项标题、描述、页面名与页面 ID，点击结果跳转对应设置页并定位到目标控件（[d23aa85](https://github.com/Ansoukin/ClassFabric/commit/d23aa85e04b1527e7f46d8d2f7292019649f71be)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件市场】重构插件详情页，支持 README 受控清洗与媒体轮播（[3edb5ae](https://github.com/Ansoukin/ClassFabric/commit/3edb5ae890df7ea11ed787751efe79307f0eaa96)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】高级设置新增 Skia GPU 缓存大小调节，缓解大图显示卡顿（[cc2d1e2](https://github.com/Ansoukin/ClassFabric/commit/cc2d1e2935081693b8f5a8b9fa11402f29a4ea2f)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【设置】通用页新增翻译贡献宣传入口（[5b046ec](https://github.com/Ansoukin/ClassFabric/commit/5b046ec93774379f810ba26e37b90d0a69db1c17)）；关于页版权声明拆分独立条目并新增官网链接（[e610621](https://github.com/Ansoukin/ClassFabric/commit/e6106213a2eda4a6aac654d03a9f027c02baa6d8)）；第三方库列表新增 Markdig（[6f8ad3e](https://github.com/Ansoukin/ClassFabric/commit/6f8ad3e1b48622ad67a8f181c5e3f5a7490f9553)）；鸣谢天气数据源补充 OpenWeather（[85ea1eb](https://github.com/Ansoukin/ClassFabric/commit/85ea1eb975e5365a2eb4194a48295f069a81c369)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 天气

- 【天气】接入和风天气数据源，支持 API 用量限制（[25d3280](https://github.com/Ansoukin/ClassFabric/commit/25d3280c3c61f7709d78fbefd8ad481791d6d12f)）by [**@Ansoukin**](https://github.com/Ansoukin)

### 本地化（进行中）

- 【本地化】接入 Crowdin 本地化平台，逐步回流简中、繁中与英文翻译资源，档案编辑器、组件显示、换课窗口、数据迁移页、教程编辑器与更新、档案转换、插件服务等界面已接入多语言（[29845a7](https://github.com/Ansoukin/ClassFabric/commit/29845a74468f721b7258e6126760ef630f2b116e)、[5076afa](https://github.com/Ansoukin/ClassFabric/commit/5076afa17ae9a44ef0af4b53cbb32f83c82871ad)、[93444cd](https://github.com/Ansoukin/ClassFabric/commit/93444cdb93399737354666b581849e42ae9b6137)、[f196d98](https://github.com/Ansoukin/ClassFabric/commit/f196d985b46787601710e79a5753a65647912436)、[5a749a7](https://github.com/Ansoukin/ClassFabric/commit/5a749a733b0654850682a10bae0a6f1b020849e0)、[824d16d](https://github.com/Ansoukin/ClassFabric/commit/824d16d3bd7bb6ce9b7115959eaee5e0ddc3fbf5)、[f95956a](https://github.com/Ansoukin/ClassFabric/commit/f95956a6f4b39aa7956e56f4719e3941e3bbf34e)、[24c3629](https://github.com/Ansoukin/ClassFabric/commit/24c3629f48e434b2dfbc182c5a454abb81a3f3ad)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【自动化】修复时间偏移调整后 cron 触发器执行两次的问题（[9b69a82](https://github.com/Ansoukin/ClassFabric/commit/9b69a82d56f0b7f58a6272d90ede6d7a1d2a88bc)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】修复关闭设置窗口时的空引用异常（[983a4dd](https://github.com/Ansoukin/ClassFabric/commit/983a4dd1bd1867d6b6995a22d0843b2cbcc8da9a)）；修复调试开关切换后右窗格空白的问题（[f9ee229](https://github.com/Ansoukin/ClassFabric/commit/f9ee2296307efe6e6e396f2787e387a42572161d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】修复视图内存泄露的问题（[dff09a7](https://github.com/Ansoukin/ClassFabric/commit/dff09a76e7bda6794dfaef81e60367ad9bdf50fc)）；修复特定情况下的页面样式应用问题（[39055f7](https://github.com/Ansoukin/ClassFabric/commit/39055f708cff17b82fc8e70f39b730e666b2161b)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【迎新】修复特定区域配置下 OOBE 开屏动画闪退的问题（[fdf3b4c](https://github.com/Ansoukin/ClassFabric/commit/fdf3b4c9cc0aa666a479cdd862b0d2a778f620f2)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】修复字体下拉列表滚动时因无效字体崩溃的问题（[2731629](https://github.com/Ansoukin/ClassFabric/commit/273162985976719b0767de224bd682cf11b9b7d7)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【数据迁移】修复旧数据目录被陈旧目标阻挡时迁移静默跳过的问题（[66be940](https://github.com/Ansoukin/ClassFabric/commit/66be9405045b291f02cf1aac1f8f44652d2e149a)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【数据迁移】修复升级后自动化配置中旧版动作与触发器 ID 失效的问题（[82af8df](https://github.com/Ansoukin/ClassFabric/commit/82af8dfddd7af699fc57a76ec29cb44f0dc99323)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【语音】修复 EdgeTTS 无法朗读的问题（[f98ef49](https://github.com/Ansoukin/ClassFabric/commit/f98ef493d7e25c259f8947c991f66af49e85d9c0)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【界面】优化托盘菜单与弹层在 Avalonia 12 下的半透明渲染（[3f2c8dc](https://github.com/Ansoukin/ClassFabric/commit/3f2c8dc435d4b37b5e01b307789e4ec6930fb500)）；修复 Rectangles 主题在展示天气提醒时崩溃的问题（[247c295](https://github.com/Ansoukin/ClassFabric/commit/247c295572d04b9fee9ddae2cc0b7730555e6a5b)）by [**@Ansoukin**](https://github.com/Ansoukin)、[**@HelloWRC**](https://github.com/HelloWRC)
- 【组件】修复主题切换后天气简报数值消失的问题（[b19d0d1](https://github.com/Ansoukin/ClassFabric/commit/b19d0d151b861d49492370775bc7fcce1ba7cabf)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【天气】天气源返回无效数据时保留上次数据（[aeccc65](https://github.com/Ansoukin/ClassFabric/commit/aeccc65abe7de00a31b56be9d67df9950beb0c4d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【档案】修复上游同步重放引入的多余科目字段标签，并补齐启动屏位图释放（[2af73b2](https://github.com/Ansoukin/ClassFabric/commit/2af73b2014e12972ecd70010e428445fd0d103bc)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件市场】修复详情页 SVG 图片无法加载的问题（[cc857ba](https://github.com/Ansoukin/ClassFabric/commit/cc857ba197e99a45d09523fddab5fa8f1a8d29b7)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【构建】修复 Debug 构建启动时的两处崩溃（[f241487](https://github.com/Ansoukin/ClassFabric/commit/f241487d654c94786421a6cdbd110ab36b31d34a)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 其它变更

- 【工程】移除插件兼容垫片并将工程实名回归 ClassIsland，上游市场插件免垫片直接加载；用户可见品牌保留 ClassFabric（[94e34b5](https://github.com/Ansoukin/ClassFabric/commit/94e34b54b4b8701fc04788359c85ffc1c050f17d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【工程】引入 blob 资产系统并重构覆盖层资源加载（[4f9d228](https://github.com/Ansoukin/ClassFabric/commit/4f9d22809e32db19677010223a0a53be10e28133)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】永久跳过教学引导并移除倒卖警告横幅（[f053d99](https://github.com/Ansoukin/ClassFabric/commit/f053d992c5af29cc9113354f2a31cc21a3f18dfb)）；移除开发者预览提示弹窗，启动不再需要手动关闭提示（[32216b2](https://github.com/Ansoukin/ClassFabric/commit/32216b27dd26aae4240f90689684ebb1d153804d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【迎新】OOBE 开屏动画文本更名为 ClassFabric，关于页许可声明并入许可信息条目（[6ba002e](https://github.com/Ansoukin/ClassFabric/commit/6ba002e36db84e4c1163570620e2113f8f171b8d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【构建】补齐 16 个插件兼容类型转发声明（[a1e96a2](https://github.com/Ansoukin/ClassFabric/commit/a1e96a20542755866e5b0de1cf3bd97c9f4fbb88)、[e482bb4](https://github.com/Ansoukin/ClassFabric/commit/e482bb41c6743b2f16cabb5bd0dc2cf7bd02f903)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【CI】固定 .NET SDK 版本（[769c8a6](https://github.com/Ansoukin/ClassFabric/commit/769c8a6f4dd6e73a2a2f02c88cb898349b724465)）by [**@HelloWRC**](https://github.com/HelloWRC)

***

# ClassFabric 2.2 - MikHail（米哈伊尔） Developer Preview 3

这是 ClassFabric 2.2 “MikHail（米哈伊尔）”的第三个开发者预览版本，带来多语言界面、课表编辑器视觉增强与多项上游同步改进。开发者预览版本可能仍存在不稳定或功能不完整的情况，建议在测试环境中使用。

## 🚀 新增功能与优化

- 【设置】新增界面语言设置（简体中文 / 繁體中文 / English），重启应用后生效（[01b5c9c](https://github.com/Ansoukin/ClassFabric/commit/01b5c9c382d42c3575457d455e7c671338c9f63d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】主窗口菜单、托盘菜单与启动流程文本接入多语言资源，随界面语言切换（[2634c02](https://github.com/Ansoukin/ClassFabric/commit/2634c0257423f9b54a755c7a822ba72f35fe01b3)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【教程】入门教程支持三语并按界面语言加载对应语言版本，同时清理 46 处已失效的贴纸图标表达式（[777b284](https://github.com/Ansoukin/ClassFabric/commit/777b284d502646ac680aed317726cfef2c698631)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【档案】为科目引入主题色、图标和地点字段，课程编辑器展示科目主题色与图标并优化编辑器 UI，科目扩展信息自动迁移（[49a5a86](https://github.com/Ansoukin/ClassFabric/commit/49a5a86eee778e3451501867ae8de147859d4a85)、[191f313](https://github.com/Ansoukin/ClassFabric/commit/191f31385840a2a0c20e9657ef9b6822c94f56eb)、[cf91f31](https://github.com/Ansoukin/ClassFabric/commit/cf91f31a013e068e92c15ea1972450657b564bcc)、[537fdd2](https://github.com/Ansoukin/ClassFabric/commit/537fdd2e13bef0ef507b91292579269ab83a2c7d)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【课表编辑】日程课表视图窄屏幕适配，修复日程课程编辑器触屏不可用的问题（[90866f4](https://github.com/Ansoukin/ClassFabric/commit/90866f40a58fed0305aec216ccc5c6c6a0ca301c)、[ada2555](https://github.com/Ansoukin/ClassFabric/commit/ada2555485d1b4bf60deb5ec5f0cddc4d8efd879)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【主界面（实验性）】同步上游新版主界面：AdaptiveNavigationView 导航框架、竖直版课程控件与主页一日课表。该功能仍在孵化中，暂无正式入口，可通过调试菜单体验（[ae4bb52](https://github.com/Ansoukin/ClassFabric/commit/ae4bb5231512b06453ca22f7e56978489a04cffb)、[4466bf7](https://github.com/Ansoukin/ClassFabric/commit/4466bf777040ca65a10ae1a85c85ea8a2739e831)、[9ed12fc](https://github.com/Ansoukin/ClassFabric/commit/9ed12fcdcb85d76072cd01cf4e11b6ec72bf5f25)）by [**@HelloWRC**](https://github.com/HelloWRC)
- 【天气】支持多天气源，请求失败时自动回退到其他天气源（[4b92e3f](https://github.com/Ansoukin/ClassFabric/commit/4b92e3f937b3c1f29c79a9ec45a088993502040b)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】临时目录警告新增红色「我就要运行」按钮，明确风险承担（[b4f309c](https://github.com/Ansoukin/ClassFabric/commit/b4f309c377d87f374afe183da0992fff8c816e70)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【语言】修复部分交互路径下界面语言回退到系统语言的问题（随 [01b5c9c](https://github.com/Ansoukin/ClassFabric/commit/01b5c9c382d42c3575457d455e7c671338c9f63d) 修复）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】修复更新通道下拉框为空的问题并改进检查更新反馈；仅在限流时回退本地缓存，其余检查失败不再伪装为已是最新；停止下载时先取消并等待收敛，再清理临时目录（[ad4260d](https://github.com/Ansoukin/ClassFabric/commit/ad4260d16b2cddd15944f6cc57b88bfd08dc1e20)、[515e9b7](https://github.com/Ansoukin/ClassFabric/commit/515e9b7d7eb35941519db2aa15d831de39ace0fe)、[59ed695](https://github.com/Ansoukin/ClassFabric/commit/59ed695e4e2cd223dccf8b9cef0cce6ac228788b)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【编辑器】修复 ProfileRecoveryWindow 的 XAML 命名空间（[ce03ec1](https://github.com/Ansoukin/ClassFabric/commit/ce03ec1fe9ffdfd319408170a4565f4e77d06bc9)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【核心】修复各种流泄露的问题（[877d575](https://github.com/Ansoukin/ClassFabric/commit/877d575b343386ad6abaad27b376645a4cbfe2e0)）by [**@HelloWRC**](https://github.com/HelloWRC)

## 🧹 其它变更

- 【构建】补齐 20 个插件兼容类型转发声明，覆盖上游同步新增的插件可见公开类型（[121627e](https://github.com/Ansoukin/ClassFabric/commit/121627ee311414c5bba095269f18607db4c6504a)、[a12c199](https://github.com/Ansoukin/ClassFabric/commit/a12c199801a298725b884716f0f3326ef23d1896)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【CI】固定 .NET SDK 版本及版本变量（[84cd827](https://github.com/Ansoukin/ClassFabric/commit/84cd8273e5d5b3a2f2749a05fb070118f317f707)）by [**@HelloWRC**](https://github.com/HelloWRC)

***

# ClassFabric 2.2 - MikHail（米哈伊尔） Developer Preview 2

这是 ClassFabric 2.2 “MikHail（米哈伊尔）”的第二个开发者预览版本，主要用于验证 GitHub Releases 自动更新链路的端到端可用性。本版本为临时验证版本，验证完成后可能被移除或替换。开发者预览版本可能仍存在不稳定或功能不完整的情况，建议在测试环境中使用。

## 🚀 新增功能与优化

- 【更新】新增 GitHub Releases 更新源，可直接从 ClassFabric 仓库获取发行版本，并支持在「正式版 / 预览版」更新通道之间切换（[b3aee8f](https://github.com/Ansoukin/ClassFabric/commit/b3aee8fd5503c525c897424a10991b3a2fed5a0d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【插件】插件加载失败时给出可读的诊断结论，并提供「复制诊断信息」以获取完整技术详情（[4ab0b6b](https://github.com/Ansoukin/ClassFabric/commit/4ab0b6beb8444a9f3ea17c1dc9a4c6dfd46826a7)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【API/自动化】为动作与触发器新增统一分类元数据，供后续选择器按分类展示（[8b89949](https://github.com/Ansoukin/ClassFabric/commit/8b899493d2f76472fe78a48707046cdb9026d185)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【应用设置/关于】完善版权年份、仓库链接与鸣谢信息（[112a5a7](https://github.com/Ansoukin/ClassFabric/commit/112a5a73b520a36e75e0e3f707d010502ca06526)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【应用】移除内置贴纸资源及其全部引用（[5955a48](https://github.com/Ansoukin/ClassFabric/commit/5955a481a5c01e5c4a2f3d1a467fdad856e81295)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【应用】修复资源路径大小写不一致导致教程加载崩溃的问题（[ffcff88](https://github.com/Ansoukin/ClassFabric/commit/ffcff886bc0fea6ac4e4b75acbb69a4d9dea9fe5)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 其它变更

- 【构建】发布流程不再推送 PDCC 与 NuGet 制品（[26a9289](https://github.com/Ansoukin/ClassFabric/commit/26a9289483c81bc3a81a4da4922f9feddca32e09)）by [**@Ansoukin**](https://github.com/Ansoukin)

***

# 2.1.1.1

![banner](https://res.classisland.tech/banners/2.2-Misha-DP1.webp)

> [!caution]
> # 警告！请不要使用此版本
>
> 当前版本为 2.2 的早期技术预览版本，仅适用于开发者进行插件移植和技术性预览，不要在生产环境使用此版本。请使用[稳定版 2.0.1.1](https://github.com/ClassIsland/ClassIsland/releases/tag/2.0.1.1)。本版本的 Android 版本仍有大量功能未适配，仅作跨平台可行性验证，欢迎在 Issue 中汇报您使用时遇到的问题。


> [!important]
> 在升级到 2.0 前，建议先阅读[2.0 相关问答（Ⅱ）](https://github.com/ClassIsland/ClassIsland/discussions/1486)和[2.0 相关问答（Ⅰ）](https://github.com/ClassIsland/ClassIsland/discussions/1145)。

2.2 - Mikhail（米哈伊尔） Developer Preview 2

由于个人状态不佳，我在近期休息了一段时间。在休息一段时间后，我终于再次捡起了 ClassFabric 的开发工作。在这个版本中，ClassFabric Mikhail 平台的基础建设工作已基本完成，将在下个版本开始扩大测试范围。

## 🚀 新增功能与优化

- 【应用设置/组件】组件库按来源分组展示，区分内置与插件提供 (([#1916](https://github.com/ClassIsland/ClassIsland/issues/1916))) by @WindDrift
- 【启动器】为启动器添加调试用的实例选择功能
- 【插件】扩展SupportedOSPlatforms支持平台Android和iOS (Mikhail) (([#1921](https://github.com/ClassIsland/ClassIsland/issues/1921)))
- 【插件】插件源添加OSPlatform转换器 (([#1926](https://github.com/ClassIsland/ClassIsland/issues/1926))) by @diann34
- 【档案】课表支持在特定日期启用或循环启用
- 【档案】为课程添加启用日期限制
- 【顶层效果窗口】移植提醒特效精度功能
- 【UI】改进 DrawerHost 渲染流畅度及动画
- 【UI】缓解 WindowViewHost 的内存泄露问题
- 【UI】优化部分窗口关闭后的内存占用
- 【UI】为窗口开启前添加加载动画
- 【UI/换课】在换课界面添加指向调课界面的链接 (([#1823](https://github.com/ClassIsland/ClassIsland/issues/1823))) by @diann34
- 【UI/档案编辑器】为档案编辑器元素添加拖拽功能 ([#655](https://github.com/ClassIsland/ClassIsland/issues/655))
- 【API/UI】添加 EnumToIntConverter

## 🐛 Bug 修复

- 【插件】修复更新已禁用的插件后被启用的问题 (([#1900](https://github.com/ClassIsland/ClassIsland/issues/1900))) ([#1886](https://github.com/ClassIsland/ClassIsland/issues/1886)) by @diann34
- 【UI】修复部分 UI 控件的属性类型错误，导致无法显示课程的问题
- 【UI】修复亮色模式下窗口标题栏无法拖动的问题 ([#1934](https://github.com/ClassIsland/ClassIsland/issues/1934))
- 【UI】修复使用系统标题栏选项无效的问题
- 【UI/档案编辑器】修复档案编辑器中的启用规则编辑意外选择空项的问题
- 【UI/档案编辑器】修复课表群组合框选项在切换抽屉后丢失的问题
- 【天气】坐标获取城市失败时降低精度 (([#1913](https://github.com/ClassIsland/ClassIsland/issues/1913)))  ([#1912](https://github.com/ClassIsland/ClassIsland/issues/1912)) by @baiyao105

***

# 2.1.1.0

![banner](https://res.classisland.tech/banners/2.2-Misha-DP1.webp)

> [!caution]
> # 警告！请不要使用此版本
>
> 当前版本为 2.2 的早期技术预览版本，仅适用于开发者进行插件移植和技术性预览，不要在生产环境使用此版本。请使用[稳定版 2.0.1.1](https://github.com/ClassIsland/ClassIsland/releases/tag/2.0.1.1)。本版本的 Android 版本仍有大量功能未适配，仅作跨平台可行性验证，欢迎在 Issue 中汇报您使用时遇到的问题。


> [!important]
> 在升级到 2.0 前，建议先阅读[2.0 相关问答（Ⅱ）](https://github.com/ClassIsland/ClassIsland/discussions/1486)和[2.0 相关问答（Ⅰ）](https://github.com/ClassIsland/ClassIsland/discussions/1145)。

2.2 - Mikhail（米哈伊尔） Developer Preview 1

## 🚀 新增功能与优化

- 【应用】升级到 .NET 10、Avalonia 12 和 FluentAvalonia 3
- 【平台/Android】实现在 Android 平台上运行
- 【UI】引入 MikhailViewEngine

<!-- generated by git-cliff -->
