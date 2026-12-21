# 向 ClassFabric 贡献代码

<img alt="流萤比心" src="https://github.com/user-attachments/assets/cc7902f8-baa7-4a70-9fec-4792f401cdd4" height="80px"/>

❤️ 感谢您向 ClassFabric 做出贡献！您可以为本项目做出包括但不限于反馈 Bug、提出功能请求、参与翻译、贡献代码等贡献。在进行贡献前，请务必阅读以下指南。

> [!NOTE]
> ClassFabric 是 [ClassIsland](https://github.com/ClassIsland/ClassIsland) 的个人维护修改版。提 Issue、发起 PR 或参与翻译请前往 **[Ansoukin/ClassFabric](https://github.com/Ansoukin/ClassFabric)**，请勿误提至上游仓库。对上游同样有价值的通用改动，我们也会择机整理后回馈上游。

## 反馈 Bug

如果在使用 ClassFabric 的过程中遇到 Bug，可以在 [Issues](https://github.com/Ansoukin/ClassFabric/issues/new?template=BugReport.yml) 中提交 Bug 反馈。

**请务必准确地按照 Issues 模板中的要求和示例填写相关字段**（如软件版本号、更新通道、复现步骤、截图或日志），否则开发者可能难以诊断您遇到的问题。如附件包含个人路径或敏感信息，上传前请注意遮挡。

## 提交功能请求

如果您有关于 ClassFabric 新功能的想法，欢迎在 [Issues](https://github.com/Ansoukin/ClassFabric/issues/new?template=FeatureRequest.yml) 提交功能请求，或先在 [Discussions](https://github.com/Ansoukin/ClassFabric/discussions) 发起讨论。提交的功能请求应满足以下要求：

- 提交的功能在当前最新测试版 [![最新的版本号](https://img.shields.io/github/v/release/Ansoukin/ClassFabric?include_prereleases&style=flat-square&label=)](https://github.com/Ansoukin/ClassFabric/releases/) 和 [`V2.2-Mikhail` 最新提交](https://github.com/Ansoukin/ClassFabric/commits/V2.2-Mikhail/) 中尚未实现。
- 没有与此功能请求重复或相似的 [Issues](https://github.com/Ansoukin/ClassFabric/issues)。
- 提交的功能是用户广泛需要的、插件不能替代的，且符合 ClassFabric 作为**班级课表信息工具**的定位。

功能请求通常会按以下流程处理：

```mermaid
flowchart LR
    Receive["收到功能请求"] --> Check["评估与讨论"]
    Check -->|"采纳"| Dev["在开发分支实现"]
    Dev --> Preview["随 Alpha / Beta / RC 发布"]
    Preview --> Done["合入正式版并关闭"]
    Check -->|"重复 / 偏离定位 / 适合插件实现"| Close["说明原因后关闭"]
```

受限于时间和精力，**并不是所有功能请求都能立即排期处理**，还请谅解。如果您有能力，欢迎直接为本项目贡献代码。如想为上游 ClassIsland 生态的通用功能投票，也可前往上游的 [投票页面](https://github.com/ClassIsland/voting/discussions/categories/classisland)。

## 参与翻译

如果您希望参与简体中文、繁體中文或英文的界面翻译与校对，无需配置开发环境，可直接在 [Weblate](https://hosted.weblate.org/projects/classfabric/) 在线协作：

[![翻译进度](https://hosted.weblate.org/widget/classfabric/svg-badge.svg)](https://hosted.weblate.org/engage/classfabric/)

译文随源码保存在 `ClassIsland/Assets/Localization/` 目录下，随版本发布。翻译时请保留 `{0}`、`{Name}` 等占位符格式。

## 贡献代码

在为 ClassFabric 贡献代码之前，请先阅读以下指南。

下面是一些有用的资源：

- [ClassIsland 上游开发文档](https://docs.classisland.tech/dev/get-started/development.html)（工程结构与插件开发基础同样适用）
- [ClassFabric 官方文档站](https://cf.ansoukin.top/docs/)（独立文档工程维护）
- [DeepWiki 仓库结构导览](https://deepwiki.com/Ansoukin/ClassFabric)

### 贡献准则

**您为 ClassFabric 贡献的功能须遵循以下准则：**

- **稳定：** 您贡献的功能需要能尽可能稳定工作，不影响正常授课。
- **具有泛用性：** 优先考虑面向大部分用户的功能。如果需求较为专用，可以考虑以 **ClassIsland 插件** 的形式提供。
- **如果您贡献的功能比较激进，请添加功能开关，并默认禁用此功能。** 激进的功能一般指会对正常授课产生较大影响的功能。
- **能用：** 在提交补丁前，请在本地测试您实现的功能是否能正常使用。
- **遵守品牌与兼容约定：** 用户可见文案统一使用 `ClassFabric`，但项目目录、命名空间、`avares://`、`classisland://` 协议、数据目录（`%APPDATA%\ClassIsland\Data`）、上游链接和版权声明必须保留 `ClassIsland` 原名。`ClassIsland.Core.*` 为插件可见 API，**请勿为已有构造函数添加可选参数**（会导致已编译插件抛出 `MissingMethodException`），如需扩展请新增重载。
- **留意资源与界面规范：** `avares://` 资源路径区分大小写（大小写不一致会在运行时崩溃）；新增界面文案建议接入 `.resx` 资源；图标优先使用 `ClassIsland.Core.Icons.FluentIcons` 常量，避免手写 Unicode 码点；面向普通用户的报错与诊断提示应简洁易懂，技术细节可收纳至复制或高级详情中。

### 补丁质量

我们接受有瑕疵的补丁，**但希望您在提交补丁前至少满足以下要求：**

- 实现的功能能够正常编译和运行，提交前请至少在本地机器测试一次（日常验证使用 `dotnet build ClassIsland.Desktop/ClassIsland.Desktop.csproj -c Debug`，首次构建前请先执行 `git submodule update --init --recursive` 拉取子模块；无需使用 NUKE 发布脚本进行验证）。
- 我们不建议在缺乏人工审查与测试的情况下，完全依赖生成式人工智能实现并直接提交功能。

如果您持续提交低质量的补丁，我们可能会限制您继续向本项目提交内容。

> [!TIP]
> 遇到 XAML 编译缓存导致的异常时，可清理各工程下的 `obj/`、`bin/` 后重新编译。本仓库目前不包含测试工程，如无明确要求请勿自行新增。

### 分支与发布路线

ClassFabric 采用**双分支与四级更新通道**，与上游早期的分支方案不同：

- [`V2.2-Mikhail`](https://github.com/Ansoukin/ClassFabric/tree/V2.2-Mikhail)：当前主要开发分支（推进 2.2 · Mikhail 系列与 `2.1.1.6` 正式版）。新功能、重构、文档修改及当前周期的 Bug 修复，**默认均基于此分支**。
- [`master`](https://github.com/Ansoukin/ClassFabric/tree/master)：发布分支，保存当前已发布的稳定版本。

版本发布按 **Alpha（开发预览版）→ Beta（测试版）→ RC（候选验收版）→ 正式版** 的顺序推进，预览通道用户在正式版发布后可无缝转正：

```mermaid
%%{init: {'gitGraph': {'showBranches': true, 'showCommitLabel': false, 'mainBranchName': 'master'}} }%%
gitGraph
    commit tag: "2.1.1.5"
    branch V2.2-Mikhail
    checkout V2.2-Mikhail
    commit
    commit tag: "2.1.1.6-alpha.1"
    commit
    commit tag: "2.1.1.6-beta.1"
    commit
    commit tag: "2.1.1.6-rc.1"
    commit
    checkout master
    merge V2.2-Mikhail tag: "2.1.1.6"
    checkout V2.2-Mikhail
    commit
```

> [!note]
> 上图中的版本节点仅供示意。

### 提交

在本代码仓库提交时，请尽量遵守 [约定式提交规范](https://www.conventionalcommits.org/zh-hans/v1.0.0/)，并参考 [doc/Contributing/Scopes.md](./doc/Contributing/Scopes.md) 添加合适的范围（scope）。提交摘要请用一行直接描述**实际改动内容**，避免使用阶段性或进度性描述。

### 合并更改

在合并之前，请先测试您贡献的代码，确保其能够稳定运行。

您可以向 [Ansoukin/ClassFabric](https://github.com/Ansoukin/ClassFabric/pulls) 发起 Pull Request，简要描述改动内容与本地验证情况；涉及界面修改时，建议附上演示截图或视频。

## 还有疑问？

您可以在 [Discussions](https://github.com/Ansoukin/ClassFabric/discussions) 发起讨论，或加入上游 ClassIsland 社区的 [QQ 频道](https://pd.qq.com/s/grr6qwqwj) / [QQ 1 群](https://qm.qq.com/q/4NsDQKiAuQ) / [2 群](https://qm.qq.com/q/MhWCvrk7mu) 与开发者和其他用户交流。
