# 开发说明

## 目录

| 目录 | 内容 |
| --- | --- |
| `Core`、`Tools` | 播放器、界面、宿主交互与镜头 |
| `Loader` | BepInEx 加载入口 |
| `Shared/RuntimeVmd` | VMD 解析、运行时、骨架与表情适配 |
| `Shared/VmdDanceStudio` | 制作、素材检查与包生成 |
| `Locales` | 界面语言 |
| `Tests~/Integration` | 隔离宿主中的回归与截图工具 |
| `scripts` | 构建、打包和迁移脚本 |
| `docs/user`、`docs/images` | 用户说明与界面截图 |
| `docs/legacy` | 旧版使用说明 |

## 接入动作源

界面和快捷键都调用 `DancePlayerCore`。它负责播放状态、音频、切歌、角色接管与恢复。新增动作格式时，实现 `Core/DanceMotion.cs` 中的 `IDanceMotion` 接口，提供时长、进度、启停、定位和姿势采样，在资源准备完成后交给播放器。能复用现有动作源的容器只需接入资源加载。

- `.unity3d` 和 `.me` 使用 `AnimatorMotion`。宿主裁掉 `Animator.speed` 写入接口时，暂停期间每帧用 `Update(0f)` 重建定格姿势。
- `.vmdance` 和 `.vmd` 使用 `VmdMotion`。重定向、IK 和表情映射由 VMD 运行时处理。播放器接管身体采样后，运行时保留后段的镜头输出和回调。

两条路径都进入宿主的 Dance 状态。每帧先提供当前时间的基础姿势，再由 MateEngine 按用户设置叠加 Look-At。暂停只冻结舞蹈时间和音频。不能将上一帧跟随后的结果作为下一帧的基础，也不能在跟随之后再覆盖身体。

回归见 `Tests~/Integration/PlaybackEdges.cs`。用左右往返的光标输入检查播放、暂停、暂停后定位、关闭跟随和恢复播放，同时核对腿部姿势、音频与进度。

## 构建与资源

构建／打包脚本使用 PowerShell 7 和 .NET SDK。用户安装包中的迁移脚本兼容 Windows PowerShell 5。

`scripts/Build-ReviewPackage.ps1` 接收宿主 Managed、BepInEx Core、native 库、参考 PMX、第三方通知目录和独立输出目录。使用 `VerifiedPluginDirectory` 可复用已验证的完整运行文件，适用于只调整文档或包装的更新。

插件需要三个 DLL、Assets、Locales、Native 和 ThirdParty。UI 由代码生成，仍依赖配套 prefab 与主题资源；脚本类型、序列化字段和资源引用必须保持一致。

`scripts/Build-CompletePackage.ps1` 在插件包上加入 BepInEx、Doorstop 配置、宿主运行库和旧版迁移入口。安装包只带安装提示与运行所需文件；README、更新说明和详细文档在仓库维护。构建来源记录写在输出目录，安装包 manifest 只包含版本与文件校验信息。

## 界面主题

控件统一用 `DanceUi` 和 `DanceTheme`。启动时从游戏设置页和 `ThemeManager` 获取共享材质，按用途选择颜色。只调整播放器控件的顶点色，避免改动原生材质。缺少对应材质时使用内置配色。

`DanceBackdrop` 将背景放在独立的子画布上。新版复用游戏的顶部纹样和浮动爱心组件，旧版从游戏读取粒子贴图，在同一张 UI 网格上绘制远近两层。装饰不参与点击检测。切换完整和迷你模式时随面板重建，关闭面板时一起停用。

## 验证

构建通过、宿主运行、界面和动作效果分别验证。使用隔离宿主，保留原设置和插件；测试运行器不进入安装包。界面变更检查中英文、完整／迷你模式和各页面布局。

文档截图由 `Tests~/Integration/DocumentationCapture.cs` 在隔离宿主采集。示例制作字段用于展示填写方式；不导出示例草稿。

用户舞蹈读取 `MateEngineX_Data/StreamingAssets/CustomDances`；官方 Mods 舞蹈入口单独保留。

### 播放回归

只在独立的 MEAudit 游戏、用户配置和舞蹈目录运行。启用 `--cdp-audit --cdp-isolated-output`，每次启动只选一个专项。结果写入游戏副本的 `TestOutput`。检查本轮日志中的完成标记和每条断言，避免误读上一次留下的 JSON。

| 参数 | 检查内容 |
| --- | --- |
| `--cdp-theme` | 对照原生设置页，检查中英文、三页布局、迷你模式、隐藏背景、运行中调整色相和饱和度，再恢复原色。 |
| `--cdp-transition` | 切歌时采集关节变化和最长帧，检查停止与取消加载。指定 `CDP_TRANSITION_MODEL` 可用本机模型对照表情权重，需准备测试曲目。 |
| `--cdp-expression-lease` | 在播放器实际接管表情时注入闭眼状态，检查播放时清除、停播后还原。 |
| `--cdp-first` | 全新配置和空库，环境变量 `CDP_FIRST_DANCE` 指向带音乐的 .vmdance。引导中尝试播放，点击跳过，再播放、隐藏面板、停播、清空库。 |
| `--cdp-edge` | 四种格式快速切换，暂停、拖动、音频偏移、收藏、队列和切换模型。X4 可将 `CDP_TEST_PMX` 指向本机 PMX；切回默认模型前清除此变量。 |
| `--cdp-recovery` | 并发刷新、损坏动作、原地替换舞蹈包、重试、迷你面板和自动播放。 |
| `--cdp-x4` | 在 X4 导入原生 VMD，验证动作、表情、音频及同一 Unity 动画在两个播放器间的交接。 |

除首次安装外，测试素材按 `Tests~/Integration` 各用例准备，不随插件分发。首次安装和已有用户升级分别检查。游戏引导会暂时隐藏角色，角色容器由 `VRMLoader.customModelOutput` 提供。按名称查找 `Model` 可能误选同名的代理节点。

## 文档

公开变化统一写 [中文更新说明](../../CHANGELOG_zh.md) 与 [English changelog](../../CHANGELOG.md)，按 0.2 相比 0.1 汇总。字段格式见 [VMDANCE_FORMAT.md](VMDANCE_FORMAT.md)，翻译见 [LOCALIZATION.md](LOCALIZATION.md)。

本机路径、阶段性对比与安装凭证保存在忽略目录 `docs/dev/internal` 和工作区 `.audit`，不复制进用户安装包。
