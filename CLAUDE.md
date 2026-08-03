# CLAUDE.md — Emoji Flow（Unity 版）

把微信小游戏「看对了眼 / EyeLink」（Numberlink + 全覆盖）重构为 Unity 6 版本，并把核心匹配机制从**同色**改为 **emoji 关联配对**。

- 引擎：Unity **6000.0.34f1**（Unity 6 LTS）· URP 17.0.3（2D）· 新版 Input System 1.11.2
- 朝向：手机**竖屏 9:16**
- Unity 工程目录：`EmojiFlow/`
- ⚠️ Claude Code 的工作目录是其**上一级** `emoji-flow-Unity/`（`.mcp.json`、本文件、参考源码都在这里）
- 原版参考源码（只读）：`_reference-wechat/`（git clone 自 github.com/tyf9596/eyelink-wechat-minigame）

## Unity MCP（已配置，但需 Unity 开着才可用）
- 接入：本目录 `.mcp.json`，服务名 **`unityMCP`**，工具前缀 `mcp__unityMCP__*`，传输 **stdio**
- Editor 端包：`com.coplaydev.unity-mcp`（见 `EmojiFlow/Packages/manifest.json`，git `#main`）
- Server：`uvx --from mcpforunityserver==9.7.1 mcp-for-unity --transport stdio`
- ⚠️ **Unity Editor 必须开着并加载 `EmojiFlow/` 工程**，且 `Window → MCP for Unity` 里 Transport 选 **Stdio** 并 Start Session，MCP 工具才连得上
- ⚠️ **版本对齐**：`.mcp.json` 的 `mcpforunityserver==X.Y.Z` 要和包版本一致
- ⚠️ 新建/接好 `.mcp.json` 后要**重启 Claude Code**，批准项目级 `unityMCP` 服务，才会出现 `mcp__unityMCP__*` 工具

## 核心玩法契约（沿用原版铁律，不要违背）
- 棋盘上成对放置端点；玩家拖线把**一对**端点连起来；不同对的线**不能相交**。
- 通关 = **所有对都连通 且 所有非墙格被覆盖**（hasEye 或 pathColor 非空）。**严格全覆盖，无软判定。**
- **没有星级**，只有过/不过。Lose 原因两种：`moves`（步数耗尽）、`unfilled`（连通但有空格）。
- 进度解锁制：通关更高关写回解锁进度。
- 可选关卡元素：墙格（不可走、不计覆盖）、必经格（限定某对路径经过）。

## 本版的玩法改动：颜色匹配 → emoji 关联配对（用户确认 2026-06-12）
- 原版每对端点是**同色**（red↔red）。本版每对是**两个最有关系的不同 emoji**（🐶↔🦴、🐝↔🍯、🔥↔🚒……）。
- **引擎层**：把原版的 `color` 抽象成 `pairId`（整数）。每对仍只有 2 个端点，验证逻辑 = 原版（按 pairId 判断连通/碰撞/自动停靠），与"语义"无关——语义只是给玩家的"啊哈"。
- **端点显示**：pos1 显示 emojiA、pos2 显示 emojiB（两端不同字形）；连线用每对分配的一个**连线配色**渲染。
- **难度递增（用户确认）**：前期每个 emoji 只有一个显然伙伴；后期同主题放干扰项（🐶🐱🦴🐟，需挑"最相关"的连）。引擎仍按预设 pairId 验证，连错会被挡（等价于原版"撞到异色"）。
- 关卡几何**直接复用**原版 135 关（`_reference-wechat/js/classicLevels.js`）：每个 color 槽位映射成一个 emoji 关联对概念。

## 坐标约定（沿用原版）
- 关卡数据里所有坐标是 **[col, row]**（列在前）。grid 内部用 `[r][c]`。

## 目录结构（规划）
```
emoji-flow-Unity/
  .mcp.json                 Unity MCP 配置（stdio）
  CLAUDE.md                 本文件
  _reference-wechat/        原版微信小游戏源码（只读参考）
  EmojiFlow/                Unity 工程
    Assets/EmojiFlow/
      Scripts/Core/         纯逻辑层（无 MonoBehaviour）：EmojiFlowGrid 等，可单测
      Scripts/Game/         MonoBehaviour：渲染/输入/控制器/UI
      Data/                 emoji 关联对数据集 + 关卡数据（ScriptableObject/JSON）
      Art/                  emoji sprite、UI
      Scenes/               Game.unity
```

## 移植要点（原版 → C#）
- `js/classic/classicGrid.js` → `EmojiFlowGrid`（cells/paths/setPath/truncatePathTo/clearPathByIndex/countEmptyCells/areAllPairsConnected/areAllRequiredSatisfied/isLevelComplete）。`color` 改 `pairId`。
- `js/classic/classicController.js` → 控制器状态机（拖线 handleTouchStart/Move/End、双击清线、撞墙/撞异对的抖动、checkGameState 的 win/lose 判定与解锁写回）。
- `js/classic/classicRenderer.js` 是 Canvas 画的，Unity 版用 SpriteRenderer/LineRenderer/UGUI 重做，不直接移植。

## 当前状态（2026-06-13）—— 完整 9 屏 Cozy UI 已接入，可玩
完整竖切片 + 全套界面跑通：逻辑/数据/场景/渲染/输入/导航/Home/引导/设置/关卡选择/游戏中/胜负/反馈/动画/音效。Unity 工程在 `EmojiFlow/`，主场景 `Assets/EmojiFlow/Scenes/Game.unity`（`GameRoot` 挂全部组件）。**启动进 Home**（`UIController` 屏幕状态机驱动；`debugStartLevel` 只决定 Continue 续接哪一关）。详细时间线见 `docs/dev-log.md`。

### 脚本地图（`Assets/EmojiFlow/Scripts/`）
- **Core/**（纯逻辑，无 UnityEngine；可用 Unity 自带 Mono 离线编译跑 `_logic-test/Test.cs`，25 项断言）：
  - `EmojiFlowGrid`（cells/paths、连通/全覆盖判定、`color`→`pairId`、IsPairConnected、门格 RecomputeGates）
  - `GameSession`（起手/拖线/收线状态机、计步、win/lose、`AddMoves`、`SolveOnePair`=Hint、`ClearPairLine`）
  - `LevelSolver`（全局求解器：回溯+可达/死区剪枝，门/必经格感知；Hint 用它保证提示线来自完整可通关解，145 关实测 max 9ms；现局面无解时清盘救援）
  - `LevelData`/`EmojiConcept`（POCO）
- **Game/**（MonoBehaviour）：`GameController`（关卡进度/PlayerPrefs、AddMoves、UseHint、事件 OnLevelLoaded/OnBoardChanged/OnWin/OnLose）、`BoardView`（Cozy 棋盘渲染 + 碰到才显色 + 连接弹跳/涟漪）、`BoardInput`（指针→格、逐格插值）、`UIController`（**屏幕状态机 Home/Settings/LevelSelect/Game + 引导覆盖 + Cozy HUD + 胜/负面板**；OpenMoji UI 图标用 `EmojiSprites.GetByCode`）、`Feedback`（抖动/震动/烟花；`HapticsEnabled` 开关）、`Sfx`（优先加载 `Resources/Audio/<name>`(wav/ogg/mp3)，缺则程序合成兜底；SFX 受 `Muted`、BGM 受 `SetMusic`；Awake 自动补 AudioListener）、`EmojiSprites`/`RuntimeSprites`（含 `Yarn` 贝塞尔毛线弧）、`LevelRepository`。

### 视觉：Warm Cozy「Cozy Complete」（Claude Design D 方向，9 屏）
两份交接包：`_design/extracted/emoji-ui/`（v2，3 屏）+ `_design/complete/emoji-ui/`（**Cozy Complete，9 屏 = Home/Settings/LevelSelect + 引导 L1–L3 + 游戏中/过关/失败**；README 指明读 `Emoji Flow - Cozy Complete.dc.html`）。配色=12 大地色板 + 奶油底 `#F7F0E1`/`#FCF6E8`；字体 Baloo 2 + DM Sans（`Resources/Fonts/`）；UI 图标 = OpenMoji 72×72 PNG（本轮新增 13 个：⚙️⭐🔊🗺️🎁💡👣📳🤚🌐☁️📜👆，下载源见 `_analysis/download-emoji.mjs` 同一 gh CDN）。成果图 `docs/images/cozy_complete_*.png`。

### 当前玩法规则（在原版铁律上的细化，用户已确认；2026-08 改为 Flow Free 式手感）
- 端点**碰到才显色**：只有线经过的端点显配对色，伙伴端点在被连到前保持中性（保留"找伙伴"乐趣）。
- **只有连通瞬间计 1 步**；半截线（长>1）松手**原地保留**（合法状态，不清除不计步）；仅点一下不拖动不计步。
- **切线让位（Flow 式）**：新线碰到别的对的线**不算撞**——旧线从触点截断（`TruncatePathBefore`），保留断口之前的残段让位；被切的已连通线变半截，需重连。撞墙/关着的门/别人端点/别人必经格仍是 Blocked（抖动）。
- **断口可抓**：点半截线的**尾节**→ 抓住继续画；点**线身** → 一次性整条取消；双击所在对整条取消。
- **拖线渲染**：线顶点只在格心网格上；拖动中线尖=手指投影（伸进下一格 0~0.5 格 / 缩回上一段，像素级跟手，轴向滞回防抖）；Hint/被切线用 `_visLen` 生长补间/瞬时截断。
- 道具：**+5 Moves**（加步，占位无门槛）、**Hint ×3/关**（BFS 自动连一对）。
- 连通瞬间：端点 scale 弹跳 + 配对色涟漪 + ✓ 徽章 + "叮"音效。

### 屏幕导航 & 引导 & 设置（2026-06-13 本轮新增）
- `UIController` 内置屏幕状态机 `Home/LevelSelect/Settings/Game`：菜单是不透明全屏面板盖住棋盘，进菜单禁用 `BoardInput`；启动进 Home，Continue 续接 `gc.CurrentLevel`，Levels→关卡选择（滚动网格，已过✓/当前 terracotta/锁），齿轮→设置。
- **引导（2 关 + 第 3 关进入正常游玩，对照设计 B1/B2/B3）**：前 **2** 关（`GameController.IsTutorial = CurrentLevel<2`，`_analysis/patch-tutorial.mjs` 覆盖前 3 关）——L1 **1×3** 🐝→🍯「只连接」(`requireCoverage=false` 连通即过)、L2 **2×2** 🐝→🍯「填满四格」(必须蛇形)；**L3 起为正常关**（4×4 三对 🐝🍯/🐶🦴/🔑🔒，含步数+道具，无引导）。引导关隐藏 Moves、显示 💡lesson chip(「of 2」) + 教练气泡(`horizontalOverflow=Wrap` 自动换行不超框) + Skip，无步数压力（`AddMoves(900)`），棋盘在 `BoardView.ComputeLayout` 缩小下移给气泡留位。
- **引导手指动画**：`LevelData.hint` 存正确路线（[col,row] 列表）；`BoardView.BuildHint` 沿路线铺半透明虚线点 + 👆(`1F446`) 沿路线滑动循环（`HintAnim`），玩家一旦画线即 `UpdateHintVisibility` 隐藏。`requireCoverage`/`hint` 是 LevelData 新字段（默认 true / 空，JSON 省略即默认）。
- **石头墙格**：`RuntimeSprites.Stone`（圆角 + 柏林噪声暖灰斑驳，自带颜色）；`BoardView` 墙格 fill 用它（`color=white`），比原来平涂深褐更像石头。
- **设置**：音效/震动开关实装（`Sfx.Muted` / `Feedback.HapticsEnabled`，PlayerPrefs `ef_sfx/ef_vibe/...`，`GameController.ApplySettings`）；色盲/左手/音乐目前仅存 pref；Reset progress 实装（清解锁回第 1 关）。
- **底部 dock**：👣+5 Moves + 💡Hint（绿色数量角标=HintsLeft）；**失败面板**主行动改为整宽「👣 +5 Moves & keep going」，次要 ↻Try again。
- ⚠️ **UI 不能挡棋盘输入**：`BoardInput.OnDown` 一旦 `EventSystem.IsPointerOverGameObject()` 为真就 return → 全屏 HUD 容器/装饰图必须 `raycastTarget=false`（`MkImg`/`MkCircle` 已默认关，`AddButton` 才开成可点）；否则透明全屏图会让整块棋盘点不动（2026-06-13 踩过）。

### 发布 & Git（2026-06-21 新增）
- 仓库已 `git init`（之前不是 git 仓库）。`.gitignore` 排除 `Library/`、`_reference-wechat/`(外部 clone)、`Unity_Project/`(误建空工程)、`_shots/`、`_design` 大体积包、`Assets/Screenshots/`。
- 分支：**`main`**（开发，`DailyLocked=false`）/ **`release/v1.0`**（发布，`DailyLocked=true`）。两分支只差 `UIController` 一个常量；**改完功能记得同步 release**（merge/rebase）。无远程、未 push。
- `UIController.DailyLocked`=true 时把未开发的 Daily 按钮置灰 + 🔒 角标、去红点。
- 玩家初始状态默认正确：`unlocked` 默认 0（只开第 1 关）、`debugStartLevel=-1`；PlayerPrefs 设备本地、不随包发布（编辑器里测出的 unlocked 不进 build）。
- PlayerSettings 已配：包名 **`com.ambro.emojiflow`**、竖屏锁定、Android targetSdk=35（IL2CPP/ARM64、minSdk23）。**仍需手动**：① Build Settings 切到 Android（现 Windows）；② 建上传 keystore + 开签名（密钥自管）；③ 出 **.aab**；④ 换 App 图标（现默认 Unity 图标）。

### 待办
- 色盲模式接 BoardView（线色叠形状）、左手 dock 镜像、Daily/Booster 商店、关卡选择自动滚到当前关、Home 顶部音量图标做静音字形切换。

## ⚠️ Unity MCP 工作流坑（务必遵守，否则反复踩）
- **改脚本前先 `manage_editor stop`**！play 中编译会被延后 → 运行的是 stale 旧代码（表现：反射调用索引越界、状态/关卡错乱）。标准流程：stop → 改 → `refresh_unity(compile)` → 等 ready → play。
- **新增 .cs 文件**：必须 `refresh_unity(scope=all, mode=force)` 才会导入（scope=scripts 不导入新文件 → 报 "type not found"）。
- **SpriteRenderer 材质**用 `Universal Render Pipeline/2D/Sprite-Unlit-Default`，别用旧 `Sprites/Default`（URP Game 视图下贴图不采样→精灵变白）。
- **截 Overlay UI**：MCP 相机截图抓不到 Screen Space-Overlay；验证 UI 时临时把 UICanvas 切 `ScreenSpaceCamera` + `sortingOrder=100`（实机仍用 Overlay）。
- 相关记忆：[[unity-mcp-screenshot]] · [[urp-2d-sprite-shader]] · [[offline-csharp-compile]]
