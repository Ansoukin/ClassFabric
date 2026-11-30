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
