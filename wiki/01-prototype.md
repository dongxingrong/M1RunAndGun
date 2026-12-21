# 01 · 原型与玩法

> 本册回答「这游戏是什么、为什么这么设计」。事实来源：`README.md` 与 `Assets/Scripts/Core`、`Assets/Scripts/Game/Level*.cs`、`EncounterDirector.cs`、`WeaponDef.cs`。
> 原型期设计文档（`玩法重做方案_v0.1.md`、`GGC重制_工程技术方案.md`）**未随仓库提供**，凡涉及原型意图的地方本册只写「代码里能证明的痕迹」，并标注【据代码还原】。

---

## 1. 玩法支柱

【据代码与 README 还原】四条支柱，每条都能在实现里找到对应机制：

| 支柱 | 实现证据 |
| --- | --- |
| **跑射节奏**：横向推进 + 波次遭遇，不设自由探索 | 三关宽度 5100 / 5000 / 5200 u，检查点线性排布；`EncounterDirector` 按区段触发 19 / 18 / 20 波（`Assets/Scripts/Core/EncounterDirector.cs`） |
| **闪避优先于血量**：冲刺 0.17 s / 翻滚 0.4 s，受伤有 0.4 s 无敌 | `SimConst.DashTime = 0.17`、`RollTime = 0.4`、`HurtInvuln = 0.4`（`Assets/Scripts/Core/SimConst.cs`） |
| **弹道必须可读**：玩家是 hitscan（瞬时命中 + 一帧曳光），敌人是可躲的慢速投射物 | `SimWorld.SpawnShot()` 命中即结算；`SimWorld.Bullets` 只存敌方投射物；曳光 2.2 u 宽、0.07 s（M13/M14 加强） |
| **区域封锁**：燃烧瓶不是第四把枪，是控场道具 | `WeaponTable` 里独立计数 `MolotovMax = 4`、冷却 0.9 s、火焰半径 58 u、持续 4 s、24 dps（`Assets/Scripts/Core/WeaponDef.cs`） |

三条武器对应三种射程/节奏（见 §5），敌人用「远/中/近/冲锋」四类行为逼迫玩家在移动中换枪——这是本作与站桩射击的分界线。

---

## 2. 原 Shanghai Noir 盘点

【事实边界】仓库里**没有任何** `Shanghai Noir` 字样的代码或注释，只有 README 第一句「上海 1937，横版跑射」。原型文档缺档，因此这里给出「重制留下了哪些旧痕迹」的可核实清单，而不是复述原型叙事：

| 痕迹 | 位置 | 说明 |
| --- | --- | --- |
| 命名空间仍是 `M0.*` | `Assets/Scripts/**` | 从 M0 原型一路继承，未做重命名 |
| 旧 UI 回退路径 | `Hud.cs` 顶部注释：`UiSkin` 缺图或 `ArtQuality = Procedural` 时退回 M5 代码绘制 | 说明原型阶段的 HUD 是纯代码画的，M9 才换成纸片/月份牌皮肤 |
| 占位美术仍在仓库 | `Assets/Resources/Art/PH`（194 张 PNG） | 与正式图同名替换，F3 可切档对比 |
| M4 → M5 存档键不迁移 | README §5 第 7 条 | `M4.progress.*` / `M4.binds.*` 不带到 `M5.*`，即原型到重制之间断过一次存档 |
| 单场景斜坡原型 | README §7：M1「单场景斜坡原型」 | 现工程只剩启动场景 `M5_Boot`，原型场景已不在 |
| 敌人骨架从三型起步 | README §7：M2/M3 | 现在 6 种小怪 + 3 个 Boss（§6） |

结论：原型的**操作骨架**（跑、跳、冲刺、翻滚、三把枪、燃烧瓶）被完整保留，**表现层**（美术、UI、音频、过场）在 M6–M11 整体重做。旧原型本身已不可运行。

---

## 3. 目标循环

```
菜单（START / CONTINUE / STAGE SELECT / SETTINGS / QUIT）
  └─ 关卡开场卡（3.2 s，可用确认键跳过）
       └─ 波次遭遇（清完推进，摄像机跟随并夹在关卡宽度内）
            ├─ 检查点（回血 35%、记录重生点、重置弹药压力）
            ├─ 可破坏掩体（木箱 / 石块 / 集装箱，掉落弹药与燃烧瓶）
            └─ 闸门（清波后开启，过闸后单向封锁）
                 └─ Boss（弱点 / 阶段，顶部大血条）
                      └─ 结算（击杀、命中率、用时）→ 下一关 / 片尾 → 菜单
```

- 死亡：单个玩家死亡 → 1.2 s 后在**检查点重生**（无检查点则回关卡 `SpawnA`），重生点会做地面探测（`ResolveCheckpointSpawn`），M12 修过「重生点落在坑里」的循环。
- 进度：`PlayerPrefs` 只存解锁、三关最快时间、结局标记（`Assets/Scripts/Game/ProgressStore.cs`）；关内血量/弹药/检查点不存档。

---

## 4. 三关结构

| | 第 1 关 | 第 2 关 | 第 3 关 |
| --- | --- | --- | --- |
| Label | `STAGE 1` | `STAGE 2` | `STAGE 3` |
| 主题（HUD 分区） | ALLEY / STREET / BAR / PLAZA | DOCKS / WAREHOUSE / LOADING | PARAMOUNT / BACKSTAGE / No.76 |
| 宽度 | 5100 u | 5000 u | 5200 u |
| 分区 x | Street 1300 / Bar 2700 / Plaza 3900 | Warehouse 1700 / Loading 3600 | Backstage 1800 / Hq 3400 |
| Boss | THE BUTCHER（x 4760） | THE DOCKMASTER（x 4900） | THE OVERSEER（x 5060） |
| 闸门 x | 4320 | 4410 | 4580 |
| 检查点 x | 70, 1330, 2740, 3940, 4210, 4364 | 60, 780, 1720, 2620, 3560, 4020, 4460 | 60, 720, 1420, 1900, 2400, 2900, 3450, 4000, 4620 |
| 波次数 | 19 | 18 | 20 |
| 出生点 A/B | (70, 0.01) / (104, 0.01) | (60, 0.01) / (94, 0.01) | (60, 0.01) / (94, 0.01) |

来源：`Assets/Scripts/Game/LevelOne.cs:19-36`、`LevelTwo.cs:18-34`、`LevelThree.cs:18-34`，波次数为 `EncounterDirector.cs` 中 `new Wave` 计数（M13 复核确认第 1 关确实是 19 波，与旧任务卡「CLEAR THREE WAVES」矛盾，M14 已把文案改为 `CLEAR THE ALLEY`）。

---

## 5. 武器

三把枪各有独立弹匣与备弹，切换不共享弹药（`Assets/Scripts/Core/WeaponDef.cs`）。

| 槽 | 名称 | ArtId | 伤害 | 弹丸 | 散布 | 间隔 | 换弹 | 弹匣/备弹 | 射程 | 自动 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | MAUSER | `mauser` | 18 | 1 | 0° | 0.26 s | 1.0 s | 12 / 150 | 430 u | 否 |
| 2 | THOMPSON | `mp18` | 10 | 1 | 2.4° | 0.085 s | 1.5 s | 30 / 300 | 400 u | 是 |
| 3 | ARISAKA | `arisa` | 11 | 7 | 8.5° | 0.7 s | 1.9 s | 6 / 60 | 240 u | 否 |

燃烧瓶（`G`，不在枪槽里）：携带上限 4、冷却 0.9 s、初速 250/300 u/s、重力 900 u/s²、引燃半径 58 u、火焰 4 s、24 dps。

玩家射击是 **hitscan**：一枪一结算，命中点生成一帧曳光与火花，不会出现「子弹飞了一半」的延迟；`SimWorld.Bullets` 里只有敌方投射物（M12 起保持这个不变式，`verify_smoke.py` 有对应断言）。

---

## 6. 敌人与 Boss

### 6.1 小怪

| Kind | ArtId | 体型 | HP | 移速 | 行为（代码注释原文要点） |
| --- | --- | --- | --- | --- | --- |
| Thrall | `puppet` | 22×50 | 120 | — | 慢速近战，靠近后有起手动作 |
| Gunner | `ija` | 24×52 | 100 | 48 | 保持 110–230 u，发射可躲的慢速投射物 |
| Hound | `dog` | DogSize | 80 | 96（冲锋 340） | 高速冲锋，下蹲预警 |
| Knifer | `spy` | 24×52 | 75 | 118 | 快速低伤害近战，贴脸施压 |
| EliteGunner | `ijaspy` | 24×52 | 170 | 62 | 第 2 关精英：三连发，保持 120–260 u |
| HeavyGunner | `ija` | 30×58 | 300 | 44 | 第 3 关重装：正面装甲，五连发 LMG，慢 |

来源：`Assets/Scripts/Core/SimEnemy.cs:50-66`（行为注释）、`:131-177`（数值表）。

### 6.2 Boss

| Boss | Kind | HP | 阶段 | 机制要点 |
| --- | --- | --- | --- | --- |
| THE BUTCHER | `Boss` | 2000 | 2 | 背部弱点 ×2.5；撞墙硬直 ×2 输出窗口；二阶段缩短起手而非加新招 |
| THE DOCKMASTER | `Boss2` | 2400 | 2 | 双持 Thompson 连发 + 跺地冲击波 |
| THE OVERSEER | `Boss3` | 3200 | 3 | 核心排气窗口 + 召唤，不使用冲撞 |

Boss 血量条固定在屏幕顶部（`Hud.DrawBossBar`），与小怪的世界空间血条是两套；小怪血条 M14 起只在**受伤后**显示，且与玩家身体重叠时自动抬高。

---

## 7. 难度与双人现状

**难度曲线**（只描述现状，不改数值）：

- 玩家 100 HP，受伤 0.4 s 无敌；检查点回血 35%。
- 敌人伤害经 `DamageScale` 缩放，单人时倍率 1；Boss 血量 2000 → 3200，跨三关递增。
- 波次数 19/18/20，越后段同屏组合越硬（Gunner + Hound + Heavy）。
- 掉落：击杀 22% 弹药 / 8% 燃烧瓶，木箱 35%/12%，石块 25%/8%，集装箱 20%/6%（`SimConst`）。

**双人（`SimConst.CoopEnabled = false`）**——开关在 `Assets/Scripts/Core/SimConst.cs:22`，代码全保留，影响 11 处：

| 位置 | 关闭时行为 |
| --- | --- |
| `SimWorld.cs:737` | 死亡直接进 `Dead`，不进入 downed/救援流程 |
| `SimWorld.cs:1213-1216` | 敌人血量与伤害不按玩家人数放大（`1 + 0.35 × (人数-1)`） |
| `GameRoot.cs:475` | F2 / 手柄 Start 不加入 P2 |
| `Hud.cs:434, 784, 927, 1267` | 只画 P1 面板、不画 join 提示、结算不显示第二列 |
| `SettingsPanel.cs:449, 464, 473` | 绑定页只留 P1 键鼠，重置按钮位置右移 |
| `PauseMenu.cs:104` | 页脚不显示 `F2 JOIN`（M13 修） |

恢复双人只需把该常量改回 `true`；**M14 未动这个开关**。

---

## 8. 竖切片范围

当前交付不是竖切片，而是**完整三关战役**（含结局片尾）。若要把范围收回到「竖切片」，代码里已经具备的最小可玩集合是：

- 1 关：`LevelOne`（5100 u，4 分区，6 检查点，Boss BUTCHER）
- 3 把枪 + 燃烧瓶（`WeaponTable` 全部）
- 4 类小怪（Thrall / Gunner / Hound / Knifer）+ 1 Boss
- 1 套 HUD / 菜单 / 暂停 / 结算 + 程序化音频

多出来的部分（第 2/3 关、码头与百乐门美术、月份牌过场、片尾字幕）就是重制阶段追加的内容。这个划分是从代码结构反推的，不是原型文档原文。

---

## 9. 设计取舍

| 取舍 | 选择 | 代价 / 备注 |
| --- | --- | --- |
| 物理 | 不用 `Rigidbody2D`，全部运动学 + `BoxCastNonAlloc` | 手感完全可控、固定步可复现；但要自己处理单向平台、skin、站立吸附（`CollisionWorld.MoveX/MoveY`） |
| 命中 | 玩家 hitscan，敌人投射物 | 玩家端零延迟、弹道干净；敌方需要可躲，所以保留慢速弹 |
| 美术 | 程序化背景 + 精灵角色混合 | 工程零外部素材依赖、可 F3 切档；代价是第三关大背景首次进入有一次创建开销（README §5.14） |
| UI | IMGUI（`Hud` / 暂停 / 设置） | 迭代快、无预制体依赖；代价是 IMGUI 自身每帧分配，`ALLOC` 无法归零（README §5.2） |
| 存档 | 只用 `PlayerPrefs` | 无 IO 依赖；代价是只存进度，不存关内状态 |
| 音频 | 运行时合成、四段 BGM、单声道 2D | 零素材；代价是无 3D 衰减（README §5.8） |
| 双人 | 代码保留、常量关闭 | 单人平衡好调；恢复只需一个常量 |
| 交付 | zip，不用 GitHub / CI | 本机无法访问 GitHub；校验靠 5 个离线脚本 + 编辑器人工验收 |
