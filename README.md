# M12 Run And Gun

上海 1937，横版跑射。三关连续战役、三场 Boss 战、程序化美术 / 音频 / UI 全部在运行时生成，工程零外部素材依赖。

> **当前版本为单人**：双人本地合作（P2 加入、倒地/救援、双人结算、敌人双人缩放）暂时隐藏，代码完整保留在开关 `SimConst.CoopEnabled = false` 之后，恢复到双人只需把该常量改回 `true`（详见 §0.9）。

本 README 是 **M12 最终交付版**：包含工程结构、打开 / 运行 / 构建步骤、性能与 GC 审计结论，以及区分「离线已验证」和「必须在 Unity 编辑器里确认」的完整验收清单。

- 引擎：Unity **2022.3.23f1**（`ProjectSettings/ProjectVersion.txt`）
- 包：Cinemachine 2.9.7、Input System 1.7.0、Universal RP 14.0.11
- 输入后端：Active Input Handling = **Input System Package (New)**
- 启动场景：`Assets/Scenes/M5_Boot.unity`（首次导入自动生成，也可用 `M5 > Setup Project` 重建）
- 设计分辨率：640 × 360 设计单位（1 u = 4 px，PPU 4），窗口默认 1280 × 720
- 分支：`feature/m12-final`
- 基线：`origin/feature/m11-cutscenes` @ `5f10366`。`main` @ `24f7cc5` **不包含** `5f10366`（`main` 只到 M5 合并点），因此按规则从 M11 分支新建。

---

## 0. M12 最终修尾与验收（本批）

一句话：**把每帧分配的热点从 HUD / 分区视差 / 敌人视图上拿掉，加一个 F1 性能面板用于现场验收，修掉三处可复现的小问题，补齐构建设置不变式与最终验收文档。** 玩法数值、波次、Boss 阈值、碰撞、美术资产一律未改。

### 0.1 交付物

| 内容 | 位置 | 说明 |
| --- | --- | --- |
| F1 性能面板 | `Assets/Scripts/Game/Hud.cs` | `DebugKeys` + `DrawPerf`：帧时间 / 最差帧 / GC / 堆 / 每帧分配 / 实体 / 子弹 / 可破坏物 / tick |
| HUD 文本缓存 | `Assets/Scripts/Game/Hud.cs` | `CachedPair` / `CachedInt` / `Build*Line` / 静态表，热路径字符串只在数值变化时重建 |
| 分区视差短路 | `Assets/Scripts/Game/ParallaxCity.cs` + `Assets/Scripts/Art/ArtDraw.cs` | 同名分区直接返回；`EnvKeyOfName` 常量表不再每帧 `ToLowerInvariant()` |
| 敌人视图池 | `Assets/Scripts/Game/EnemyView.cs` + `GameRoot.cs` | 按 `ArtId` 复用 `EnemyView`（`Bind` / `Unbind` / `TakeEnemyView` / `ReleaseEnemyView`） |
| 进度键预建 | `Assets/Scripts/Game/ProgressStore.cs` | `BestTimeKeys`，菜单每帧不再拼键名 |
| 血条名常量 | `Assets/Scripts/Art/UiSkin.cs` | `ui_bar_fill_*` 三档直接选常量 |
| 全局调试键 | `Assets/Scripts/Game/GameRoot.cs` | F1 / F3 / F4 从固定步移到 `Update`，菜单 / 结算 / 字幕 / 暂停都能用 |
| 构建设置不变式 | `Assets/Editor/M5ProjectSetup.cs` | 启动场景强制第一位、启用、去重 |
| 打包命名 | `Assets/Editor/M10BuildWindows.cs` + `ProjectSettings.asset` | `M12 Run And Gun` / `M12RunAndGun.exe` / `1.2.0` |
| 离线冒烟脚本 | `Tools/verify_smoke.py` | 292 条静态断言，覆盖三关、战役流转、单人收敛、Boss、存档、设置、字体回退、F3 三档、GC 守卫、构建设置、输入直读与特效单位 |
| UI 版式校验 | `Tools/verify_ui_layout.py` | 新增 F1 面板矩形，15 个 HUD 元素无重叠 |
| 完整工程包 | `M12RunAndGun.zip` | 不含 `Library/`、`Temp/`、`obj/`、`Builds/`、历史 zip |

### 0.2 性能与 GC 审计

审计口径：Unity 每帧至少一次 `OnGUI`，所以 **OnGUI 内构造的字符串就是每帧垃圾**；固定步 60 Hz 下的模拟层（`Core/`）已全部使用结构体与预分配 `List`，本次只处理表现层与输入 / 进度读取。

| # | 热点 | 位置 | 原问题 | 修法 |
| --- | --- | --- | --- | --- |
| 1 | 分区视差 | `GameRoot.Update` → `ParallaxCity.SetZone` → `ArtDraw.EnvKeyOfName` | 每帧调用，`zoneName.ToLowerInvariant()` 每帧分配一个字符串 | `SetZone` 与上次名字做序数比较直接返回；`EnvKeyOfName` 用 10 个分区常量 switch，只有未知名字才回退 |
| 2 | HUD 数值文本 | `Hud.DrawPlayerPanels` / `DrawStatus` / `DrawBossBar` / `DrawDowned` / `DrawVictory` | `hp + "/" + max + " HP"`、`"WAVE " + n`、`"PHASE " + p`、`"x" + n`、`"REVIVING " + n%` 每帧重新分配 | `CachedPair` / `CachedInt` / `BuildWaveLine` / `BuildVictoryLine`：只在整数输入变化时重建 |
| 3 | HUD 布局字符串 | `Hud.LabelRight` | `style.CalcSize(new GUIContent(text))` 每次一个 `GUIContent` | 复用 `probe` 字段 |
| 4 | 菜单 / 结算 / 字幕 | `Hud.DrawRootMenu` / `DrawStageSelect` / `DrawResults` / `DrawCredits` | 每帧 `new string[..]`、`"STAGE " + level`、23 行字幕数组、`kills.ToString()` | 静态表 + 按 `MenuIndex` / 进度签名缓存 + 整数变化缓存 |
| 5 | 任务卡 | `Hud.DrawMissionCard` | 每帧 `order.Split(new[]{"   -   "})` | `StageCardLines` 预拆分二维表 |
| 6 | 进度键 | `ProgressStore.BestTime` | 每次 `BestTimePrefix + level` | `BestTimeKeys[4]` 预建 |
| 7 | 血条贴图名 | `UiSkin.Bar` | 每帧 `"ui_bar_fill_" + fill` | 三档常量选择 |
| 8 | 敌人视图 | `GameRoot.SyncEnemyViews` | 每波击杀 → `Destroy(GameObject)`；每波刷新 → 新 `GameObject` + 十多个 `SpriteRenderer` + 名字拼接 | 按 `ArtId` 的 `Stack<EnemyView>` 池；同种敌人重新 `Bind` 不重建子节点 |
| 9 | 粒子 | `ParticleFx` | 复核：`Particle` 是结构体，240 个渲染器启动时创建，`Consume` 无分配 | 不改，保留 240 上限 |
| 10 | 子弹 / 曳光 / 火花 / 火区 / 爆炸 | `FxView` | 复核：96 曳光 + 48 火花 + 32 敌弹 + 8 瓶 + 8 火 + 12 爆炸全部预建 | 不改 |
| 11 | 音效 | `SfxPlayer` / `MusicPlayer` | 复核：19 个 clip 启动时合成、12 路 `AudioSource` 复用、BGM 单 `AudioSource` | 不改 |

**验收口径**：F1 面板 `ALLOC` 稳定在 0.x KB/F 以下、`GC 0/0/0`（每秒零次回收）、`FRAME` ≤ 16.7 ms。注意 IMGUI 自身的绘制开销无法消除，面板只统计托管堆分配与回收次数。

### 0.3 F1 性能面板

- 位置：`U(12, 150, 190, 76)`，即 P2 面板下方、检查点面板左侧的空白带；已纳入 `Tools/verify_ui_layout.py` 的重叠 / 安全边 / 闷键区检查（15 个元素全部通过）。
- 采样：`Hud.Update`（`Time.unscaledDeltaTime`，暂停也继续计数）。
- 字段：

| 行 | 含义 |
| --- | --- |
| `FRAME 16.6 MS  60 FPS` | 指数平滑帧时间 + 平滑 FPS |
| `MAX 22.1   GC 0/0/0` | 最近 1 秒最差帧 + Gen0/Gen1/Gen2 每秒回收次数 |
| `HEAP 12.3 MB   0.4 KB/F` | 托管堆大小 + 每帧分配速率（`GC.GetTotalMemory(false)` 差分） |
| `ENT 12   BUL 3` | 存活敌人数 + 敌弹数 |
| `PROP 33   TICK 5120` | 可破坏物数 + 已跑固定步数 |

- F1 面板与操作帮助同一个开关（`Hud.ShowHelp`，默认开）。关闭后只留左下角 `F1 HELP` 折叠提示。

### 0.4 回归与修尾

已修复（可复现、离线可证）：

1. **F3 / F1 / F4 在非游戏状态失效**：这三个键原本只在 `StepSimulation()` 里读取，主菜单、关卡选择、结算、字幕、暂停时按 F3 不切档，F1 不切面板。现在统一由 `GameRoot.DebugKeys()` 在 `Update()` 最前面处理；F4 自伤仍限定在「正在游戏且未暂停」。
2. **启动场景不一定排第一**：`M5ProjectSetup.EnsureBuildSettings()` 旧实现只要路径存在于列表任意位置就 `return`，所以列表里若 Boot 在第二位、或被禁用、或重复，都不会纠正。现在每次重建列表：Boot 置顶并启用、去重、其余保持原顺序。
3. **结算页版本号残留 M10**、**暂停页提示仍写 `F1 HELP`**：统一成 M12 / `F1 HELP+PERF`。
4. 上述 §0.2 的 8 个分配热点全部处理，并用 `Tools/verify_smoke.py` 的 GC 守卫锁住（例如禁止 `LabelRight` 再出现 `new GUIContent(text)`、禁止热路径方法再出现 `+ "`）。

无法离线确认、保留在编辑器清单里的已知问题见 §5。

### 0.5 构建设置

| 检查项 | 值 | 来源 |
| --- | --- | --- |
| 启动场景 | `Assets/Scenes/M5_Boot.unity`，列表第一位且启用 | `M5ProjectSetup.EnsureBuildSettings()` 重建列表；`M10BuildWindows.Validate` 断言 `scenes[0]` |
| 场景数量 | 1（`M5_Boot` 里挂 `GameRoot`，三关在运行时构建） | `EnsureScene` 只生成这一个场景 |
| 公司 / 产品 | `cj` / `M12 Run And Gun` | `ProjectSettings.asset` |
| 版本 | `1.2.0` | `ProjectSettings.asset` |
| 默认窗口 | 1280 × 720，窗口化（`fullscreenMode: 3`），可缩放 | `ProjectSettings.asset` |
| 后台运行 | `runInBackground: 1` | `ProjectSettings.asset` |
| 色彩空间 | Linear（`m_ActiveColorSpace: 1`） | `ProjectSettings.asset` |
| 输入后端 | Input System Package（`activeInputHandler: 1`） | `ProjectSettings.asset` |

`ProjectSettings/EditorBuildSettings.asset` **不在仓库里**：它由编辑器首次导入时的 `[InitializeOnLoad]` 自动写入，避免在仓库里提交一个指向尚未生成的场景的条目。因此「场景列表正确」这条的最终证据是编辑器里 `M10 > Validate Build Settings` 打印 `result : OK`（见 §3.2）。

### 0.6 离线校验结果（本批实跑）

```text
python3 Tools/verify_cs.py
→ UI literals referenced: 22, PNGs on disk: 28
→ story literals referenced: 3, plates on disk: 3
→ UI font: GgcPress.ttf
→ 51 .cs files, 94 types declared
→ 0 problem(s)

tree-sitter C# 语法树（/tmp 下的临时脚本，未入仓库）
→ 51 files parsed, 0 syntax error(s)

python3 Tools/verify_smoke.py
→ offline smoke checks: 165
→ 0 problem(s)

python3 Tools/verify_ui_layout.py
→ HUD elements: 15, overlay plates: 3
→ fonts: title=18u, heading=13u, body=10u, small=9u, button=11u
→ layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor

python3 Tools/verify_art_spec.py
→ 28 UI assets ok / 3 cutscene plates ok
→ 349 files checked, 0 problem(s)

python3 Tools/verify_aim_grip.py
→ after fix : 0 visible head pixels across 10 sector/facing cases
→ PASS
```

- 沙箱内**没有 Unity、没有 dotnet / mono / Roslyn**。以上是括号 / `#if` / `Type.Member` / 资源字面量检查 + tree-sitter 语法树 + 静态验收断言，**不是 Roslyn / Unity 编译**。真编译见 §3.2。
- `verify_smoke.py` 的 165 条断言大多是直接读源码结构（三关 `ApplyWorld`/`Build`、`ConfirmResults` 流转、`TryJoin`、Boss 相位阈值、存档键、设置键、字体回退、F3 三档、池与缓存存在性、构建设置不变式），因此它不是「跑一遍游戏」，而是「改坏了会立刻红」。

### 0.7 需要在 Unity 编辑器里确认（本批）

- [ ] Unity 打开工程后 Console **0 error / 0 warning**（三种输入宏各一遍，见 §3.2）
- [ ] `M10 > Validate Build Settings` 打印 `result : OK`，且 `scenes in build` 只有 `Assets/Scenes/M5_Boot.unity` 一条、位于第 0 位
- [ ] 按 Play 进入主菜单，`F1` 出现性能面板，`F3` 三档循环（Placeholder → Final → Procedural）
- [ ] 第三关 33 个可破坏物 + 二十波混编 + 三阶段召唤 + 双人时，F1 面板 `FRAME` ≤ 16.7 ms、`GC 0/0/0`、`ALLOC` 接近 0
- [ ] 敌人成波刷新时不再看到帧时间尖峰（视图池生效）
- [ ] 整体目视清单见 §3.2

### 0.8 macOS 独立包热修（M12.1）

用户 macOS 独立包（Unity 2022.3.23f1 / Mono / Metal）实测：能进游戏、能开枪，但键盘完全无反应；默认画质是 Placeholder（`frames loaded: 0`）；点击时枪口出现很大的红橙色圆点。Player.log 只有 `New input system (experimental) initialized`、`[M5] Build ready. Art quality: Placeholder  frames loaded: 0  missing: 0`、`[M5] STAGE 1 started (ALLEY)  players: 1`，无异常与堆栈。根因与修复如下。

| # | 现象 | 根因（代码位置） | 修复 |
| --- | --- | --- | --- |
| 1 | 键盘不生效，鼠标正常 | 输入全部走 `InputBindings` 的运行时 action（`<Keyboard>/...`），而 `SampleKeyboardMouse` 只信 action 的读数；同时 Input System 默认 `backgroundBehavior = ResetAndDisableNonBackgroundDevices`，本作 `runInBackground = true`，窗口失焦时模拟仍在跑（时间照走）但设备被禁用 —— 与「画面在跑、键盘死、鼠标点击有反馈」完全吻合 | `InputRouter.ConfigureForStandalone()`：`Application.runInBackground = true` + `backgroundBehavior = IgnoreFocus`；新增 action 层看门狗 `ProbeActionLayer`（键被按下但 action 连续 0.35 s 读到全中性 → 切到 `RawKeyboard` 轮询并写日志）；`Keyboard.current == null` 时不再连鼠标射击一起禁用；启动写一行 `[M12] input: ...` 后端报告 |
| 2 | 默认画质 Placeholder，`frames loaded: 0` | `ArtLibrary` 的静态字段默认值就是 `ArtQuality.Placeholder`，而 `Vfx()` / `Char()` 只在 Final 档读 `Resources/Art/...`，所以独立包一张图都没加载，全部退回程序化绘制 | 默认档位改 `ArtQuality.Final`（资源缺失时仍逐张回退到 PH / 程序化，F3 仍可切三档） |
| 3 | 点击后枪口巨大红橙色圆点 | 两个单位错误叠加：① 所有 VFX PNG 都是 128×128 px、PPU 4 = **32 u**，但 `Vfx*U` 常量写的是 15 / 17 / 24 / 27 / 30.5 / 31.5，火花被放大 2.1×、血迹闪 1.9×、枪口 1.33×；② Placeholder 下 `vfx_muzzle_*` 为 null，枪口退回 `ArtDraw.Star()`（8 u 精灵），而 `Tick` 里 `scale = size`（14–26 设计单位）直接乘在 8 u 精灵上 → 画成 112–208 u 的巨块。红橙色本身来自 `ArtSpec.BloodLt (#E23B2E)` 的血迹贴花 | `ArtLibrary.VfxUnit(Sprite)` 从精灵 `bounds` 读实际跨度，`VfxCellU = 32`；`ParticleFx` 画枪口按 `size / (painted ? muzzleU : starU)`，程序化星形不再被放大 8×；`FxView` 火花 / 爆炸、`BloodView` 血斑 / 血泊 / 命中闪同样改为按精灵实际尺寸归一（画面尺寸不变，只是回到设计 u） |

玩法数值（伤害、射速、波次、Boss 阈值、碰撞、血量）一笔未动；改的都是「表现层如何把设计单位换成世界单位」和输入后端配置。

**如果重打包后键盘仍然无效**，请提供：① 新 Player.log（应含 `[M12] input: ...` 一行，能直接看到 `keyboard=...`、`keyboardEnabled=`、`background=`、`focused=`、`screen=`）；② 是否出现 `[M12] Keyboard.current is NULL` 或 `falling back to raw key polling` 警告；③ 件（A/D）之外 `Space`、`R`、`1/2/3` 是否同样无反应；④ 用鼠标点一次窗口标题栏再按键是否恢复。

### 0.9 输入直读、鼠标连续瞄准、双人隐藏（M12.2）

新的 macOS 反馈：键盘仍完全无响应（但 `F1` 能收起帮助条、`F3` 能切到 Final，说明**原始按键事件能到，只是 Input System 的 action 层拿不到键盘控制**，与上一轮推断一致）；同时鼠标开火只有水平 / 垂直 / 45° 共 8 个方向。本轮改动：

| 项 | 之前 | 现在 |
| --- | --- | --- |
| 键盘来源 | `InputBindings.KeyMove.ReadValue<float>()` 等 action 读数 | **主路径直接读 `Keyboard.current`**；`InputBindings.KeySet` 在每次重绑 / 覆盖变化后把绑定路径解析成 `Key`（`effectivePath` → `Key`），所以重绑仍然生效；解析失败时逐键回落到默认 `A/D/Space/Shift/Ctrl/J/R/G/1/2/3/Q/E` |
| 键盘为空 | 只写一条警告 | 仍写一条 `[M12] Keyboard.current is NULL` 警告，鼠标瞄准 + 开火继续可用 |
| 诊断 | 启动一行后端报告 | 另加 **每秒一行** `[M12] keys: a=… d=… space=… shift=… ctrl=… r=… g=… j=… move=… bound=…/…/… any=… focused=…`（`InputRouter.KeyboardLog = false` 可关） |
| 鼠标瞄准 | `s.Aim = SimConst.Snap8(lastAim)`，模拟层 `SimPlayer` 再 `Snap8` 一次 | 屏幕坐标 → 世界坐标得到连续方向，`InputSnapshot.SnapAim = false`，`SimPlayer` 不再吸附；子弹严格沿光标方向。手柄 / 方向键仍 `SnapAim = true`（保留 45° 吸附） |
| 角色朝向帧 | 8 向 | 不变：`PlayerView.AimDir()` 仍按最近 45° 选 8 向躯干帧 |
| 双人 | 默认可用 | `SimConst.CoopEnabled = false`：不生成 P2、无加入横幅 / F2、无 P2 面板与倒计时、结算无双人状态、敌人血量与伤害缩放归 1.0、P1 死亡直接检查点重生、设置页无 GAMEPAD 页签。双人代码全部保留在开关后 |

上一轮修复的两项（`ConfigureForStandalone` + `[M12] input:` 启动报告、Final 默认档位、VFX 单位归一）继续保留。截图显示的是 **Final 美术**（砖墙 / 角色 / 雨都是画好的 PNG），而 Final 是 M12.1（`36a816c`）才改成默认的，所以**这一版包含 `36a816c`**；但截图里没有 F1 PERF 面板是因为 `Hud.ShowHelp` 默认即为折叠态（`F1  HELP`），不代表包是旧的。请以新包 Player.log 里的 `[M12] input:` 与 `[M12] keys:` 两行做最终确认。

### 0.10 键盘通了但仍不移动 / 弹道分叉 / missing script（M12.3）

本轮 Player.log 证明输入层已经打通：`[M12] input: … keyboard=Keyboard keyboardEnabled=True … background=IgnoreFocus timeScale=1 focused=True`，且 `[M12] keys:` 每行都带着真实的 `move=-1 / +1`，`[M5] STAGE 1 started (ALLEY) players: 1` 也正常。因此问题不在采样，而在 `Snapshot → Tick → Collision` 之后。新增的排查手段与已修的隐患：

| 项 | 处理 |
| --- | --- |
| 移动丢失定位 | 新增每秒一行 `[M12] player: x=… y=… vel=… moveIn=… ground=… downed=… dead=… hitStop=… ticks=… view=synced/STALE/none`。`moveIn` 非零而 `x` 不变 → 卡在碰撞；`ticks` 不涨 → 固定步没跑；`view=STALE` → 视图绑到了旧玩家实例 |
| 出生点卡在碰撞体里 | `CollisionWorld.MoveX` 对「查询起点已重叠」的碰撞体不再判定为阻挡（否则左右都返回 0，永久钉死），并写一次 `[M12] move: starting inside collider '…'`。这是真正的卡死隐患 |
| 输入/玩家数量不一致 | `StepSimulation` 改为按 `Mathf.Min(routers.Count, players.Count)` 采样，不一致时写一次警告，避免越界异常把整帧吞掉 |
| 3 条 missing script | `M5Bootstrap` 启动时扫一遍场景，逐条打印 `[M12] missing script on scene object '<名字>' (path …)`，并汇总 `[M12] scene scan: N objects, M with a missing script`。Unity 自带的警告对象名是 `<null>`，只有这个扫描能指出是谁 |
| `frames loaded: 0` | 启动那行日志在第一次取图之前打印，Final 永远是 0（加载是惰性的）。关卡建好后补打一行 `[M12] art: Final  frames loaded: … missing: …`，这才是真实数字 |
| 一次点击 4–5 条分叉弹道 | 配置本身正确：MAUSER 1 弹丸 0° 散布、THOMPSON 1 弹丸 2.4°、ARISAKA 7 弹丸 8.5°；开火用 `FirePressed`（边沿）+ `FireCd` 双重限制，追帧补跑也不会重复开火；tracer 每颗子弹一条。为了拿到现场证据，每发加一行 `[M12] fire: <武器> pellets=… spread=… aim=… mag=… tracers+=… bullets=…` |

需要你回传的三件事（代码层无法再往下断定）：

1. 新 Player.log 里的 `[M12] player:` 与 `[M12] fire:` 两种行（各贴 3–5 条）；
2. 一次点击弹药是掉 1 还是 4–5（看 `mag=` 的变化）；
3. 出现分叉时的武器名（`[M12] fire:` 会直接写出来），以及分叉是否只在**敌人开火**时出现。

---

## 1. 快速开始



### 1.1 打开工程

1. Unity Hub → **Add** → 选择解压后的 `M12RunAndGun` 目录（含 `Assets/`、`Packages/`、`ProjectSettings/`）。
2. 用 **Unity 2022.3.23f1** 打开。首次导入会自动：
   - `Assets/Editor/ArtImportRules.cs` 把 `Assets/Resources/Art/` 下的 PNG 设为 Sprite、PPU 4、底边 pivot；
   - `Assets/Editor/M5ProjectSetup.cs` 生成 `Assets/Scenes/M5_Boot.unity` 并加入 Build Settings 第一位；
   - `Assets/Editor/M10UrpSetup.cs` 尝试启用 URP 2D（失败会打印报告，不影响运行）。
3. 如果启动场景没自动生成：菜单 `M5 > Setup Project (scene + build settings)`。
4. 打开 `Assets/Scenes/M5_Boot.unity`，按 **Play**。

### 1.2 不打开 Unity 的一键验证

```bash
python3 Tools/verify_cs.py        # 括号 / #if / Type.Member / ui_* 与 story_* 字面量 / 字体
python3 Tools/verify_smoke.py     # 292 条验收断言（三关 / 流转 / 单人收敛 / Boss / 存档 / 设置 / 字体 / F3 / GC 守卫 / 构建设置）
python3 Tools/verify_ui_layout.py # HUD 安全边 / 重叠 / 闷键区 / 9 u 字号下限
python3 Tools/verify_art_spec.py  # 349 个资源的尺寸 / 二值 alpha / 色板 / 描边 / 帧序
python3 Tools/verify_aim_grip.py  # 8 向瞄准枪管不穿头
```

五条全部退出码 0 即离线通过。这些脚本不替代 Unity 编译。

### 1.3 构建 Windows 包

1. 菜单 `M5 > Setup Project` 确保启动场景存在且排第一。
2. 菜单 `M10 > Validate Build Settings`，确认输出 `result : OK`。
3. 菜单 `M10 > Build Windows x64` → 输出 `Builds/Windows/M12RunAndGun.exe`。
   - 构建前会强制写入 Player Settings：`cj` / `M12 Run And Gun` / `1.2.0`、1280 × 720 窗口化、可缩放、后台运行、Linear、Input System。
4. 首次构建若清单里没有 `Assets/Scenes/M5_Boot.unity`，`EnsureBootScene()` 会先生成再加入。

---

## 2. 操作

设置页里的绑定列表就是当前生效键位，下表是默认值。绑定存 `M5.binds.*`，音量 / 显示存 `M10.audio.*` / `M10.display.*`。

### 2.1 P1 键鼠

| 动作 | 默认键 |
| --- | --- |
| 移动 | `A` / `D` |
| 瞄准 | 鼠标 |
| 射击 | 鼠标左键 / `J` |
| 跳跃（可二段） | `Space` |
| 冲刺 | `Left Shift` |
| 翻滚（无敌帧） | `Left Ctrl` |
| 换枪 1/2/3 | `1` / `2` / `3` |
| 上一把 / 下一把 | `Q` / `E` |
| 装填 | `R` |
| 燃烧瓶 | `G` |
| 暂停 | `Esc` |
| 菜单上 / 下 | `↑` / `↓` 或 `W` / `S` |
| 菜单确认 | `Enter` / `Space` / 手柄 A |
| 菜单返回 | `Esc` / 手柄 B |
| 设置页 | `↑/↓` 选行，`←/→` 或 `A/D` 调整 |

### 2.2 P2 手柄 / 键盘方向键（当前隐藏）

> 单人版不出现任何 P2 入口：`F2` / 手柄 `Start` 无效，HUD 无 P2 面板与加入横幅，结算无 P2 列，设置页无 GAMEPAD 键位页签。下面这段在 `SimConst.CoopEnabled = true` 后恢复。

`F2` 或任意手柄 `Start` / `A` 加入，中途也能加入。移动 = 左摇杆 / `←→`；瞄准 = 右摇杆 / `↑↓`；射击 = RT / `Enter`；跳跃 = A / `Right Shift`；冲刺 = B / `Right Ctrl`；翻滚 = X / `/`；燃烧瓶 = Y / 小键盘 `.`；装填 = 十字键下 / 小键盘 `0`；上一把 / 下一把 = LB / RB。

### 2.3 调试键（不参与重绑，M12 起全状态可用）

| 键 | 作用 |
| --- | --- |
| `F1` | 操作帮助 + **性能面板** 开 / 关 |
| `F2` | P2 加入（单人版无效，见 §0.9） |
| `F3` | 美术精度三档循环：Placeholder → Final → Procedural → Placeholder |
| `F4` | 自伤测试受击放射线（仅游戏中、未暂停） |

---

## 3. 验收清单

### 3.1 离线已验证（本批实跑，见 §0.6）

- [x] 三关构建接线：`LevelOne/Two/Three` 各有 `ApplyWorld` + `Build`，`StartLevel` 三个分支齐全，开局即写解锁存档
- [x] 战役流转：菜单 → 第一关 → 第二关 → 第三关 → 结算 → 字幕 → 菜单；`ConfirmResults` / `CheckStageClear` 逐段校验
- [x] 双人：`TryJoin`（F2 / 手柄）→ `AddPlayer` → 模拟 + 视图 + 倒下 / 救援 HUD + 结算双人行
- [x] Boss：`Boss` / `Boss2` / `Boss3` 三种绑定；62 % / 30 % 两段阈值；`EnterBossPhase2/3`；召唤重装 + 猎犬；核心开关
- [x] 存档：`M5.progress.*` 四个键、每次写入都 `PlayerPrefs.Save()`、三关最快时间、结局标记
- [x] 设置：`M10.audio.*` 三档音量、`M10.display.*` 全屏 / 五档分辨率、`ApplyDisplay` / `ApplyOnBoot`、AUDIO / DISPLAY / KEYS 三页
- [x] 字体回退：`UiFont.Load()` 在 Procedural 或缺 TTF 时返回 null；三个面板都在 `UiFont.Available` 变化时重建样式
- [x] F3 三档：`ArtQuality` 三值、`Cycle` 取模 3、`SetQuality` 清缓存并广播 `QualityChanged`，`FxView` / `ParticleFx` 订阅重建
- [x] GC 守卫：HUD 五个热路径方法内无 `+ "` / `.ToString(`；无 `new GUIContent(text)`；敌人池、粒子池、子弹池字段存在
- [x] 构建设置：Player Settings 八个字段实测值；启动场景置顶 / 启用 / 去重的代码不变式；Validate 菜单与 `result : OK` 输出
- [x] 资源：349 个 PNG 规格、二值 alpha、色板、描边、帧序全部通过；3 张 640×360 过场插画通过
- [x] 版式：15 个 HUD 元素 + 3 个全屏面板在 640×360 安全边内、无意外重叠、不压闷键区、字号 ≥ 9 u
- [x] 瞄准：8 向 + 左右手 10 组，枪管覆盖头部像素 0

### 3.2 必须在 Unity 编辑器里确认

**A. 编译与工程**

- [ ] Console：`ENABLE_INPUT_SYSTEM` 宏下 0 error / 0 warning（含 Editor 脚本）
- [ ] Console：`ENABLE_LEGACY_INPUT_MANAGER` 宏下 0 error / 0 warning
- [ ] Console：无输入宏（两个都关）下 0 error / 0 warning
- [ ] `M10 > Validate Build Settings` → `result : OK`，`scenes in build` 仅 1 条且第一位是 `M5_Boot`
- [ ] `M10 > Build Windows x64` 出包成功，双击能进主菜单
- [ ] 出包后 Player.log 首屏出现 `[M12] input: ... keyboard=... keyboardEnabled=... background=IgnoreFocus ... screen=WxH`，且 `[M5] Build ready. Art quality: Final` 的 `frames loaded` 大于 0
- [ ] macOS 独立包：键盘 A/D / Space / R / 1-2-3 均有反应，失焦再点回窗口后仍有效（详见 §0.8）

**B. 三关与战役**

- [ ] 主菜单三行关卡按钮排版正常；未解锁显示 `LOCKED` 且点击无反应；`1` / `2` / `3` 能分别开局
- [ ] 第一关：19 个可破坏物、19 波、屠夫 2000 HP、闸门 4320
- [ ] 第二关：35 个可破坏物、18 波、码头主 2400 HP、闸门 4410；10 处修正过的生成点不再卡进集装箱
- [ ] 第三关：33 个可破坏物、20 波、监守者 3200 HP、闸门 4580；三段背景（百乐门 / 后台 / No.76 顶层）切换无空白
- [ ] 平台连通性：雨棚、舞池包厢、后台猫道、后楼梯、顶层夹层都能二段跳到达，无卡死点
- [ ] 清完最后一波越过闸门 → 铁栅落下 + `ARENA SEALED` 提示；Boss 死后升起
- [ ] 结算面板 1.4 s 内不可误触；`ROLL CREDITS` 进字幕；字幕返回菜单后进度保留

**C. Boss**

- [ ] 屠夫：劈砍 + 冲撞，背后弱点多倍伤害
- [ ] 码头主：踏地 + 冲撞，55 % 阶段召唤精英 + 猎犬
- [ ] 监守者：滑步保距、点射、二阶段扇形弹幕、62 % / 30 % 两次阶段切换与对应召唤
- [ ] `CORE OPEN` 时核心脉冲发亮、承伤倍率明显提高；`CORE SHUT` 变铁灰且伤害降低
- [ ] 重装枪手：正面装甲减伤、绕后增伤，0.5 s 前摇后五连发
- [ ] Boss 战镜头拉远 1.1× 时左右不露出关卡外

**D. 单人收敛（双人隐藏）**

- [ ] 全程不出现 `PLAYER 2 - F2 OR PAD START` 横幅；按 `F2`、手柄 `Start` 均无加入
- [ ] HUD 只有 P1 面板；结算页无 `SOLO RUN` / `2 PLAYERS` 行
- [ ] 敌人血量 / 伤害无双人加成（首关杂兵 100% 血量、1.0 伤害倍率）
- [ ] P1 死亡直接进 `RESPAWN` 倒计时并在检查点复活，不出现 26 s 倒地 / 救援倒计时
- [ ] 设置 → 键位页只有 `KEYBOARD + MOUSE`，无 `GAMEPAD` 页签；`RESET BINDS` 仍在
- [ ] 把 `SimConst.CoopEnabled` 改回 `true` 重编译后，上一条 P2 双人流程仍完整可用（确认开关没有写死）

**E. 存档与设置**

- [ ] 通关第一关后退出 Play 再进，第二关可选、最快时间仍在
- [ ] 通关第三关后结局标记写入，主菜单显示 `CAMPAIGN COMPLETE`
- [ ] 设置页音量滑杆即时生效（Master × Music / SFX），重启后保留
- [ ] 全屏 / 五档分辨率切换正确，重启后保留；`RESET` 回到 1280 × 720 窗口
- [ ] 改键后立即生效并持久化；`RESET BINDS` 恢复

**F. 音频**

- [ ] 主菜单 BGM 循环无缝；三关各一首，切换关卡时淡出 / 淡入
- [ ] 暂停时 BGM duck 到静音但仍继续走，恢复时淡回
- [ ] 19 个程序化音效（枪声 / 命中 / 爆炸 / 闸门 / Boss 吼 / 死亡 / 拾取）都能听到，无爆音

**G. 字体与美术三档（F3）**

- [ ] Placeholder：PH_ 占位帧 + GGC Press 字体 + UI 纸片皮肤
- [ ] Final：正式帧（主角 51 / 屠夫 30 / 敌人 64 / 特效 15）+ 同一字体
- [ ] Procedural：全部回退代码绘制 + Unity 默认字体，不残留半套 PNG / 字体
- [ ] 三档循环时 HUD / 菜单 / 结算 / 字幕字号与版式不跳变
- [ ] 过场插画：第一 / 二关任务卡与结局插画全屏 cover，主体不被左侧纸面板遮住

**H. F1 性能面板（本批新增）**

- [ ] F1 出现 `PERF` 面板，五个字段都有读数；再按 F1 只留左下角折叠提示
- [ ] 第三关满编（33 可破坏物 + 二十波 + 三阶段召唤 + 双人）1080p 下 `FRAME` ≤ 16.7 ms
- [ ] 静止与战斗中 `GC 0/0/0`，`ALLOC` 接近 0；若出现每秒多次 Gen0，记录数值与场景
- [ ] `ENT` / `BUL` / `PROP` / `TICK` 与实际敌人、敌弹、可破坏物、固定步计数一致

---

### 3.6 CI 自测（GitHub Actions + GameCI）

工作流：`.github/workflows/unity-tests.yml`。测试：`Assets/Tests/Editor/`（**全部 EditMode**，无 asmdef，直接落在 `Assembly-CSharp-Editor`，因此能访问游戏程序集）。

**你只需要做一步：在 GitHub 仓库 `Settings → Secrets and variables → Actions` 加许可证 Secret。**

| 许可证类型 | 需要添加的 Secret |
| --- | --- |
| Personal（免费版） | `UNITY_LICENSE` —— 本机 `Unity_lic.ulf` 的**全文**内容（macOS 路径 `~/Library/Application Support/Unity/Unity_lic.ulf`，Windows `C:\ProgramData\Unity\Unity_lic.ulf`） |
| Pro / Plus | `UNITY_SERIAL`（序列号）+ `UNITY_EMAIL` + `UNITY_PASSWORD` |

工作流通过 `env` 读取这四个 secret，文件里不写任何许可证值；`GITHUB_TOKEN` 由 GitHub 自动注入，用于回写测试检查项。

**触发方式**

- 自动：push 到 `main` 或 `feature/**`、任意 `pull_request`；
- 手动：仓库 `Actions` → 左侧 **Unity CI** → `Run workflow`（`workflow_dispatch`），选目标分支后运行。macOS 构建（`Build StandaloneOSX`）**只在手动触发时**运行，且 `continue-on-error`，不会拖红整条流水线。

**任务结构**

| job | runner | 内容 |
| --- | --- | --- |
| `Unity tests (EditMode)` | `ubuntu-latest` | 许可证前置校验 → `game-ci/unity-test-runner@v4`，`testMode: all`，结果上传为 artifact `unity-test-results` |
| `Build StandaloneLinux64` / `StandaloneWindows64` / `WebGL` | `ubuntu-latest` | `game-ci/unity-builder@v4`，构建目录上传为 `build-<平台>` |
| `Build StandaloneOSX (manual)` | `macos-latest` | 仅手动触发，`continue-on-error: true` |

`concurrency` 已开启取消旧任务，`permissions` 仅 `contents: read`。

**测试覆盖（全部 EditMode，`[Test]`，不启动场景、不注入设备、不渲染）**

测试直接 `new SimWorld(LevelOne.Bounds, 1)` + `LevelOne.ApplyWorld` + `new SimPlayer(0, spawn)`，然后喂 `InputSnapshot` 调 `world.Tick(SimConst.Dt, inputs)`，也就是出问题的那条链路本身。

| 类别 | 用例 |
| --- | --- |
| 武器表 | MAUSER 1 弹丸 / 0° 散布、THOMPSON 1 弹丸、ARISAKA 7 弹丸、只有霰弹有散布 |
| 单人收敛 | `SimConst.CoopEnabled == false`；世界只模拟 1 名玩家 |
| 移动 | `MoveX = +1` / `-1` 各推进 6 tick 后 `Pos.x` 相应增减；`MoveX = 0` 水平不漂移 |
| 射击 | 单次 `FirePressed` → `ShotsFired +1`、1 子弹、1 弹道；按住 6 tick 仍只 1 发（0.26 s 冷却） |
| 瞄准 | `SnapAim=false` 时 `Aim` 不停在 45° 整数倍且为单位向量；`SnapAim=true` 时恰好落在 45° 上 |
| 碰撞 | 在玩家身上叠 `BoxCollider2D + Surface(Solid)` 后仍能移动（出生重叠不锁死） |
| 其他 | 默认键位 A/D/Space/J（走重绑解析表）、`ArtSpec` 三个关键色值、`ArtLibrary.VfxCellU == 32` |

之所以全部改成 EditMode 直构 + 直接 Tick：`InputTestFixture` 位于 Input System 包自身的测试程序集，`Assembly-CSharp-Editor` 里往往拿不到该引用；PlayMode 测试放在 `Assets/Tests/Editor` 也可能不被 PlayMode runner 发现。这两点都会让 CI 直接编译/发现失败。

**版本说明**：`com.unity.test-framework` 固定为 `1.1.33`，即 Unity 2022.3 自带版本，不需要额外解析。工程是 **2022.3.23f1c1（国内版）**，GameCI 镜像一般提供国际版 `2022.3.23f1`。若 CI 报 license 或版本不存在：

1. 先用 `workflow_dispatch` 重跑一次确认是偶发授权问题；
2. 仍失败就把 `runs-on` 换成 self-hosted 的 macOS runner（你本机已激活的 Unity 2022.3.23f1c1），并在 `with:` 里加 `customParameters` 或用 `game-ci/unity-builder@v4` 的 `buildMethod`；
3. 私有仓库的 Unity 授权每 30 天需要重新导出 `.ulf` 更新 Secret。

> 测试 C# 在本地沙箱内没有 Roslyn/Unity，无法真编译（只做了语法树校验）。**首次 CI 运行可能暴露编译错误**，按 Actions 日志修即可，不影响游戏本体。

#### 3.6.1 首次实跑结果（2026-12-17）：卡在许可证，不是代码

`Unity tests` 两个 job 都在 `Run tests` 步骤失败，日志包 `logs_135023841155.zip` 里的首错（`4_Run tests.txt`）：

```text
Unity Editor version:    2022.3.23f1 (dbb3f7c5b5c6)
[Licensing::Module] Loading manual activation license file UnityLicenseFile.ulf.
[Licensing::Client] Error: Code 400 while processing request (status: TimeStamp validation failed)
Unclassified error occured while trying to activate license.
[ERROR] Error: Docker run exited with code 1.
```

- 全程 **没有任何 `error CS`**，也没有 `Unity Test Runner` 输出 —— Unity 从未启动，编译与测试一个都没跑；
- 该 run 的 ref 是 `refs/pull/9/merge` = `03c564b`（`5a2810d` 合入 `5df5f82`），也就是**重构前**那版，所以 `InputTestFixture` 的 CS0246 风险这轮根本没被触发；
- 激活重试 5 次（20/40/80/160 s）后放弃，总耗时约 6.5 分钟，与“6 分钟失败”的 job 吻合；1 分钟失败的另一个 job 是同一类授权失败，只是没有走完重试链；
- 前面的 `Unable to update licenses. Errors: No ULF license found.,Token not found in cache` 表示**没有 Pro 序列号**可用，于是退回手工 `.ulf`，而该 `.ulf` 的 `TimeStamp validation failed`。

**原因**：Personal 版 `.ulf` 是**机器绑定**的。你在 macOS 上导出的 `Unity_lic.ulf` 无法激活 `unityci/editor` 的 Linux 容器。三条出路：

1. **（推荐，免费）在容器镜像里重新生成 Linux `.ulf`**：
   ```bash
   docker run --rm -v "$PWD/license:/license" unityci/editor:ubuntu-2022.3.23f1-linux-il2cpp-3 \
     unity-editor -batchmode -nographics -createManualActivationFile -logFile - -quit
   # 用生成的 .alf 到 license.unity3d.com 换回 Unity_v2022.3.23f1.ulf，
   # 再把 .ulf 全文写入 GitHub Secret UNITY_LICENSE
   ```
2. **Pro/Plus 座位**：改用 `UNITY_SERIAL` + `UNITY_EMAIL` + `UNITY_PASSWORD`，不需要 `.ulf`；
3. **self-hosted macOS runner**：在你本机已激活的 Unity 上跑，把 `runs-on:` 改成你的 runner 标签，并去掉/保留许可证 env 均可（本机已激活）。

工作流已加**前置校验** step：没有任何许可证 Secret 时 5 秒内 `::error::` 直接失败，不再浪费 6 分钟重试。


---

## 4. 工程结构

```text
Assets/
  Editor/
    ArtImportRules.cs          # 导入规则：Sprite、PPU 4、底边 pivot
    M5ProjectSetup.cs          # 生成 M5_Boot；M12：启动场景强制置顶 / 启用 / 去重
    M10UrpSetup.cs             # URP 2D 初始化与报告
    M10BuildWindows.cs         # Windows x64 构建 + Player Settings / 场景列表校验（M12 命名）
  Scripts/
    Core/                      # 纯模拟层，60 Hz 固定步，结构体为主
      SimWorld.cs              # 世界：玩家 / 敌人 / 子弹 / 可破坏物 / 火区 / 事件队列 / Boss 相位
      SimPlayer.cs             # 玩家：移动 / 武器 / 弹药 / 燃烧瓶 / 倒下救援
      SimEnemy.cs              # 敌人与三种 Boss（含监守者三阶段 / 核心）
      EncounterDirector.cs     # 三关波次表
      CollisionWorld.cs        # 2D 碰撞与向下查询
      BloodSim.cs / SimProp.cs / SimPickup.cs / SimProjectile.cs / SimEvents.cs / SimConst.cs
      InputSnapshot.cs / Surface.cs / WeaponDef.cs
    Game/
      GameRoot.cs              # 状态机：菜单 / 关卡 / 结算 / 字幕；M12：全局调试键 + 敌人视图池
      Hud.cs                   # IMGUI HUD、菜单、结算、字幕；M12：文本缓存 + F1 性能面板
      LevelOne/Two/Three.cs    # 三关常量 + 几何构建
      LevelBuild.cs            # 共用地形 / 道具 / 检查点 / 背景
      PlayerView.cs / EnemyView.cs / PropView.cs / PickupView.cs / ArenaGateView.cs
      FxView.cs / ParticleFx.cs / BloodView.cs / HurtRaysView.cs
      ParallaxCity.cs          # 五层视差（M12：同名分区短路）
      CameraRig.cs / SpriteFactory.cs
      InputRouter.cs / InputBindings.cs
      PauseMenu.cs / SettingsPanel.cs / GameSettings.cs
      SfxPlayer.cs / AudioDirector.cs / MusicPlayer.cs
      ProgressStore.cs         # 解锁 / 最快时间 / 结局（M12：预建键名）
      M5Bootstrap.cs           # 任意场景兜底启动
    Art/
      ArtSpec.cs / ArtLibrary.cs / ArtDraw.cs / UiSkin.cs / UiFont.cs
  Resources/
    Art/Char|PH|VFX|Weapon|Env|UI|Story|Cover
    Fonts/GgcPress.ttf
  Scenes/                      # M5_Boot.unity 首次导入时生成（不入库）
Tools/
  verify_cs.py                 # 语法 / 引用 / 字面量 / 字体
  verify_smoke.py              # M12 165 条离线验收断言
  verify_ui_layout.py          # HUD 版式（含 F1 面板）
  verify_art_spec.py           # 资源规格
  verify_aim_grip.py           # 8 向瞄准枪管
  gen_*.py                     # 美术 / 字体 / 插画生成器（工程运行时不依赖）
  preview_layout.py            # 关卡布局预览
ProjectSettings/               # ProjectVersion 2022.3.23f1、M12 Player Settings
```

---

## 5. 已知限制与未修问题

1. **没有 Unity PlayMode 自动化测试**：本批离线证据是静态检查 + 语法树，真编译、IMGUI、Input System 重绑、音频、出包仍需编辑器。
2. **IMGUI 自身仍会分配**：本次清掉的是我们自己的字符串与 `GUIContent`；Unity IMGUI 内部按控件分配，无法消除。F1 面板的 `ALLOC` 是托管堆差分，含这部分。
3. **P2 方向键兜底不可重绑**：可重绑的是 P1 键鼠与手柄。
4. **多手柄共用一套绑定**：两个手柄都会驱动 P2。
5. **暂停只冻结模拟**：闸门升降、掉落物浮动、火焰闪烁、BGM duck 仍走渲染时间。
6. **存档只保存进度**：解锁、三关最快时间、结局标记；不保存关内检查点、血量、武器状态。
7. **没有从 M4 存档键迁移**：`M4.progress.*` / `M4.binds.*` 不会带到 `M5.*`。
8. **音效是单声道 2D 占位**：12 路复用，无 3D 衰减。
9. **粒子上限 240 / 音效事件 64 每帧**：极端连锁会丢弃多余事件（有意保护）。
10. **可破坏物贴花悬空**：箱子打碎后箱顶血迹不跟随消失。
11. **Boss 拉远破坏严格像素对齐**：198/180 非整数倍。
12. **闸门是单面封锁**：关闭后玩家与敌人都不能通过，没有破门路线。
13. **没有本地化**：HUD / 菜单 / 结算 / 字幕均为英文占位。
14. **第三关背景是运行时绘制的大贴图**：Paramount / HqTop 1800×360、Backstage 1600×360，首次进入有一次创建开销（F1 面板可观测到单帧尖峰）。
15. **字幕不做逐行淡入**：整段匀速滚动，进入 0.8 s 后才允许确认。
16. **敌人视图池按 `ArtId` 分组**：池上限等于单关峰值同种敌人数；跨关不清空（无泄漏，但内存不回落）。
17. **`EditorBuildSettings.asset` 由编辑器生成**：仓库里没有该文件，所以「场景列表正确」只能在编辑器 / CI 的 Unity 里证伪。

---

## 6. 交付与提交

- 分支：`feature/m12-final`
- 基线：`origin/feature/m11-cutscenes` @ `5f10366`（`main` @ `24f7cc5` 不含它）
- 交付物：`M12RunAndGun.zip`（完整工程，不含 `Library/`、`Temp/`、`obj/`、`Builds/`、历史 zip）+ 本 README
- 本批改动：`Hud.cs`、`GameRoot.cs`、`EnemyView.cs`、`ParallaxCity.cs`、`ArtDraw.cs`、`UiSkin.cs`、`ProgressStore.cs`、`PauseMenu.cs`、`M5ProjectSetup.cs`、`M10BuildWindows.cs`、`ProjectSettings.asset`、`Tools/verify_ui_layout.py`、新增 `Tools/verify_smoke.py`
- 未改动：`Assets/Scripts/Core/`、`LevelOne/Two/Three.cs`、`LevelBuild.cs`、`Assets/Resources/`（玩法、碰撞、资产零改动）
- 离线验收：§0.6 五条脚本 + tree-sitter 全绿
- 推送：见本次任务最终报告；若远端拒绝，附原始错误，不反复重试

---

## 7. 里程碑

| 批次 | 内容 |
| --- | --- |
| M1 | 单场景斜坡原型 |
| M2 | 连续关卡、视差、敌人骨架 |
| M3 | 可破坏物、Boss 闸门、掉落、暂停重绑、程序化音效 |
| M4 | 第二关（码头 / 仓库 / 装载区） |
| M5 | 三关战役、第三关百乐门 / No.76、监守者 |
| M6 | 正式美术 P1（主角 51 帧、屠夫 30 帧、敌人 64 帧、特效 15 帧） |
| M7 | 美术 P2：特效接入、武器挂件、8 向躯干、spy / ijaspy |
| M8 | 五层视差分区背景、四档掩体三态、上瞄枪管穿头修复 |
| M9 | UI 与品牌视觉：纸片 / 月份牌皮肤、主菜单、关卡选择、结算字幕 |
| M10 | 四段程序化 BGM、统一混音、设置页、URP 2D、Windows 构建 |
| M11 | 三张月份牌过场插画、GGC Press UI 字体、燃烧瓶手持 / 前摇 |
| M12 | 性能与 GC 审计（HUD / 分区 / 敌人视图）、F1 性能面板、全局调试键、构建设置不变式、最终验收文档 |
