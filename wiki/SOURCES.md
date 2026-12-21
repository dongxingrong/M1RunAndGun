# SOURCES · 引用清单

本 wiki 的每条事实都对应下面某个来源。凡在本环境找不到的文档，都在 §3 明确列出，不用推测补全。

基线：`feature/m14-polish` @ `989ca05`（2026-12-21）

---

## 1. 文档

| 文档 | 位置 | 用在哪 |
| --- | --- | --- |
| 工程 README（M12 最终版，461 行） | 仓库根目录 `README.md` | 快速开始、操作、工程结构、已知限制、里程碑 M1–M12、构建设置、离线校验结果 |
| M13 复核记录 | `Docs/Review_M13.md` | 录屏逐帧问题清单、HUD/曳光/受击射线/血迹的改前改后 |
| M14 复核记录 | `Docs/Review_M14.md` | 准星、受击方向、敌人血条、层序、玩家光圈、任务卡文案，逐项 `file:line` |
| GGC-Art 接入规范 v1.0（374 行） | `/trae/shared/agv2_7d9f439166c1943fccd3306e8a8a225dabe4ffad/ggc-art/art-spec.md`（团队共享目录，**不在仓库内**，只读参考） | 64u/96u 比例、描边三级、导入设置、五层视差、血浆三帧、P0/P1/P2 清单、占位替换规则 |
| 美术预览 | `Docs/ArtPreview/` | 04 册「验收清单」的对照对象 |

`art-spec.md` 与代码冲突时以代码为准（例：色板以 `Assets/Scripts/Art/ArtSpec.cs` 为准，本文档只用于说明设计意图与线宽/导入约定）。

---

## 2. 代码位置

| 事实 | 位置 |
| --- | --- |
| Unity / 包版本 | `ProjectSettings/ProjectVersion.txt`、`Packages/manifest.json` |
| 设计画布 640×360、PPU 4、安全边距 12 | `Assets/Scripts/Art/ArtSpec.cs:5-48` |
| 全套命名色板（Hex） | `Assets/Scripts/Art/ArtSpec.cs:50-144` |
| 美术加载链与 Final/Placeholder/Procedural | `Assets/Scripts/Art/ArtLibrary.cs:40-54` |
| 帧表与 8 方向 `fire_d0..d7` | `Assets/Scripts/Art/ArtLibrary.cs:58-79` |
| 角色/Boss 画布、pivot、视觉高度 | `Assets/Scripts/Art/ArtLibrary.cs:200-239` |
| 雨丝参数（alpha / 线宽 / 条数） | `Assets/Scripts/Art/ArtDraw.cs:467-490` |
| 启动链路 | `Assets/Scripts/Game/M5Bootstrap.cs:5-23`、`GameRoot.cs:101-107` |
| 菜单/开关节流 | `Assets/Scripts/Game/GameRoot.cs:166-191`、`:194-305` |
| 固定步循环与边沿保留 | `Assets/Scripts/Game/GameRoot.cs:595-624`、`:781-859` |
| 渲染与事件消费 | `Assets/Scripts/Game/GameRoot.cs:903-950` |
| 光标隐藏（M14） | `Assets/Scripts/Game/GameRoot.cs:512-522` |
| 受击方位与射线强度（M14） | `Assets/Scripts/Core/SimWorld.cs:66-71`、`:1166-1207`、`GameRoot.cs:1069-1072` |
| 模拟状态列表与 tick 顺序 | `Assets/Scripts/Core/SimWorld.cs:20-40`、`:148-179` |
| hitscan 与命中取最小 t | `Assets/Scripts/Core/SimWorld.cs:943-1040` |
| 关卡参数（宽/闸门/检查点/分区） | `LevelOne.cs:19-36`、`LevelTwo.cs:18-34`、`LevelThree.cs:18-34` |
| 波次数量 19/18/20 | `Assets/Scripts/Core/EncounterDirector.cs`（`new Wave` 计数） |
| 敌人行为注释与数值表 | `Assets/Scripts/Core/SimEnemy.cs:50-66`、`:131-177` |
| 武器表与燃烧瓶数值 | `Assets/Scripts/Core/WeaponDef.cs` |
| 手感常量、体型、双人开关 | `Assets/Scripts/Core/SimConst.cs:5-62` |
| 碰撞求解 | `Assets/Scripts/Core/CollisionWorld.cs:39-105`、`:107-181` |
| 死亡/重生/双人分支 | `Assets/Scripts/Core/SimWorld.cs:731-831`（`CoopEnabled` 见 `:737`、`:1213-1216`） |
| 敌人视图池键 | `Assets/Scripts/Game/EnemyView.cs:51-81` |
| 敌人血条显隐与抬升（M14） | `Assets/Scripts/Game/EnemyView.cs:205-241`、`:348-359` |
| 武器挂点与 8 方向渲染 | `Assets/Scripts/Game/PlayerView.cs:159-203`、`:265-329` |
| 玩家脚下光圈（M14） | `Assets/Scripts/Game/PlayerView.cs:144-157` |
| 特效池与层序 | `Assets/Scripts/Game/FxView.cs:14-110` |
| 受击射线参数与强度 | `Assets/Scripts/Game/HurtRaysView.cs:84`、`:122-128` |
| 视差五层与雨层 | `Assets/Scripts/Game/ParallaxCity.cs:55-63` |
| HUD 布局与字号 | `Assets/Scripts/Game/Hud.cs:23-31`、`:432-501` |
| 任务卡文案 | `Assets/Scripts/Game/Hud.cs:117` |
| 准星与受击箭头（M14） | `Assets/Scripts/Game/Hud.cs:803-887` |
| 存档键 | `Assets/Scripts/Game/ProgressStore.cs:13-16` |
| 构建与校验 | `Assets/Editor/M10BuildWindows.cs`、`Assets/Editor/M5ProjectSetup.cs` |
| 离线校验实现 | `Tools/verify_cs.py`、`verify_smoke.py`、`verify_ui_layout.py`、`verify_art_spec.py`、`verify_aim_grip.py` |

行号以 `989ca05` 为准；改动后如出现漂移，以类名与方法名搜索为准。

---

## 3. 缺档与处理

| 文档 | 状态 | 处理 |
| --- | --- | --- |
| `玩法重做方案_v0.1.md` | 当前环境**未找到**（已检索仓库与 `/workspace`、`/trae/shared`） | 01 册中涉及原型意图的内容一律标注【据代码还原】，不叙述具体设计原文 |
| `GGC重制_工程技术方案.md` | 当前环境**未找到** | 02 册仅按代码实际实现描述，不引用该文档的架构承诺 |
| M1–M11 各版 README | 仓库内只有 M12 版 `README.md` | 03 册里程碑表采用 README §7 汇总，另标注 M13/M14 来自两份 Review |
| `EditorBuildSettings.asset`、`Library/`、`Builds/` | `EditorBuildSettings.asset` 与 `M5_Boot.unity` 当前都在仓库；`Library/`、`Builds/` 不入库 | README §5.17 的描述是 M12 期状态，本 wiki 以当前树为准 |

---

## 4. 取证方式

- 代码事实：直接读 `Assets/Scripts`、`Assets/Editor`、`ProjectSettings`、`Tools`（行号来自当前工作区）。
- 文档事实：`README.md` 全文、`Docs/Review_M13.md`、`Docs/Review_M14.md`；外部 `art-spec.md` 只读了目录结构与能对照代码的常量段。
- 数字核对：武器/敌人/关卡/波次/色板均从源码常量逐条抄录，未做四舍五入或换算推测。
- 校验脚本结果：本 wiki 生成前实跑 `verify_smoke`（323/0）、`verify_cs`（0）、`verify_ui_layout`（OK）、`verify_art_spec`（349/0）、`verify_aim_grip`（PASS）。
- 无法从代码证明的推论（如「玩法支柱」「竖切片最小集」）在各册中均已标注为据代码还原。
