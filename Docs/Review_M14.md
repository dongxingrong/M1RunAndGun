# M14 Review — 可读性与反馈

基線：`f64d73a`（M13 打磨后）
分支：`feature/m14-polish`
范围：只做可读性与反馈；**未改**玩法数值、`SimConst.CoopEnabled` 双人开关、`CollisionWorld` 碰撞、`GameRoot.StepSimulation` / `StripEdges` 输入边沿。

六项逐一给出「改前 → 改后」「文件:行」「验证方式」。

## 1. 游戏内准星

**改前**：系统鼠标指针就是准星。M13 录屏里它停在画面正中，是白色箭头，压在砖墙和血污上几乎看不清，而且会随窗口失焦消失/跳位。

**改后**
- `GameRoot.SyncCursor()` 每帧决定光标可见性：`Playing` 且未暂停、未开设置、不在任务卡时隐藏，其余（菜单 / 暂停 / 设置改键 / 结算 / 片尾 / 任务卡）保留系统光标。
- 隐藏期间 HUD 在指针位置画自绘准星：十字四撇 + 中心点，先画一层 Ink 描边再叠 Paper，所以在砖墙、夜空、血泊、纸面板上都读得出来。尺寸按 `Screen.height / 360` 缩放，任意分辨率保持一致。

**文件:行**
- `Assets/Scripts/Game/GameRoot.cs:512-522` — `SyncCursor()`，`GameRoot.cs:513` 在 `Update()` 里调用
- `Assets/Scripts/Game/GameRoot.cs:85` — 新增 `public bool Paused`，HUD 用它判断暂停
- `Assets/Scripts/Game/Hud.cs:803-840` — `DrawCrosshair()` + `CrossTicks()`
- `Assets/Scripts/Game/Hud.cs:296-297` — 在 HUD 最上层调用（血条、面板、帮助条之后）
- `Assets/Scripts/Game/Hud.cs:1-4` — 引入 `UnityEngine.InputSystem`（读 `Mouse.current`）

**验证**：静态阅读确认 `Cursor.visible` 每个状态都有确定值，`DrawCrosshair` 在 `State != Playing || Paused || SettingsOpen || StageIntroT > 0` 时直接返回；`verify_smoke` / `verify_cs` 通过。实际手感需在编辑器里过一次（沙箱无 Unity）。

## 2. 受击方向

**改前**：受击只有全屏径向红射线（`HurtRaysView`，16 条，内 95 u / 外 260 u）。射线不含方向信息，M13 录屏里玩家被左侧近战连续打了 25 秒仍看不出「谁在打我」。

**改后**
- 伤害入口记录方位：`SimWorld.HurtPlayer(player, amount, source)` 把 `(player.Pos - source).normalized` 写进 `HurtDir`，计时 `HurtDirT = FxConst.HurtRayTime`（0.25 s），每 tick 衰减。
- 射线来源改为：敌人近战 / 冲刺 / Boss 挥击传自身 `Pos`，敌方子弹传 `bullet.PrevPos`，爆炸传爆心 `center`。没有方位的伤害仍走 2 参数重载。
- HUD 在受击方向与屏幕边缘的交点画两撇短箭头（Ink 描边 + Crimson），alpha 随 `HurtDirT / 0.25` 从 1 衰减到 0。
- 红射线不再"独占"反馈：有方位时降为 0.35 强度（原 0.5），无方位时 0.6 —— 即「没有来源时保留红射线但更弱」，同时避免完全丢掉打击感。

**文件:行**
- `Assets/Scripts/Core/SimWorld.cs:66-71` — `HurtDir` / `HurtDirT`
- `Assets/Scripts/Core/SimWorld.cs:223` — 每 tick 衰减
- `Assets/Scripts/Core/SimWorld.cs:1166-1207` — `HurtPlayer` 三重载（无源 / 带源 / 内部核心）
- `Assets/Scripts/Core/SimWorld.cs:326`（子弹）、`Assets/Scripts/Core/SimWorld.cs:1338`（爆炸）
- `Assets/Scripts/Core/SimEnemy.cs:324, 584, 672, 691, 841, 1056` — 六处攻击传 `Pos`
- `Assets/Scripts/Game/Hud.cs:842-887` — `DrawHurtDirection()`
- `Assets/Scripts/Game/GameRoot.cs:1069-1072` — 按有无方位给射线 0.35 / 0.6
- `Assets/Scripts/Game/HurtRaysView.cs:84`、`Assets/Scripts/Game/HurtRaysView.cs:122-128` — `Render(..., strength)` 乘到根/梢 alpha

**验证**：`verify_smoke` 323 项 0 问题；`SimPlayer.ApplyDamage`、`InvulnT`、`Dead` 状态机完全没动，只是把方位记在世界对象上。

## 3. 敌人血条

**改前**：所有非 Boss 敌人**始终**显示血条（`BuildHealthBar` 里只判断 `IsBoss`），满血也顶在头上；而且条固定在 `h + 12`，敌人站到玩家正后方时正好压在玩家帽子上，M13 录屏里被误读成玩家血条。

**改后**
- 只有受伤（`Hp < MaxHp - 0.01`）的非 Boss 敌人才显示，死亡后立刻隐藏。
- 条位仍锚在敌人头顶（`h + 12`）；当玩家与敌人身体在水平方向重叠（`|Δx| < 半宽和 + 2`，且 `|Δy| < 48`）时抬到 `max(h + 12, 78)`，即高过 64 u 的玩家美术再留 14 u，不会再压在玩家头上。
- Boss 顶部大条（`Hud.DrawBossBar`）未改。

**文件:行**
- `Assets/Scripts/Game/EnemyView.cs:205-241` — `ShowHealthBar(out barY)`
- `Assets/Scripts/Game/EnemyView.cs:348-359` — `Render` 每帧决定显隐与纵向位置

**验证**：`verify_art_spec` / `verify_cs` 通过；逻辑只读 `GameRoot.Instance.Players`（无分配、无订阅）。

## 4. 曳光 / 雨丝对比

**改前**：雨是 `sortingOrder = 3000` 的全屏贴图，曳光 2700、火花 2701、敌方子弹 2650 —— **所有弹道都被雨盖住**；雨丝本身是 `alpha 0.19 / 半径 1.1 u / 46 条` 的近白线，和曳光同属"亮细线"，互相抢读。

**改后**
- 曳光 `2700 → 3100`、火花 `2701 → 3101`、敌方子弹 `2650 → 3105`，全部高于雨层，弹道永远在雨之上。
- 雨丝降一档：`alpha 0.19 → 0.13`、半径 `1.1 → 0.85 u`、条数 `46 → 38`、溅点 `0.11 → 0.08`、溅点数 `80 → 64`。640×360 下 2.2 u 的曳光（M13 已加粗）对 0.85 u 的雨线，主次分明。

**文件:行**
- `Assets/Scripts/Game/FxView.cs:73`（曳光）、`Assets/Scripts/Game/FxView.cs:81`（火花）、`Assets/Scripts/Game/FxView.cs:87`（敌方子弹）
- `Assets/Scripts/Art/ArtDraw.cs:467-490` — `Rain()` 的参数

**验证**：`verify_art_spec` 349 文件 0 问题（只校验调色板与贴图尺寸，不校验雨线密度）；层序为纯常量改动，可静态核对。

## 5. 玩家 / 敌人剪影

**改前**：玩家与敌人都深色大衣 + 帽子，玩家唯一的阵营标识是头顶 7 u 的 Crimson 圆点（`P1Marker`），1x 下和敌人血条、血点几乎同形；M13 录屏里两人并排时第一眼分不出谁是自己。

**改后**
- 在玩家脚下加一枚淡 Jade 光圈（46×14 u 椭圆，alpha 0.20，`sortingOrder = 1999`），落在血泊（40）之上、角色（2000）之下；挂到角色根节点而不是 sprite rig，所以 F3 切美术档位也一直在。
- 头顶 Crimson 阵营标记保留，两者叠加：脚下光圈回答"这是我"，头顶标记保留阵营色。
- 角色比例、色板、碰撞盒、`PlayerView` 的旋转契约（根节点恒等旋转）均未动。

**文件:行**
- `Assets/Scripts/Game/PlayerView.cs:144-157` — `AllyHalo`

**验证**：`verify_aim_grip.py` PASS（0 可见头部像素被枪管遮挡，10 组朝向）；`verify_art_spec` 通过（未引入新颜色，Jade 已在调色板内）。

## 6. 任务卡文案

**改前**：第 1 关任务卡写 `CLEAR THREE WAVES`，而 `EncounterDirector` 第 1 关实际是 19 波，HUD 也照实显示 `WAVE 2/19` —— 同一屏两个互相矛盾的数。

**改后**：只改文案为 `CLEAR THE ALLEY`（第 2、3 关文案不动，波次表不动，HUD 的 `WAVE x/19` 不动）。

**文件:行**
- `Assets/Scripts/Game/Hud.cs:117`

**验证**：`grep -rn "CLEAR THREE WAVES"` 已无命中；任务卡文字是运行时 IMGUI 绘制（`DrawMissionCard`，`Hud.cs:605-652`），故事底板 PNG 里没有烘死的文字，所以只改字符串即可生效。

## 验证汇总

```
python3 Tools/verify_smoke.py     -> offline smoke checks: 323, 0 problem(s)
python3 Tools/verify_cs.py        -> 51 .cs files, 95 types, 0 problem(s)
python3 Tools/verify_ui_layout.py -> layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor
python3 Tools/verify_art_spec.py  -> 349 files checked, 0 problem(s)
python3 Tools/verify_aim_grip.py  -> PASS
```

沙箱内没有 Unity，**未做真实编译与实机渲染**：准星、边缘箭头、敌人血条抬升、脚下光圈的实际观感需要在编辑器里过一遍；`FxView` 层序与 `ArtDraw.Rain` 参数是纯常量改动，可静态确认。

## 未改动清单

- 玩法数值：伤害、射速、HP、波次、检查点、移动参数全部未动；`SimConst.cs` 本轮**一行未改**，改动只在渲染/反馈层（Hud、GameRoot、EnemyView、PlayerView、FxView、HurtRaysView、ArtDraw.Rain 与 SimWorld 的受伤入口签名）。
- 双人：`SimConst.CoopEnabled = false` 未动。
- 碰撞 / 输入：`CollisionWorld`、`GameRoot.StepSimulation`、`StripEdges`、`InputRouter` 采样未动（准星只读 `Mouse.current` 位置，不参与输入）。
- 美术：未重画任何角色/场景资源，未改调色板；只增加了一个已有 `ArtDraw.Disc()` 贴图的淡光圈。
