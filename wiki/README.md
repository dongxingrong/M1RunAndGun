# GGC Wiki · 入口

> 一句话：**《GGC》是一套 1937 年上海霓虹夜的横版跑射（run-and-gun），Unity 2022.3 + URP 2D，640×360 设计画布、固定 60 Hz 模拟，三关战役 + 三个 Boss。**

本目录是工程的文字版 wiki。所有数字与行为都以**当前代码**和**仓库内最新 README**为准；无法从代码或文档核实的部分会明确标注「未提供 / 待确认」，不做推测性补全。

---

## 当前状态

| 项 | 值 |
| --- | --- |
| 仓库 | `M1RunAndGun`（本工程根目录 `/workspace/M1RunAndGun-at3b0vcn`） |
| 分支 / 提交 | `feature/m14-polish` @ `989ca05`（M14 可读性与反馈优化） |
| 版本号 | `1.2.0`（Player Settings，产品名 `M12 Run And Gun`） |
| Unity | `2022.3.23f1`，URP 2D `14.0.11`，Input System `1.7.0`，Cinemachine `2.9.7` |
| 输入后端 | 仅 Input System Package（`activeInputHandler = 1`） |
| 双人 | **关闭**（`SimConst.CoopEnabled = false`），代码保留 |
| 关卡 | 3 关，第 1/2/3 关波次数 19 / 18 / 20 |
| 离线校验 | 5 个脚本全绿：`verify_smoke` 323 项 0 问题、`verify_cs` 0 问题、`verify_ui_layout` OK、`verify_art_spec` 349 文件 0 问题、`verify_aim_grip` PASS |
| 交付方式 | zip（不用 GitHub / Actions；本机无法访问 GitHub） |

M13 与 M14 的改动明细见 [`Docs/Review_M13.md`](../Docs/Review_M13.md)、[`Docs/Review_M14.md`](../Docs/Review_M14.md)。

---

## 快速开始

1. **打开工程**：Unity Hub → Add → 选择本目录，用 `2022.3.23f1` 打开。首次导入会跑 `Assets/Editor/M5ProjectSetup.cs`：启动场景 `Assets/Scenes/M5_Boot.unity` 已在仓库，缺失时会被补建并写入 Build Settings；URP 2D、输入后端、色彩空间等设置也在这一步对齐。
2. **直接 Play**：任意场景 Play 都能跑，`M5Bootstrap` 会确保 `GameRoot` 存在。
3. **不打开 Unity 的验证**：

```
python3 Tools/verify_cs.py          # 51 个 .cs 的语法/引用体检（非 Roslyn 编译）
python3 Tools/verify_smoke.py       # 323 项契约检查
python3 Tools/verify_ui_layout.py   # 640×360 安全边距 / 重叠 / 9u 字号下限
python3 Tools/verify_art_spec.py    # 像素图规格与调色板
python3 Tools/verify_aim_grip.py    # 8 方向握枪遮挡
```

4. **出包**：菜单 `M10 > Build Windows x64` → `Builds/Windows/M12RunAndGun.exe`；构建脚本会强制写入 Player Settings 不变式（启动场景唯一且第 0 位、Input System 后端、窗口 1280×720 可缩放、后台运行）。
5. **交付**：`git archive` 出 zip，不走 CI、不推送。

---

## 目录与阅读顺序

| 顺序 | 文件 | 读它解决什么问题 |
| --- | --- | --- |
| 0 | [`README.md`](README.md) | 本页：状态、快速开始、索引 |
| 1 | [`01-prototype.md`](01-prototype.md) | 玩法支柱、目标循环、三关结构、武器/敌人/Boss、双人现状、范围与取舍 |
| 2 | [`02-architecture.md`](02-architecture.md) | 模拟/渲染分离、碰撞、hitscan、对象池、数据驱动、关键类 `file:line`、启动与构建 |
| 3 | [`03-development.md`](03-development.md) | M0–M14 里程碑、环境、操作、F1/F3/F4、打包、校验脚本、zip 交付、排障 |
| 4 | [`04-art.md`](04-art.md) | 美术方向、色板、比例、精灵规格、占位替换、五层视差、VFX、UI/字体/过场、验收 |
| 5 | [`05-reference.md`](05-reference.md) | 术语表、目录结构、数值表、文件索引、变更记录、FAQ |
| — | [`index.html`](index.html) | 自包含单页（左侧四册目录 + 关键表格），双击即可看 |
| — | [`SOURCES.md`](SOURCES.md) | 本 wiki 引用了哪些文档与代码位置，哪些文档在本环境缺档 |

建议顺序：先读 01 建立「这游戏是什么」，再读 02 理解「代码怎么跑」，03 用于上手与出包，04 给美术/TA，05 当查询手册。

---

## 版本与来源

- **事实基线**：`989ca05` 的代码 + 仓库 `README.md`（M12 最终版，461 行）+ `Docs/Review_M13.md` + `Docs/Review_M14.md`。
- **外部美术参考**：`art-spec.md`（GGC-Art 接入规范 v1.0，374 行）在本环境位于团队共享目录，不在仓库内；本 wiki 只采用其中与代码一致的部分，冲突处以代码为准。
- **缺档说明**：`玩法重做方案_v0.1.md`、`GGC重制_工程技术方案.md`、M1–M11 各版 README 在当前环境**未找到**。涉及「原型阶段的设计意图」时，本 wiki 只描述代码与 README 能证明的痕迹，并明确标注，不用叙事填补。
- 详细引用清单见 [`SOURCES.md`](SOURCES.md)。
