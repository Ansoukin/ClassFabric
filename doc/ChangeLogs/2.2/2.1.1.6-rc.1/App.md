# ClassFabric 2.1.1.6-rc.1 · Mikhail（米哈伊尔）

这是 ClassFabric 2.1.1.6 的首个候选发布版本（Release Candidate 1），也是 ClassFabric 历史上规模最大的一次更新。本次更新带来全界面三语本地化、四级递进更新通道、第四代自动化编辑器翻新、GitCode 国内镜像源、官方文档站接入，并彻底解决了教室大屏长时间运行后窗口缩放不跟手的问题。

> [!NOTE]
> 本版本为正式版发布前的候选验收版本，核心功能已全部冻结并完成首轮实机验证。建议在公开课、考试等关键场合前先行试用，如遇任何问题欢迎及时反馈。

> [!IMPORTANT]
> 自 2.1.1.4 起引入的旧版数据目录自动迁移机制将在 2.1.1.7 移除。仍在使用 2.1.1.4 以下版本的用户请尽快升级至本版本，以免后续无法自动迁移旧配置。

## 🚀 新增功能与优化

- 【多语言】全面支持简体中文、繁體中文与 English 三语界面，完整覆盖全部设置页、档案编辑器、主界面组件、自动化编辑器与各类提示弹窗（[ccbb1f7](https://github.com/Ansoukin/ClassFabric/commit/ccbb1f7de63cf30c6635c101e70f02ae14ffb7b4)、[fffdff5](https://github.com/Ansoukin/ClassFabric/commit/fffdff5266b93a5c0e3bb4d0962a1bc06de2b78c)、[01dad18](https://github.com/Ansoukin/ClassFabric/commit/01dad18c46078f68412d78b36e4ee498f3eeded2)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【档案】新增繁体中文默认预置档案模板，在繁体中文界面下新建档案时自动匹配对应学科与课表群组名称（[68cccb7](https://github.com/Ansoukin/ClassFabric/commit/68cccb77043564a8813a142c6d521a23e769532d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【翻译】将应用内多语言协作入口迁移至 Weblate 平台，采用官方图标并支持一键直达参与校对（[d29b161](https://github.com/Ansoukin/ClassFabric/commit/d29b161ce83fec080e98829863017d8d19024de0)、[b16e0e9](https://github.com/Ansoukin/ClassFabric/commit/b16e0e9d90209f1ea2d9d62bdafc8451df152725)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】正式启用 正式版 / 候选版（RC）/ 测试版（Beta）/ 开发预览版（Alpha） 四级更新通道，支持标准预发布版本号，预览用户可在正式版发布后无缝转正（[87a88d6](https://github.com/Ansoukin/ClassFabric/commit/87a88d6a996e052b1f28bbe9aa098825561da092)、[86af7d1](https://github.com/Ansoukin/ClassFabric/commit/86af7d1745f82234c45a80940b2bc2624ec2243d)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】将国内镜像更新源由 Gitee 切换为 GitCode Releases，历史配置了 Gitee 源的用户将自动平滑迁移（[dafcd35](https://github.com/Ansoukin/ClassFabric/commit/dafcd356bc4a9c07b9b8e7f2506352fa6b157110)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【更新】优化检测到新版本时的更新日志展示，切换为卡片化原生结构化渲染并支持直达对应版本发布页 by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】翻新定时触发（Cron）、收到信号、Uri 调用、特定时间点前、广播信号、计时关机、删除文件与切换壁纸等多项触发器与行动编辑器（[7761633](https://github.com/Ansoukin/ClassFabric/commit/7761633fcdd4d4aadf2dd10a94d400162b95c6cb)、[b8ae58e](https://github.com/Ansoukin/ClassFabric/commit/b8ae58e4dc1dbd5e6046f05c24c3b34fe375974e)、[ddb36c7](https://github.com/Ansoukin/ClassFabric/commit/ddb36c7a25c564c724a872f70bacee4ed30f6631)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】全面升级「高级计时关机」：支持仅在无人操作时执行关机、统一弹窗视觉风格，并优化超过 1 小时时的倒计时显示（[a7d33fe](https://github.com/Ansoukin/ClassFabric/commit/a7d33feef24428cec294781ffd12e1ca1f14c8c9)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】全新重做关于页视觉与响应式布局，精简结构并优化不同窗口宽度下的阅读体验（[7cad73b](https://github.com/Ansoukin/ClassFabric/commit/7cad73b1d4d54fb2fab16a27025e46292dc040b9)、[1da930c](https://github.com/Ansoukin/ClassFabric/commit/1da930ce59da9cfc35bdc03d93e84bd8a0901521)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【文档】应用内全部帮助入口统一接入 [ClassFabric 官方文档站](https://cf.ansoukin.top/docs)（[6e6c0f3](https://github.com/Ansoukin/ClassFabric/commit/6e6c0f3d17b9b672d582d6d7a0d1af6039ad2bb2)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🐛 Bug 修复

- 【界面】根治应用在电子大屏上长时间运行后拖拽调整设置窗口大小严重滞后、不跟手的问题（[fc8c440](https://github.com/Ansoukin/ClassFabric/commit/fc8c440ddf15f02849b19525bb49f6c4a5813704)、[453b6d6](https://github.com/Ansoukin/ClassFabric/commit/453b6d68d9e03a758923eaebbb82adc7d1b1a9f4)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【安装】修复使用安装程序覆盖升级后遗留旧版本目录的问题，升级完成后自动清理旧部署并在安装前检测运行中实例 by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】修复关于页贡献者名单因代理失效无法加载的问题，改为多镜像源自动顺序回退（[9ae7122](https://github.com/Ansoukin/ClassFabric/commit/9ae712285793515c382b9d353b5ecebeb875b422)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【设置】去除关于页超链接常驻下划线，并修复版本代号旁复制按钮点击无效的问题（[1632cf9](https://github.com/Ansoukin/ClassFabric/commit/1632cf9d05e88f91a4c27bcdc69e49ade03a2bf5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【界面】修复部分页面吸顶标题栏滚动时被下方内容遮挡的问题（[f7c0ada](https://github.com/Ansoukin/ClassFabric/commit/f7c0ada437a2b08ef7c9d73d945cfcc060e21f91)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【多语言】修正多处英文译文与窄列按钮文字截断，修复区域文化识别、设置页标题与天气页内联链接显示异常（[5e25e85](https://github.com/Ansoukin/ClassFabric/commit/5e25e85e49f9070717eec5bdbbc5a9bc9c5df9be)、[79759ac](https://github.com/Ansoukin/ClassFabric/commit/79759aca4908f87a6e141d34653baa886974f3ee)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【自动化】修复高级计时关机在取消或结束子进程时偶发阻塞卡顿的问题（[f19e8bf](https://github.com/Ansoukin/ClassFabric/commit/f19e8bf1d140ba5067fe70013cdaec135bbc3450)）by [**@Ansoukin**](https://github.com/Ansoukin)

## 🧹 其它变更

- 【插件】将 PixelFlow 与 FancyAnima 提醒特效原生整合进主程序，精简多余的内置插件封装层（[cd48d5f](https://github.com/Ansoukin/ClassFabric/commit/cd48d5f9203bc5085d6dd906f84fa0ee14c28de5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【构建】改进版本号生成与打包流程，确保预发布版本不影响社区插件市场与第三方插件兼容性（[973608d](https://github.com/Ansoukin/ClassFabric/commit/973608d3906a6fe107fc704b283af8fdb72228d5)）by [**@Ansoukin**](https://github.com/Ansoukin)
- 【文档】同步更新仓库根目录隐私政策文档中的运营主体、联系邮箱与数据跨境说明（[a496fd8](https://github.com/Ansoukin/ClassFabric/commit/a496fd8ba3bc83986e0a558734d46e778325f36d)）by [**@Ansoukin**](https://github.com/Ansoukin)
