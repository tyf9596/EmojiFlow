# Dev Log — Emoji Flow (Unity)

## 2026-06-12 — 阶段 A：脱离 Unity 的部分（已完成 + 已验证）

把微信小游戏「看对了眼」(github.com/tyf9596/eyelink-wechat-minigame) 重构为 Unity 版，
核心匹配从「同色」改为「emoji 关联配对」。本日完成所有不依赖 Unity Editor 的工作：

1. **工程骨架** `EmojiFlow/`：复用 Unity-mcp-demo 的 URP 2D + Input System + `com.coplaydev.unity-mcp` 配置，
   去掉 Match3 内容，产品名改 Emoji Flow，清空构建场景列表。`.mcp.json`（stdio）+ `CLAUDE.md` 就位。
2. **逻辑层移植**（`Assets/EmojiFlow/Scripts/Core/`，纯 C#，无 UnityEngine）：
   - `EmojiFlowGrid` ← 原版 classicGrid.js（color 抽象成 pairId）
   - `GameSession` ← 原版 classicController.js 的拖线/回溯/自动收线/双击清线 + win/lose 状态机 + 步数
   - `LevelData`/`EmojiConcept` 等 POCO
   - **验证**：用 Mono mcs/mono 在 Unity 外编译运行 `_logic-test/Test.cs`，**18 项断言全过**。
3. **emoji 概念目录** `Data/concepts.json`：40 个关联对，8+ 主题，tier1→3 难度档；目录内无重复字形
   （→ 任意 N 个不同概念天然字形互斥，关内分配无需处理冲突）。
4. **关卡转换** `Data/levels.json`：复用原版 135 关几何，逐对分配不同概念 + 关内唯一连线色。
   难度随关递增：早期 tier1 + 不同主题（明确）；后期 tier3 同主题聚类（如 7 个 pets 动物，干扰）。
   **校验 0 错误**；L2 几何与原版逐字段吻合；必经格(13 关)按颜色唯一映射到 pairIndex。
5. **Unity 胶水层**（`Assets/EmojiFlow/Scripts/Game/`，依赖 UnityEngine，**待 Unity 内编译**）：
   - `LevelRepository`：JsonUtility 读 levels.json/concepts.json
   - `GameController`(MonoBehaviour)：包 GameSession + 关卡进度 + PlayerPrefs 解锁制 + 事件

### 关键数据事实（来自原版分析）
- 135 关，8 色，**单关最多 15 对**；86 关复用了颜色 → 必须按「对」而非「色」分配概念。
- 网格 4x1 ~ 8x8；15 关有墙，13 关有必经格。

## 2026-06-12 — 阶段 B：Unity 场景/渲染/输入/UI（已接通 MCP 完成 + 已验证）

emoji 渲染方案：**下载 OpenMoji 彩色 PNG sprite**（用户确认）。

1. **emoji 资源**：80 个 OpenMoji 72x72 彩色 PNG → `Assets/EmojiFlow/Resources/Emoji/{码点}.png`，全部设为 Sprite。
2. **表现脚本**（`Scripts/Game/`，均编译通过）：
   - `EmojiSprites`：字形→码点→Resources.Load<Sprite> 缓存
   - `RuntimeSprites`：运行时生成圆角格子 / 圆点贴图（免美术资源）
   - `BoardView`：自适应布局；格子/端点(彩底+emoji)/LineRenderer 连线；世界↔格子换算
   - `BoardInput`：新版 Input System 指针 → 格子；起手/拖动/双击清线
   - `UIController`：代码构建 UGUI（HUD、重玩、win/lose 面板，LegacyRuntime 字体）；含 InputSystemUIInputModule 的 EventSystem
3. **场景** `Scenes/Game.unity`：正交相机（竖屏、SolidColor 深色背景）、GameRoot（4 组件）、levels/concepts JSON 已赋值。
4. **联调验证**（execute_code 在 Play 模式）：
   - 坐标往返：CellCenter→屏幕→世界→WorldToCell 精确还原 ✓
   - 解关闭环：BeginAt/ExtendTo → Session=Win、计 1 步 ✓
   - 连线渲染：`_lines[0]` 4 点、正确端点/宽度/颜色 ✓
   - emoji 上色：GPU 像素 = 金棕色；Scene view 高清图满屏彩色 emoji ✓

### 坑/经验
- **URP 2D 精灵着色器坑**：默认 SpriteRenderer 材质是 Sprite-Lit（无 2D 灯发黑）；但**别用旧内置 `Sprites/Default`**——它在 URP Game 视图下不采样贴图，emoji 变白剪影（底座靠 tint 取色所以没露馅）。正解用 `Universal Render Pipeline/2D/Sprite-Unlit-Default`。详见 [[urp-2d-sprite-shader]]。
- 相机创建时的 component_properties 没生效，clearFlags/backgroundColor 用 execute_code 重设才稳。
- MCP 截图在编辑器**未聚焦**时 ScreenCapture 取不到帧，回退相机离屏渲染；小尺寸 sprite + Scene 选中白框会让 emoji 看着像白色（实际彩色）。验证贴图色用 Blit+ReadPixels GPU 回读最可靠。详见 [[unity-mcp-screenshot]]。

## 2026-06-12 — 增量：难度曲线 / 手感 / 设计简报

- **修复真 bug**：URP 2D 下 SpriteRenderer 用 `Sprites/Default` 导致 Game 视图贴图不采样、emoji 变白 → 改 `Universal Render Pipeline/2D/Sprite-Unlit-Default`（见 [[urp-2d-sprite-shader]]）。
- **修复**：BoardView.Clear 改 `DestroyImmediate`，避免无帧刷新时延迟销毁残留旧线/旧格。
- **难度曲线**（[_analysis/curve.mjs](../_analysis/curve.mjs)）：原版空间难度已 1:1 继承（4×1→8×8、对数 1→15、步数余量 10→1.7、墙 L5 起/必经 L14 起、每 9 关一 blocker）。emoji 语义难度改为**平滑递增**（目标 tier 1→3 连续插值 + 同主题干扰聚类 0→1），重生成 levels.json：L1 🐝↔🍯 → L120/135 七动物扎堆。
- **手感反馈**（[Feedback.cs](../EmojiFlow/Assets/EmojiFlow/Scripts/Game/Feedback.cs)）：撞墙/连错棋盘抖动 + Handheld.Vibrate；通关 64 粒彩色烟花。BoardInput 加逐格插值（快速拖动不跳格）。
- **Claude Design 简报**：[docs/claude-design-brief.md](claude-design-brief.md) + [docs/images/](images/) 四张玩法图（早/中/后期/连线）。

## 2026-06-13 — 接入 Claude Design「Warm Cozy v2」视觉

从 Claude Design 交接包（`_design/extracted/emoji-ui/`）取设计：方向 **D Warm Cozy**，OpenMoji + **碰到才显色**。已在 Unity 实现并截图验证三屏：
- **配色**：屏幕 #F7F0E1、棋盘垫 #FCF6E8、格 #F0E7D2/墙 #E0D2B6、12 大地色线板（levels.json 重生成，允许 >12 对复用色）。
- **BoardView 重绘**：奶油底板 + 圆角格 + 毛线(0.375×格) + 端点垫『碰到才显色』(中性奶油→tint 18%+配对色环+✓徽章)，比例 cushion 0.875 / emoji 0.594 / ring 0.062。新增 RuntimeSprites：RoundedSoft/Check/RoundedUI(9-slice)。
- **UIController 重绘**：HUD(头部 Level/尺寸 + 返回/重玩圆钮、Moves 大号为主 + 配对圆点 + 进度条、底部 Undo/Hint 胶囊 + home 条)、过关面板(缝线✓徽章 + Next/Replay)、失败面板(展示未连对虚线 + Try again)。Undo 接 GameController.UndoLast。
- 成果图：[docs/images/cozy_game.png](images/cozy_game.png) / [cozy_win.png](images/cozy_win.png) / [cozy_fail.png](images/cozy_fail.png)。
- 坑：MCP 相机截图抓不到 Overlay UI → 验证时临时把 Canvas 切 ScreenSpaceCamera + sortingOrder 100；实机仍用 Overlay。

## 2026-06-13 — 玩法/视觉微调（用户反馈）

1. **碰到才显色改为「按单端点」**：起手只让起点 + 线显配对色，伙伴端点在被连到前保持中性（不剧透位置，保留寻找乐趣）。BoardView.RefreshEndpoints 改为按「端点是否在该对路径节点中」判定（EpView 存 r,c）。
2. **未连通松手即清**：GameSession.EndDrag 改为——只有真正连通两端才保留并计 1 步；半截/没接到一律清掉、不留悬线、不计步。离线单测加了对应断言（20 项全过）。
3. **✓ 对勾翻正**：RuntimeSprites.MakeCheck 接点改到下方。
4. 附带：进度圆点未连=空心环；过关面板加 cozy 纸屑。
- 现场 + 离线均验证通过。

## 2026-06-13 — 换字体（设计指定 Baloo 2 + DM Sans）

- 从 Fontsource(jsdelivr) 下载静态 TTF → `Resources/Fonts/`：Baloo2-Bold(700)、Baloo2-SemiBold(600)、DMSans-Regular(400)。
- UIController：标题/数字/按钮词用 **Baloo 2**（圆体，cozy 关键）；副标题用 **DM Sans**；‹ ↻ 等符号字形保留 LegacyRuntime 兜底（避免 Baloo 缺字形 tofu），按钮去掉了 ↩ ✦ › 等可能缺的前缀符号。
- 现场验证：游戏中 HUD + 过关面板字体均生效。

## 2026-06-13 — 连接动画 + 占位音效

- **连接瞬间动画**（[BoardView](../EmojiFlow/Assets/EmojiFlow/Scripts/Game/BoardView.cs)）：端点元素装进组节点；检测「连通跳变」(_wasConnected) → 两端点 scale punch 弹跳(1→1.3→1, sin 缓动) + 配对色涟漪(Circle 扩散淡出 0.45s) + ✓ 徽章。验证：每次连通生成 2 涟漪、无报错（动画瞬态，MCP 截图抓不到中间帧，实机可见）。
- **占位音效**（[Sfx](../EmojiFlow/Assets/EmojiFlow/Scripts/Game/Sfx.cs)，程序生成无素材）：connect 叮(880+1320Hz)、win 琶音(C-E-G-C)、error 咚(150+98Hz)、tap 点击。接线：连通→Connect、OnWin→Win(Feedback)、撞错→Error、起手→Tap。AudioClip.Create + SetData 程序合成。

## 2026-06-13 — 步数规则 + 道具实装（用户反馈）

- **失败尝试计步**：GameSession.EndDrag 改为——连通 +1 步；画了线却没连通（连错/半截）也 **+1 步并清线**；仅点一下没拖动不计步。让步数预算有意义。
- **底部 Undo → +5 Moves**：UIController 底栏左键改成「+5 Moves」→ `GameController.AddMoves(5)`（Session.MaxMoves += 5，仅 Playing 时）。
- **Hint 实装**：「Hint ×N」→ `GameController.UseHint()` → `Session.SolveOnePair()`（BFS 走空格自动连通第一个未连通对），每关 3 次，HUD 动态显示剩余次数。连通触发连接动画+音效。
- 离线测试 24 项全过（含失败计步、仅点击不计步、AddMoves、Hint）；现场验证 maxMoves 10→15、Hint ×3→2 且连通一对。
- 注：+5 Moves 目前无门槛（占位），生产可接广告/货币；UndoLast 方法保留未用。

## 2026-06-13 — 点已连线一次性取消（去掉分段动画）

- 之前 `TryBeginAt` 对「点在已有线上(非端点)」做 `TruncatePathTo`（截断到点击处）→ 松手再清 → 视觉上「先断一段、再消失中段」的分段动画，很怪。
- 改为：**点在已连线上 → 直接 `ClearPathByIndex` 整条清空、不进入拖动**（一帧 RefreshLines 清掉，一次性）。`GameController.BeginAt` 改为总是 `OnBoardChanged`（取消时 TryBeginAt 返回 false 但棋盘已变，需刷新）。
- 端点点击仍是「清整条 + 从端点起手重画」（清整条本就是一次性，无分段）。
- 离线测试加 #10（连通后点中段→整条一次清空、不拖动），25 项全过。

## 2026-06-13 — Cozy Complete 全套界面（Home/引导/设置/关卡选择/结算）

接 Claude Design 第二份交接包 `_design/complete/`（`Emoji Flow - Cozy Complete.dc.html`，9 屏）。把 [UIController](../EmojiFlow/Assets/EmojiFlow/Scripts/Game/UIController.cs) 扩成完整 UI + 屏幕导航（不新增 MonoBehaviour，省 MCP 接线/编译往返）。

- **屏幕状态机** `Home/LevelSelect/Settings/Game`：菜单=不透明全屏面板盖住相机渲染的棋盘；切屏时 `BoardInput.enabled` 跟随（仅 Game 可拖）。HUD 收进 `_hudRoot` 整体开关。`Start()→ShowScreen(Home)`。
- **Home**：齿轮/⭐币/🔊；大标题 + 副标题；**编织 hero**（`RuntimeSprites.Yarn` 烘焙三次贝塞尔毛线弧，🐝🍯 芥末弧 / 🐶🦴 鼠尾草弧，控制点取自设计 SVG）；terracotta「Continue · Level N」；Levels / Daily(红点)。
- **引导 L1–L3**（`GameController.IsTutorial=CurrentLevel<3`）：隐藏 Moves、显示 💡Lesson chip + 教练气泡(带尖角) + Skip tutorial；无步数压力（载入 `Session.AddMoves(900)`）。L1 恰是 4×1 🐝→🍯，天然契合「connect」。
- **设置**：AUDIO&FEEL(音效/音乐/震动) + GAMEPLAY(色盲/左手/语言) + ACCOUNT(恢复购买/隐私)；toggle 实装写 PlayerPrefs `ef_*` → `Sfx.Muted` / `Feedback.HapticsEnabled`（`GameController.ApplySettings`）；Reset progress 实装。
- **关卡选择**：进度卡 + 5 列 `GridLayoutGroup` + `ScrollRect`（135 关）；已过=奶油+✓徽章 / 当前=terracotta / 锁=灰+🔒；点可玩关→载入并进 Game。
- **dock/结算**：👣+5 Moves + 💡Hint(绿色数量角标)；失败面板主行动整宽「👣 +5 Moves & keep going」+ 次要 ↻Try again；过关「Next level ›」+「↻ Replay」。
- **新增资源/辅助**：13 个 OpenMoji UI 图标 PNG（gh CDN，同 `download-emoji.mjs` 源）；`EmojiSprites.GetByCode(hex)` 按码点直接加载（不在源码嵌 emoji 字面量）；`RuntimeSprites.Yarn` 贝塞尔描边烘焙。
- **验证**：Play 中把 UICanvas 临时切 `ScreenSpaceCamera`+`sortingOrder=100`，`manage_camera screenshot` 逐屏截（成果图 `docs/images/cozy_complete_*.png`）。两轮：首轮发现设置卡片偏下/分节标题左裁、Home hero 被 Continue 压住 → 修 `Card2` 顶对齐 / `SectionLabel` 内移 / hero 上移 → 复验通过。编译 0 错。

## 2026-06-13 — 引导前 3 关对照设计重做 + 修教练气泡超框

- **专门设计的引导关**（`_analysis/patch-tutorial.mjs` 覆盖 levels.json 前 3 关，保留其余 132 关）：
  - **L1 Connect** 3×3 🐝(0,0)→🍯(2,2)，`requireCoverage=false`（新字段）→ 连通即过、不强制铺满，专教「拖线连接」。
  - **L2 Fill** 3×3 🐶(0,0)→🦴(2,0)，严格全覆盖 → 直连留空判负、必须蛇形铺满，教「填满每格」。
  - **L3 No-cross** 4×4 🔑🔒(上排) + 🚀🌕(下排) → 两条线绕开彼此铺满，教「不能交叉」。
  - 之前前 3 关直接用原版 135 关几何（随机 emoji、4×4/5×5 多对），不适合教学；现替换为语义小关。
- **引擎**：`LevelData.requireCoverage`（默认 true，JSON 省略=true）；`GameSession.CheckGameState` 改为 `pairsDone && (!needCoverage || covered)` 才 Win，`requireCoverage=true` 时行为与原先等价。
- **修教练气泡超框**：原气泡固定屏幕位 + 棋盘占 50% 屏高且居中 → 大棋盘顶到气泡。改：气泡上移（y −470→−355）+ **引导关棋盘缩小下移**（`BoardView.ComputeLayout` 对 `IsTutorial` 用 wFrac0.64/hFrac0.40/cyFrac−0.02），气泡现干净悬在棋盘上方。
- **验证**：Play 中回放——L1 短连即 Win(empty=4)、L2 直连 Lose/Unfilled 且蛇形 Win(empty=0)、L3 两条带 Win(empty=0)。逐屏截图 `docs/images/cozy_complete_tutorial{1,2,3}_*.png`。编译 0 错。

## 2026-06-13 — 接入真实音效素材 + BGM

- 用户往 `Resources/Audio/` 放了 **tap / blocked / win / bgm_play**（mp3）。重构 [Sfx](../EmojiFlow/Assets/EmojiFlow/Scripts/Game/Sfx.cs)：
  - **加载器**：`Resources.Load<AudioClip>("Audio/<name>")` 优先，缺则回退原程序合成。tap→点击、blocked→撞墙/撞错(Error)、win→过关；**connect 仍程序合成**（未提供）。
  - **BGM**：新增第二个 AudioSource（loop），`SetMusic(on)` 由设置「Music」开关驱动（`GameController.ApplySettings`）；默认 **on**（既然放了曲子）。
  - 预留 `lose` / `ui_tap`：放同名文件即自动生效（已接钩子——`Feedback.OnLose→Sfx.Lose`、`AddButton→Sfx.UiTap`）。
- **坑**：场景**没有 AudioListener**（MCP 建场景时相机没带）→ 一切音频不响、`AudioSource.Play` 都不真正播。`Sfx.Awake` 里 `if (FindFirstObjectByType<AudioListener>()==null) AddComponent`。验证：listeners=1、Music off→停 / on→播 `bgm_play`、tap/blocked/win 加载成功。

## 2026-06-21 — 引导改 2 关 + 手指虚线动画 + 石头格（用户反馈，对照设计 B1/B2/B3）

- **引导重构为「2 课 + 第 3 关进入正常游玩」**（`patch-tutorial.mjs` 重写前 3 关，`TutorialLevels` 3→2）：
  - L1 **1×3** 🐝→🍯「只连接」(`requireCoverage=false`)；L2 **2×2** 🐝→🍯「填满四格」(必须蛇形绕满)；L3 **4×4** 三对真实关（🐝🍯/🐶🦴/🔑🔒，步数 8 + 道具，无引导）。回放验证：L1 Win、L2 直连 Lose/蛇形 Win、L3 Win(3 步)。
- **说明文字不超框**：教练气泡 `horizontalOverflow=Wrap` + 收窄(600×190) + 缩字号(38)，长句自动两行；lesson chip 改「of 2」。
- **手指 + 虚线引导动画**：`LevelData.hint`（正确路线 [col,row]）；`BoardView.BuildHint` 沿路线铺半透明虚线点 + 👆(`1F446`) 滑动循环（`HintAnim`/`PointAlong`），玩家未画线时显示、一画线 `UpdateHintVisibility` 即隐藏。L1/L2 各带 hint。
- **石头墙格**：`RuntimeSprites.Stone`（圆角 + `Mathf.PerlinNoise` 暖灰斑驳/明暗/斑点，自带颜色）；`BoardView` 墙格 fill 改用它（`color=white`）。第 5 关那两个墙格现在像石头了。
- 成果图 `docs/images/cozy_tutorial{1,2}_*.png`、`cozy_level3_real.png`、`cozy_level5_stone.png`。编译 0 错。

## 待打磨（可选，下一步）
- 色盲模式接 BoardView（线色叠形状）、左手 dock 镜像、Daily / Booster 商店、关卡选择自动滚到当前关、Home 音量图标静音字形切换。
- 音效已接 tap/blocked/win/bgm_play；**connect / lose / ui_tap 还没素材**（放进 `Resources/Audio` 同名文件即自动生效）。
- 设置行「图标↔标签」间距偏紧（可 +~20px），非阻塞小瑕疵。
