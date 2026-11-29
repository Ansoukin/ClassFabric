# 新增功能

2.2 - Mikhail（米哈伊尔） 的新增功能。

## 移动端支持

本版本为 ClassFabric 引入了移动端支持。现在，您可以在支持的手机、平板等安卓设备上运行 ClassFabric 了！

## 框架升级

本版本将 .NET 升级到了 10.0，Avalonia 升级到了 12.1，一定程度上可提升应用的性能与稳定性。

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
