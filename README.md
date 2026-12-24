[English](#english) | [简体中文](#%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87)

# English

## COM3D2.ShapeAnimatorRE.Plugin

A modernized, Harmony-powered rewrite of **COM3D2.ShapeAnimator.Plugin**, built on **BepInEx 5** and supporting both **COM3D2 (2.x / Unity 5.6.4)** and **COM3D2.5 (3.x / Unity 2022.3)** (including KCES / CRC new bodies and sub-slot accessories).

### What's New in v1.0.0

- **Modern BepInEx 5 Architecture**:
  - Completely migrated from legacy UnityInjector / Sybaris to **BepInEx 5** (`BaseUnityPlugin`, `Config.Bind` with hot reload, `KeyboardShortcut`, `ManualLogSource`).
  - Follows the `COM3D2.PluginTemplate` multi-target layout (`.slnx`, SDK-style `.csproj`, NuGet `COM3D2.GameLibs`, automated GitHub Actions build & release pipelines).
  - Produces `COM3D2.ShapeAnimatorRE.Plugin.dll` (`net35`, Unity 5.6.4) and `COM3D25.ShapeAnimatorRE.Plugin.dll` (`net48`, Unity 2022.3.62).
- **Optimized Shapekey Pipeline (Inspired by `COM3D2.ShapekeyMaster`)**:
  - Tracks `TMorph` (and `TMorphSkin` on COM3D2.5) lifecycle directly via Harmony patches on `InitGameObject` and `DeleteObj` instead of scanning every slot every frame.
  - Pre-resolves and caches `(TMorph -> BoundEntry[MorphIndex])` mappings so Harmony prefixes on `FixBlendValues` / `FixBlendValues_Face` apply animated values with zero GC allocation and zero `Hashtable` lookups.
  - Batches dirty morph refreshes per frame: each affected `TMorph` recomputes vertices at most once per frame even when multiple sliders target the same mesh.
  - Preserves active shapekeys automatically across outfit changes and `Maid.AllProcProp` / `AllProcPropSeq`.
  - Preserves natural eye blinking and facial expression blending by default (`PreserveBlink = true`) instead of forcing `maid.boMabataki = false`.
  - Automatically resets previously controlled shapekeys back to `0` when an entry is disabled, deleted, retargeted, or renamed.
- **Full COM3D2.5 Support**:
  - Hooks both `TMorph` (legacy bodies/parts) and `TMorphSkin` (KCES / CRC bodies/parts whose `BlendValues` arrays shadow the base class).
  - Enumerates both parent and child slots in `TBody.Slot` (`CountChildren` / `goSlot[i, j]`).
- **UI & Quality-of-Life Improvements**:
  - Added real-time keyword search in the `+` shapekey picker dropdown.
  - Added trilingual UI (`Chinese`, `Japanese`, `English`) configurable via BepInEx config.
  - Added 60fps-referenced frame-time compensation (`DeltaTimeCompensation`), camera input blocking while hovering over plugin windows, and automatic migration from legacy `ShapeAnimator.xml` / `ShapeAnimator_IgnoreKeys.txt`.
  - Fixed legacy bugs: duplicate group range slider, division-by-zero / NaN in group sync, unrefreshed group master index after reorder/delete, locale-dependent float parsing, and missing config directory errors.

### Requirements

- COM3D2 (2.x) or COM3D2.5 (3.x / Unity 2022.3)
- BepInEx 5.x
- Building from source: .NET SDK 10+ and internet access to restore NuGet packages

### Build

```bash
# COM3D2 (Unity 5.6.4 / net35)
dotnet build COM3D2.ShapeAnimatorRE.Plugin.slnx -c COM3D2-Release

# COM3D2.5 (Unity 2022.3 / net48)
dotnet build COM3D2.ShapeAnimatorRE.Plugin.slnx -c COM3D25_UNITY_2022-Release
```

Artifacts:
- COM3D2: `COM3D2.ShapeAnimatorRE.Plugin/bin/Release/COM3D2/net35/COM3D2.ShapeAnimatorRE.Plugin.dll`
- COM3D2.5: `COM3D2.ShapeAnimatorRE.Plugin/bin/Release/COM3D25/net48/COM3D25.ShapeAnimatorRE.Plugin.dll`

### Installation

1. If you previously installed the legacy UnityInjector plugin, remove `COM3D2.ShapeAnimator.Plugin.dll` from `Sybaris/UnityInjector/`.
2. Copy the matching DLL (`COM3D2.ShapeAnimatorRE.Plugin.dll` for COM3D2, or `COM3D25.ShapeAnimatorRE.Plugin.dll` for COM3D2.5) into `BepInEx/plugins/` (or extract the release zip directly into your game root directory).
3. Launch the game and press **`F4`** (configurable) to toggle the UI.

### Configuration & Preset Paths

- Plugin config: `BepInEx/config/COM3D2.ShapeAnimatorRE.Plugin.cfg`
  - `[General] Enabled` (default `true`): Master toggle for shapekey control (hot reload).
  - `[General] SliderRange` (default `1.0`, range `0.1~10.0`): Maximum slider range.
  - `[General] DeltaTimeCompensation` (default `true`): Normalize animation speed against 60fps so high-refresh displays don't speed up animations.
  - `[General] PreserveBlink` (default `true`): Keep automatic blinking and facial expressions active while animating face keys.
  - `[Shortcut] ToggleUI` (default `F4`): Hotkey to open/close the panel.
  - `[UI] FontSize` (default `12`, range `8~24`): Base UI font size (scales with screen width).
  - `[UI] Language` (default `Chinese`): UI language (`Chinese`, `Japanese`, `English`).
- Presets XML: `BepInEx/config/ShapeAnimatorRE/ShapeAnimator.xml`
- Ignored shapekeys list: `BepInEx/config/ShapeAnimatorRE/ShapeAnimator_IgnoreKeys.txt`

> On first launch, if `BepInEx/config/ShapeAnimatorRE/ShapeAnimator.xml` does not exist yet, the plugin automatically searches legacy paths (such as `Sybaris/UnityInjector/Config/ShapeAnimator.xml`) and migrates existing presets.

### Credits

Original UnityInjector plugin released anonymously at `ux.getuploader.com/com3d2_mod_kyouyu/download/220` (no license included), later maintained by Lilly and InoryS. Shapekey tracking and Harmony injection architecture inspired by `COM3D2.ShapekeyMaster`.

---

# 简体中文

## COM3D2.ShapeAnimatorRE.Plugin

**COM3D2.ShapeAnimator.Plugin** 的现代化高性能重写版本，基于 **BepInEx 5**，同时兼容 **COM3D2（2.x / Unity 5.6.4）** 与 **COM3D2.5（3.x / Unity 2022.3）**（完整支持 KCES / CRC 新身体及子槽位部件）。

### v1.0.0 主要改进

- **现代化 BepInEx 5 架构**：
  - 彻底脱离旧版 UnityInjector / Sybaris，基于 **BepInEx 5** 重构（`BaseUnityPlugin`、`Config.Bind` 热重载、`KeyboardShortcut`、`ManualLogSource`）。
  - 遵循 `COM3D2.PluginTemplate` 双目标工程模板（`.slnx`、SDK 风格 `.csproj`、BepInEx NuGet 游戏库、GitHub Actions 自动构建与自动发版）。
  - 分别构建 `COM3D2.ShapeAnimatorRE.Plugin.dll`（`net35` / Unity 5.6.4）与 `COM3D25.ShapeAnimatorRE.Plugin.dll`（`net48` / Unity 2022.3.62）。
- **形态键管线深度优化（参考 `COM3D2.ShapekeyMaster`）**：
  - 通过 Harmony 钩子在 `InitGameObject` / `DeleteObj` 中精确追踪 `TMorph`（以及 COM3D2.5 的 `TMorphSkin`）的生命周期，无需每帧遍历槽位。
  - 预解析并缓存 `TMorph -> BoundEntry[MorphIndex]` 映射表，在 `FixBlendValues` / `FixBlendValues_Face` Prefix 热路径中零 GC 分配、零 `Hashtable` 查表直接注入数值。
  - 按帧合并脏网格刷新：同一 `TMorph` 即使挂有多条动画，每帧也最多只重算一次顶点网格。
  - 换装或 `Maid.AllProcProp` / `AllProcPropSeq` 执行后自动保持受控形态键，不再失效。
  - 默认保留角色自动眨眼与表情混合（`PreserveBlink = true`），不再强行关闭 `maid.boMabataki`。
  - 条目被禁用、删除、修改键名或切换角色时，自动通过绑定差量将旧形态键归零。
- **完整兼容 COM3D2.5**：
  - 同步补丁 `TMorph`（旧身体/部件）与 `TMorphSkin`（KCES / CRC 新身体/部件），避免因 `TMorphSkin` 隐藏基类 `BlendValues` 字段导致失效。
  - 完整遍历 `TBody.Slot` 的父槽位与全部子槽位（`CountChildren` / `goSlot[i, j]`），子槽位服装道具形态键同样可用。
- **界面与体验增强**：
  - `+` 形态键选择下拉框新增关键字实时搜索过滤。
  - 内置简体中文 / 日语 / 英语三语界面，可在配置文件中随时热切换。
  - 新增 60fps 基准的帧时间补偿（`DeltaTimeCompensation`）、鼠标悬停 UI 时自动拦截镜头旋转/缩放，以及旧版 `ShapeAnimator.xml` 自动检测迁移。
  - 修复原版多项缺陷：分组从动面板重复绘制幅度滑块、分组同步除零产生 `NaN`、条目上下移动/删除后主控索引错位、浮点区域格式解析失败、配置目录不存在直接报错等。

### 环境要求

- COM3D2（2.x）或 COM3D2.5（3.x / Unity 2022.3）
- BepInEx 5.x
- 源码构建需要：.NET SDK 10+ 及网络访问（自动拉取 NuGet 依赖）

### 构建方法

```bash
# 构建 COM3D2 版本 (Unity 5.6.4 / net35)
dotnet build COM3D2.ShapeAnimatorRE.Plugin.slnx -c COM3D2-Release

# 构建 COM3D2.5 版本 (Unity 2022.3 / net48)
dotnet build COM3D2.ShapeAnimatorRE.Plugin.slnx -c COM3D25_UNITY_2022-Release
```

输出产物路径：
- COM3D2：`COM3D2.ShapeAnimatorRE.Plugin/bin/Release/COM3D2/net35/COM3D2.ShapeAnimatorRE.Plugin.dll`
- COM3D2.5：`COM3D2.ShapeAnimatorRE.Plugin/bin/Release/COM3D25/net48/COM3D25.ShapeAnimatorRE.Plugin.dll`

### 安装与使用

1. 若之前安装过旧版 UnityInjector 插件，请先删除 `Sybaris/UnityInjector/` 中的 `COM3D2.ShapeAnimator.Plugin.dll`。
2. 根据游戏版本将对应 DLL（COM3D2 用 `COM3D2.ShapeAnimatorRE.Plugin.dll`，COM3D2.5 用 `COM3D25.ShapeAnimatorRE.Plugin.dll`）放入游戏目录的 `BepInEx/plugins/`（或直接将 Release 压缩包解压到游戏根目录）。
3. 进入游戏后按 **`F4`**（可在配置中修改）打开或关闭控制面板。

### 配置与预设路径

- 插件配置：`BepInEx/config/COM3D2.ShapeAnimatorRE.Plugin.cfg`
  - `[General] Enabled`（默认 `true`）：总开关（支持热重载）。
  - `[General] SliderRange`（默认 `1.0`，范围 `0.1~10.0`）：形态键滑块最大值范围。
  - `[General] DeltaTimeCompensation`（默认 `true`）：按 60fps 基准补偿帧时间，防止高刷新率下动画过快。
  - `[General] PreserveBlink`（默认 `true`）：操作脸部形态键时保持角色自动眨眼与表情混合。
  - `[Shortcut] ToggleUI`（默认 `F4`）：开关界面的快捷键。
  - `[UI] FontSize`（默认 `12`，范围 `8~24`）：基础字体大小（随屏幕宽度自动缩放）。
  - `[UI] Language`（默认 `Chinese`）：界面语言（`Chinese` / `Japanese` / `English`）。
- 动画预设：`BepInEx/config/ShapeAnimatorRE/ShapeAnimator.xml`
- 忽略键列表：`BepInEx/config/ShapeAnimatorRE/ShapeAnimator_IgnoreKeys.txt`

> 首次启动时，若 `BepInEx/config/ShapeAnimatorRE/ShapeAnimator.xml` 不存在，插件会自动检测旧路径（如 `Sybaris/UnityInjector/Config/ShapeAnimator.xml`）并自动导入迁移。

### 致谢与来源

原版 UnityInjector 插件由匿名作者发布于 `ux.getuploader.com/com3d2_mod_kyouyu/download/220`（未附带许可证），后经 Lilly、InoryS 等维护修改。形态键生命周期追踪与 Harmony 注入方案参考了 `COM3D2.ShapekeyMaster`。
