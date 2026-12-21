# 02 · 架构

> 目标：能在 10 分钟内说清「一帧里发生了什么」。所有引用都是当前 `989ca05` 的真实位置。

---

## 1. 技术栈

| 层 | 选型 | 位置 |
| --- | --- | --- |
| 引擎 | Unity `2022.3.23f1` | `ProjectSettings/ProjectVersion.txt` |
| 渲染 | URP 2D `14.0.11`，Linear 色彩空间 | `Assets/Editor/M5ProjectSetup.cs`、`ProjectSettings/GraphicsSettings.asset` |
| 输入 | Input System `1.7.0`，`activeInputHandler = 1`（只走新输入） | `ProjectSettings/ProjectSettings.asset` |
| 相机 | Cinemachine `2.9.7` 包在，但跟随逻辑自写 `CameraRig` | `Assets/Scripts/Game/CameraRig.cs` |
| 物理 | **不用 `Rigidbody2D`**，`Physics2D.BoxCastNonAlloc` 只做查询 | `GameRoot.SetupServices()` 里关掉重力与触发器命中 |
| 脚本后端 | Mono | `ProjectSettings/ProjectSettings.asset` |
| 分辨率 | 设计画布 640×360，UI 以 `Screen.height / 360` 缩放 | `Assets/Scripts/Art/ArtSpec.cs` |

两个硬约束：

1. **世界 1 Unity 单位 = 1 设计单位（u）**；贴图按 PPU 4 导入（1 u = 4 px 源图）。UI 用「y 向下」的设计坐标，世界用「y 向上」，靠 `ArtSpec` 的换算常量对齐。
2. **启动场景与构建列表**：`Assets/Scenes/M5_Boot.unity` 与 `ProjectSettings/EditorBuildSettings.asset` 当前都在仓库里；`M5ProjectSetup` 只在缺失时补建场景并写入列表。构建前用 `M10 > Validate Build Settings` 复核「启动场景唯一且第 0 位」。（README §5.17 说「仓库里没有该文件」是 M12 当时的状态，以当前树为准。）

---

## 2. 启动流程

```
M5_Boot 场景
  └─ M5Bootstrap.Awake()            // 没有 GameRoot 就建一个，保证任意场景可跑
       └─ GameRoot.Awake()          // 单例 + SetupServices() + GameSettings.ApplyOnBoot() + EnterMenu()
            ├─ SetupServices()      // 相机、视差、FX、血、HUD、暂停、设置、音频、拾取视图
            └─ EnterMenu()          // 清场 → state = Menu → 菜单 BGM
```

| 步骤 | 位置 |
| --- | --- |
| 引导 | `Assets/Scripts/Game/M5Bootstrap.cs:5-23` |
| 初始化顺序 | `Assets/Scripts/Game/GameRoot.cs:101-107` |
| 服务装配（相机/视差/HUD/音频/池） | `Assets/Scripts/Game/GameRoot.cs:109-165` |
| 进入菜单 | `Assets/Scripts/Game/GameRoot.cs:166-191` |
| 开一关 | `Assets/Scripts/Game/GameRoot.cs:194-305`（`StartLevel`：建 `SimWorld` → `Level*.ApplyWorld` → `Level*.Build` → 生成玩家 → `state = Playing`） |

状态机只有四态：`Menu / Playing / Results / Credits`（`Assets/Scripts/Game/GameRoot.cs:8-13`）。暂停不是状态，是 `PauseMenu.Paused` 叠加在 `Playing` 上。

---

## 3. 固定 60 Hz 模拟 + 插值渲染

核心循环在 `GameRoot.Update()`（`Assets/Scripts/Game/GameRoot.cs:595-624`）：

```
accumulator += min(deltaTime, MaxFrame)
while accumulator >= 1/60:
    StepSimulation()          // 采样输入 → world.Tick() → 插值系数归零
    accumulator -= 1/60
alpha = accumulator * 60      // 0..1，交给所有 View 做 Lerp
RenderWorld(alpha)
```

| 机制 | 位置 | 说明 |
| --- | --- | --- |
| 固定步 | `Assets/Scripts/Core/SimConst.cs:8-9` | `TickRate = 60`，`Dt = 1/60` |
| 单帧 tick 上限 | `Assets/Scripts/Game/GameRoot.cs:781-859` | guard 防止卡顿后一次补上百 tick |
| 输入边沿保留 | 同上 | 没 tick 的帧里按下的边沿先「存起来」，tick 后再 `StripEdges()` 清掉，避免掉输入或重复触发 |
| 渲染插值 | `Assets/Scripts/Game/PlayerView.cs:159-203`、`EnemyView.Render` | `Lerp(PrevPos, Pos, alpha)`，模拟频率与显示帧率解耦 |
| 暂停 | `PauseMenu` | 只冻结模拟；闸门、掉落物浮动、火焰闪烁、BGM duck 仍走渲染时间（README §5.5） |

这条设计的收益：60 Hz 下手感与录像/回放一致，120/144 Hz 屏只是多画几帧插值；代价是**所有玩法逻辑不能依赖 `Time.deltaTime`**，必须用 `SimConst.Dt`。

---

## 4. 模拟世界

`SimWorld` 是唯一的玩法状态容器（`Assets/Scripts/Core/SimWorld.cs:20-40`）：

```
Players / Enemies / Bullets / Props / Fires / Bottles / Explosions
Tracers / Sparks / Pickups / SfxEvents / ParticleEvents / Blood / Director
```

一个 tick 的顺序（`Assets/Scripts/Core/SimWorld.cs:148-179`）：

```
Director.Tick()      波次触发、Boss 闸门、清波判定
TickPlayers()        状态机、移动、瞄准、开火、换弹、死亡/重生
TickEnemies()        AI 状态机、攻击、受击硬直
TickBullets()        敌方投射物推进 + 命中
TickBottles()        燃烧瓶抛物线
TickFires()          火焰区域伤害
TickProps()          可破坏物
TickPickups()        掉落拾取
TickGate()           闸门升降
TickCoop()           救援 / 倒地（CoopEnabled=false 时直接跳过）
TickCheckpoints()    检查点触发与重生点解析
清理死亡实体
```

关键玩家状态都在 `SimPlayer`：`Tick()` 在 `Assets/Scripts/Core/SimPlayer.cs:310-386`（冷却、跳跃缓冲、8 向瞄准、朝向、翻滚、冲刺），开火在 `:548-586`。

---

## 5. 运动学控制器与 Physics2D 查询

没有刚体，移动全靠 `CollisionWorld` 两段式求解：

| 方法 | 位置 | 要点 |
| --- | --- | --- |
| `MoveX` | `Assets/Scripts/Core/CollisionWorld.cs:39-105` | `BoxCastNonAlloc`；忽略单向平台；处理「起点已在墙里」；最后按 `Skin` 回拉 |
| `MoveY` | `Assets/Scripts/Core/CollisionWorld.cs:107-181` | 下落/上升分开；单向平台只在「从上方下落且脚底高于平台顶」时接住；落地把脚底吸附到表面；`Skin = 0.01` 防抖 |
| `RaycastSolid` | 同文件 | 射击/重生点探测用的实心射线 |
| `SolidTopBelow` | 同文件 | 检查点重生时向下找最近实心地面 |

手感参数（`Assets/Scripts/Core/SimConst.cs:24-62`）：

| 量 | 值 |
| --- | --- |
| 跑速 / 地面加速 / 地面减速 / 空中加速 | 162 / 2600 / 3200 / 1600 u/s² |
| 跳跃初速 / 重力 / 下落重力倍率 / 最大下落 | 352 / 1000 / 1.35 / 680 |
| Coyote / 跳跃缓冲 | 0.1 s / 0.12 s |
| 冲刺 / 时长 / 冷却 | 430 u/s / 0.17 s / 1.25 s |
| 翻滚 / 时长 / 冷却 | 250 u/s / 0.4 s / 0.45 s |
| 受伤无敌 | 0.4 s |
| 碰撞 skin | 0.01 u |
| 玩家 / 傀儡 / IJA / 重装 / Boss 碰撞盒 | 24×56 / 22×50 / 24×52 / 30×58 / 36×88 |

`Physics2D.gravity = zero`、`queriesHitTriggers = false` 在 `GameRoot.SetupServices()` 里强制设置，保证查询结果只由关卡几何决定。

---

## 6. 射击：hitscan + 线性最近命中

`SimWorld.SpawnShot(player, def)`（`Assets/Scripts/Core/SimWorld.cs:943-1040`）：

1. 枪口 = 玩家中心 + 身高 62% + `Aim × (半宽 + 0.08)`。
2. 每颗弹丸：先 `Collision.RaycastSolid(muzzle, aim, Range)` 得到墙距，截断射线。
3. 遍历 `Enemies` / `Props`，用 `SimGeom.SegmentRect` 求最近交点 `t`，**取最小 t**（敌人与可破坏物同一优先级，谁近打谁）。
4. 命中敌人 → `Blood.Spray` + `DamageEnemy` + 血肉粒子 + 命中音 + 火花；命中物 → `DamageProp`。
5. 每发都追加枪口火花（M13）+ 曳光 `Life = 0.07`；`TotalShots / TotalHits` 用于结算命中率。

**没有空间哈希**：命中判定就是线性遍历。当前同屏实体最多几十个，线性扫描的成本远低于维护哈希的复杂度，所以这里刻意不做——不要因为看到「空间哈希」的说法就去加。

敌方投射物相反：`SimWorld.Bullets` 是真实飞行的实体（`Assets/Scripts/Core/SimProjectile.cs`），玩家可以躲，渲染在 `FxView.RenderBullets`。

---

## 7. 对象池

| 池 | 位置 | 键 / 容量 |
| --- | --- | --- |
| 敌人视图 | `Assets/Scripts/Game/EnemyView.cs:51-81` | `RigKeyOf` = ArtId + `heavy/dockmaster/overseer` 后缀；按单关峰值预分配，跨关不清空 |
| 短命特效 | `Assets/Scripts/Game/FxView.cs:14-110` | 曳光、火花、敌方子弹、燃烧瓶、火焰、爆炸各自定容 |
| 血迹 | `Assets/Scripts/Game/BloodView.cs` | 贴花 24 上限 FIFO；血泊独立池 |
| 拾取物 | `Assets/Scripts/Game/PickupView.cs:22-50` | 最多 40 组 glow/icon |
| 粒子 | `Assets/Scripts/Game/ParticleFx.cs` | 上限 240，超出丢弃 |
| 音效事件 | `SimWorld.SfxEvents` | 每帧上限 64，超出丢弃（有意保护） |

池的意义：60 Hz 固定步 + 同屏几十敌人时，`Instantiate/Destroy` 会带来尖峰与 GC；所有 View 只在池里开关 `SpriteRenderer`。

---

## 8. 数据驱动

| 数据 | 位置 | 形态 |
| --- | --- | --- |
| 武器表 | `Assets/Scripts/Core/WeaponDef.cs` | `WeaponDef` 只读字段 + `WeaponTable` 静态三把 |
| 全局常量 | `Assets/Scripts/Core/SimConst.cs` | `const`，含双人开关 |
| 关卡几何 | `Assets/Scripts/Game/LevelOne/Two/Three.cs` | `ApplyWorld()` 加碰撞盒，`Build()` 建视图；`LevelBuild` 提供 `Box/OneWay/Crate/Stone/Container` |
| 波次表 | `Assets/Scripts/Core/EncounterDirector.cs` | `new Wave { x, trigger, spawns[] }`，按区段线性排列 |
| 美术规格 | `Assets/Scripts/Art/ArtSpec.cs` | 画布、PPU、安全边距、全套命名色 |
| 资源加载 | `Assets/Scripts/Art/ArtLibrary.cs` | `ArtQuality = Final / Placeholder / Procedural`，缺图逐级回退 |
| 存档 | `Assets/Scripts/Game/ProgressStore.cs` | `PlayerPrefs`：`M5.progress.level2/level3/ending/bestTime*` |
| 设置/重绑 | `Assets/Scripts/Game/GameSettings.cs`、`InputBindings.cs` | `PlayerPrefs` 序列化 |

改数值只改表，不碰逻辑；新增一波敌人只是往 `Waves*` 里加一条。

---

## 9. 输入

```
InputRouter.Sample()  → InputSnapshot { Move, Aim, FirePressed/Held, Jump..., SwitchSlot, CycleWeapon, Reload, Molotov }
     → GameRoot.StepSimulation() 采样并缓存边沿
          → SimPlayer.Tick() 消费
```

| 点 | 位置 | 说明 |
| --- | --- | --- |
| 设备与重绑 | `Assets/Scripts/Game/InputRouter.cs`、`InputBindings.cs` | 键盘/鼠标/手柄；绑定存档 |
| 鼠标连续瞄准 | `InputRouter` | 鼠标位置 → 世界射线 → `Aim` 向量；数字键/滚轮切枪 |
| 边沿保留 | `GameRoot.StepSimulation()`（`:781-859`） | 高刷屏上「两帧一次 tick」时不会丢单帧点击 |
| 清边沿 | `StripEdges()` | 只清 pressed，不清 held（自动武器连发、跳跃长按都靠这个） |
| 输入层禁改 | — | M12 之后这块是稳定区，回归项见 `Tools/verify_smoke.py` |

---

## 10. 相机、关卡与视图

- `CameraRig`：跟随玩家 + 夹在关卡宽度内（`camMinX/camMaxX` 由 `ArtSpec.CanvasW/2` 与关卡宽度算），Boss 战可拉远（198/180 非整数倍，会破坏严格像素对齐，README §5.11）。
- `ParallaxCity`：五层视差 + 雨层，层序 `sky -1000 / far -950 / mid -900 / fore 4000 / fx 2600`，雨在 `3000`（`Assets/Scripts/Game/ParallaxCity.cs:55-63`）。
- `ArenaGateView`：闸门升降；关闸后单向封锁。
- `LevelBuild`：所有关卡方块/单向平台/掩体的统一构建入口，碰撞与视图同源，避免「看到的和撞到的不一致」。

---

## 11. 构建

| 项 | 值 |
| --- | --- |
| 菜单 | `M10 > Build Windows x64`（`Assets/Editor/M10BuildWindows.cs`） |
| 产物 | `Builds/Windows/M12RunAndGun.exe` |
| 启动场景 | `Assets/Scenes/M5_Boot.unity`，列表唯一且第 0 位 |
| Player Settings 不变式 | 公司 `cj`、产品 `M12 Run And Gun`、版本 `1.2.0`、窗口 1280×720 可缩放、后台运行、Linear、Input System 后端 |
| 校验 | `M10 > Validate Build Settings` 输出 `result : OK` |

构建脚本会把上述设置**强制写回**，所以不要在 Inspector 里手改后直接出包——会被覆盖，且下次 diff 会脏。

---

## 12. 关键类速查

| 类 | 路径 | 职责 |
| --- | --- | --- |
| `GameRoot` | `Assets/Scripts/Game/GameRoot.cs` | 入口、状态机、主循环、服务装配 |
| `SimWorld` | `Assets/Scripts/Core/SimWorld.cs` | 全部玩法状态与 tick 顺序 |
| `SimPlayer` | `Assets/Scripts/Core/SimPlayer.cs` | 玩家状态机、移动、瞄准、开火、死亡 |
| `SimEnemy` | `Assets/Scripts/Core/SimEnemy.cs` | 6 小怪 + 3 Boss 的 AI 与数值 |
| `CollisionWorld` | `Assets/Scripts/Core/CollisionWorld.cs` | 运动学碰撞与射线 |
| `EncounterDirector` | `Assets/Scripts/Core/EncounterDirector.cs` | 波次、清波、Boss 闸门 |
| `InputRouter` | `Assets/Scripts/Game/InputRouter.cs` | 新输入系统采样与重绑 |
| `Hud` | `Assets/Scripts/Game/Hud.cs` | 全部 IMGUI 界面（HUD/菜单/结算/片尾） |
| `PlayerView` / `EnemyView` | `Assets/Scripts/Game/*View.cs` | 插值渲染、帧选择、血条、武器挂点 |
| `FxView` | `Assets/Scripts/Game/FxView.cs` | 短命特效池与层序 |
| `ArtSpec` / `ArtLibrary` / `ArtDraw` | `Assets/Scripts/Art/` | 色板、加载链、程序化绘制 |
