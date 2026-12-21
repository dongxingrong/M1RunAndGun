# 05 · 参考手册

> 术语、目录、数值、文件索引、变更记录、FAQ。查不到的先看这里，再回代码。

---

## 1. 术语表

| 术语 | 含义 |
| --- | --- |
| **u** | 设计单位。设计画布 640×360，1 u = 1 Unity 世界单位 = 4 源图像素（PPU 4） |
| **tick** | 一次固定步模拟，1/60 s；所有玩法逻辑都在 tick 内 |
| **alpha** | 渲染插值系数 0–1，`Lerp(PrevPos, Pos, alpha)` |
| **hitscan** | 瞬时命中：开火当帧就结算，曳光只是表现 |
| **边沿（edge）** | 按键「这一帧刚按下」；与 held 区分，见 `StripEdges` |
| **检查点** | 关卡 x 上的重生锚点，触发时回血 35% 并记录接地位置 |
| **重生点解析** | `ResolveCheckpointSpawn`：接地位置 → 向下探地 → 回退 `SpawnA` |
| **波次 Wave** | `EncounterDirector` 的一条刷怪记录，第 1/2/3 关共 19/18/20 条 |
| **闸门 Gate** | 清波后开启，过闸后单向封锁 |
| **downed / revive** | 双人倒地与救援，`CoopEnabled=false` 时不启用 |
| **ArtQuality** | 美术档：`Final`（正式图）/ `Placeholder`（占位图）/ `Procedural`（纯代码） |
| **RigKey** | 敌人视图池的键：ArtId + 体型后缀，见 `EnemyView.RigKeyOf` |
| **个月牌 / 月份牌** | 老上海海报风格，本作过场插画与 UI 的视觉母题 |

---

## 2. 目录结构

```
M1RunAndGun-at3b0vcn/
├─ Assets/
│  ├─ Editor/            M5ProjectSetup（生成启动场景/设置）、ArtImportRules（导入规则）、
│  │                     M10UrpSetup（URP 2D）、M10BuildWindows（构建 + 校验）
│  ├─ Scripts/
│  │  ├─ Core/           固定步模拟：SimWorld / SimPlayer / SimEnemy / CollisionWorld /
│  │  │                  EncounterDirector / WeaponDef / SimConst / SimProjectile / SimProp …
│  │  ├─ Game/           运行时外壳：GameRoot / Hud / PauseMenu / SettingsPanel / InputRouter /
│  │  │                  LevelOne~Three / LevelBuild / CameraRig / ParallaxCity / *View / *Director
│  │  └─ Art/            ArtSpec（色板+规格）/ ArtLibrary（加载链）/ ArtDraw（程序化绘制）/
│  │                     UiSkin / UiFont
│  ├─ Resources/Art/     Char 213 · PH 194 · Env 60 · UI 28 · Cover 20 · VFX 16 · Weapon 4 · Story 3
│  └─ Scenes/            M5_Boot.unity（启动场景）
├─ Tools/                verify_*（5 个校验）+ gen_*（6 个生成器）+ preview_layout
├─ ProjectSettings/      Unity 版本与 Player Settings
├─ Docs/                 Review_M13.md · Review_M14.md · ArtPreview/
├─ wiki/                 本 wiki（README / 01–05 / index.html / SOURCES.md）
└─ README.md             M12 最终版工程 README（461 行）
```

---

## 3. 关键数值

### 3.1 模拟与手感（`Assets/Scripts/Core/SimConst.cs`）

| 项 | 值 | 项 | 值 |
| --- | --- | --- | --- |
| TickRate | 60 | Dt | 1/60 |
| MoveSpeed | 162 u/s | GroundAccel / Decel | 2600 / 3200 |
| AirAccel | 1600 | JumpSpeed | 352 |
| DoubleJumpScale | 0.92 | Gravity | 1000 |
| FallGravityScale | 1.35 | MaxFall | 680 |
| CoyoteTime | 0.1 s | JumpBufferTime | 0.12 s |
| DashSpeed / Time / Cd | 430 / 0.17 / 1.25 | RollSpeed / Time / Cd | 250 / 0.4 / 0.45 |
| HurtInvuln | 0.4 s | Skin | 0.01 u |
| RespawnDelay | 1.2 s | WipeRespawnTime | 2.5 s |
| CheckpointHeal | 35% | ReviveRange / Time | 46 u / 2.2 s |
| BleedOutTime | 26 s | CorpseFade | 2.5 s |
| PickupRadius / Life | 30 u / 45 s | GateCloseMargin | 44 u |

### 3.2 武器（`WeaponDef.cs`）

| 槽 | 伤害 | 弹丸 | 散布 | 间隔 | 换弹 | 弹匣/备弹 | 射程 | 自动 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| MAUSER | 18 | 1 | 0° | 0.26 | 1.0 | 12/150 | 430 | 否 |
| THOMPSON | 10 | 1 | 2.4° | 0.085 | 1.5 | 30/300 | 400 | 是 |
| ARISAKA | 11 | 7 | 8.5° | 0.7 | 1.9 | 6/60 | 240 | 否 |
| 燃烧瓶 | 24 dps | — | — | 0.9 冷却 | — | 4 个 | 58 半径 / 4 s | — |

### 3.3 敌人与 Boss（`SimEnemy.cs`）

| 单位 | HP | 移速 | 备注 |
| --- | --- | --- | --- |
| Thrall | 120 | — | 慢速近战 |
| Gunner | 100 | 48 | 110–230 u 点射 |
| Hound | 80 | 96（冲 340） | 冲锋 |
| Knifer | 75 | 118 | 贴身快攻 |
| EliteGunner | 170 | 62 | 三连发 |
| HeavyGunner | 300 | 44 | 正面装甲、五连发 |
| BUTCHER | 2000 | 72 | 2 阶段、背弱 ×2.5 |
| DOCKMASTER | 2400 | 66 | 2 阶段、冲击波 |
| OVERSEER | 3200 | 58 | 3 阶段、召唤 |

### 3.4 关卡（`LevelOne/Two/Three.cs`）

| | 1 | 2 | 3 |
| --- | --- | --- | --- |
| 宽度 | 5100 | 5000 | 5200 |
| 波次 | 19 | 18 | 20 |
| 检查点数量 | 6 | 7 | 9 |
| 闸门 x | 4320 | 4410 | 4580 |
| Boss x | 4760 | 4900 | 5060 |

### 3.5 UI 规格

| 项 | 值 |
| --- | --- |
| 画布 | 640×360（y 向下） |
| 安全边距 | 12 u |
| 闷键区 | 右下 190×120 |
| 字号 | title 18 / heading 13 / body 10 / small 9 / button 11（u） |
| 字体 | `GgcPress.ttf` |
| 玩家面板 | `Safe` 起，244×64 u |

---

## 4. 文件索引

| 你要改… | 去这里 |
| --- | --- |
| 移动/跳跃/冲刺手感 | `Assets/Scripts/Core/SimConst.cs` |
| 玩家状态机、开火、换弹 | `Assets/Scripts/Core/SimPlayer.cs` |
| 敌人 AI、数值、Boss 阶段 | `Assets/Scripts/Core/SimEnemy.cs` |
| 刷怪波次、清波、闸门 | `Assets/Scripts/Core/EncounterDirector.cs` |
| 子弹/燃烧瓶/爆炸/派发 | `Assets/Scripts/Core/SimWorld.cs`、`SimProjectile.cs`、`SimEvents.cs` |
| 碰撞与地面探测 | `Assets/Scripts/Core/CollisionWorld.cs` |
| 关卡几何与道具 | `Assets/Scripts/Game/LevelOne/Two/Three.cs`、`LevelBuild.cs` |
| HUD / 菜单 / 结算 / 片尾 | `Assets/Scripts/Game/Hud.cs` |
| 暂停 / 设置 / 重绑 | `PauseMenu.cs`、`SettingsPanel.cs`、`GameSettings.cs`、`InputBindings.cs` |
| 输入采样 | `InputRouter.cs` |
| 相机 | `CameraRig.cs` |
| 视差与雨 | `ParallaxCity.cs`、`ArtDraw.Rain` |
| 角色渲染/武器挂点 | `PlayerView.cs`、`EnemyView.cs` |
| 特效层序/池 | `FxView.cs`、`HurtRaysView.cs`、`BloodView.cs`、`ParticleFx.cs` |
| 色板/尺寸 | `Assets/Scripts/Art/ArtSpec.cs` |
| 资源加载/画质档 | `ArtLibrary.cs`（F3 在 `GameRoot.DebugKeys`） |
| 存档 | `ProgressStore.cs` |
| 构建 | `Assets/Editor/M10BuildWindows.cs` |

---

## 5. 变更记录

| 批次 | 提交 | 要点 |
| --- | --- | --- |
| M12 第 1 轮 | `64273b0` | 输入/移动/开火/双人/资源/构建七项 review |
| M12 第 2 轮 | `5eac5c0` | 状态机/战斗判定/波次/HUD/资源动画/通用 review |
| M12 第 3 轮 | `d7ccccc` | `PlayerView` 整条旋转路径修复（角色不再持续旋转） |
| M12 第 4 轮 | `ed0f222` | 重生点探地：`ResolveCheckpointSpawn` + `[M12] respawn/death` 日志 |
| M13 | `f64d73a` | 录屏逐帧复核：HUD 弹药/`RESPAWN` 重叠、`F2 JOIN` 门控、曳光 2.2 u、枪口火花、受击射线 340→260 / alpha 0.5、血迹缩小 35% |
| M14 | `989ca05` | 自绘准星 + 隐藏系统光标、受击方向箭头（`HurtDir`/`HurtDirT`）、敌人血条只显示受伤者并抬高、曳光/火花/敌弹 3100+ 高于雨层、玩家脚下 Jade 光圈、任务卡改 `CLEAR THE ALLEY` |

> M12 之前的里程碑见 `03-development.md` §1 与 README §7。

---

## 6. FAQ

**Q：为什么 `WAVE 2/19` 不是 2/3？**
A：第 1 关的波次表确实是 19 条（`EncounterDirector.WavesOne`）。M14 把任务卡文案从 `CLEAR THREE WAVES` 改成 `CLEAR THE ALLEY`，但**没有**改波次表——那是关卡节奏设计，需要单独评审。

**Q：为什么双人代码都在，却玩不到？**
A：`SimConst.CoopEnabled = false` 是唯一开关，影响 11 处（见 `01-prototype.md` §7）。改回 `true` 即可恢复，但单人平衡与 HUD 面板数会变。

**Q：为什么玩家子弹是瞬时的，敌人的要飞？**
A：玩家要「指哪打哪」的确定性，敌人要「可躲」的读条空间。`SimWorld.Bullets` 只装敌方投射物，玩家端只留曳光。

**Q：为什么没有空间哈希/四叉树？**
A：同屏实体最多几十个，hitscan 线性遍历 + `SegmentRect` 取最小 t 已经足够，加索引只增加维护成本。要做性能优化，先看 F1 面板的 `ENT/BUL` 与 `FRAME`。

**Q：为什么不用 Rigidbody2D？**
A：固定 60 Hz + 运动学求解才能保证手感与回放一致；刚体的穿透、休眠、插值都不受我们控制。代价是所有平台/单向平台/吸附逻辑要自己写（`CollisionWorld`）。

**Q：为什么 UI 用 IMGUI？**
A：迭代快、无预制体、可以在纯代码里做纸片九宫与缓存文本。代价是 IMGUI 内部每帧分配，`ALLOC` 不会归零（README §5.2）。

**Q：怎么加一把枪？**
A：`WeaponTable` 加一个 `WeaponDef`（槽位上限是 3，UI 也是 3 个芯片，超过要同时改 `Hud` 与 `InputRouter` 的切枪），再补对应 `ArtId` 的武器贴图与音效 id。

**Q：怎么加一种敌人？**
A：`EnemyKind` 加枚举 → `SimEnemy` 构造函数补尺寸/HP/速度 → `ArtIdOf` 映射到美术 → 写 `TickXxx()` → `EncounterDirector` 波次表里引用。记得在 `EnemyView.RigKeyOf` 里处理新的体型后缀，否则池会复用错 rig。

**Q：怎么改任务卡/结算文案？**
A：`Hud.StageCardLines` / `CreditLines` 是纯运行时字符串，改完不需要重出图（过场底板 PNG 上没有烘死的文字）。

**Q：为什么启动时有一帧卡顿？**
A：第三关大背景（1800×360 / 1600×360）是运行时绘制的，首次进入会创建一次贴图（README §5.14）。属已知项。

**Q：能在别的 Unity 版本打开吗？**
A：不要把 2022.3.23f1 换掉。URP 14 / Input System 1.7 / Cinemachine 2.9 的组合与 `ProjectSettings` 里的序列化字段绑定，跨大版本升会有 missing script 风险。
