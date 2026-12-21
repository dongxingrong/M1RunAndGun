# 03 · 开发与交付

> 面向「接手这个工程的人」：怎么打开、怎么按、怎么调试、怎么出包、怎么排障。

---

## 1. 里程碑

| 批次 | 内容 | 依据 |
| --- | --- | --- |
| M0 | 原型（命名空间 `M0.*` 的由来）。仓库内无该版代码，仅命名残留 | 代码命名空间 |
| M1 | 单场景斜坡原型 | README §7 |
| M2 | 连续关卡、视差、敌人骨架 | README §7 |
| M3 | 可破坏物、Boss 闸门、掉落、暂停重绑、程序化音效 | README §7 |
| M4 | 第二关（码头 / 仓库 / 装载区） | README §7 |
| M5 | 三关战役、第三关百乐门 / No.76、监守者 | README §7 |
| M6 | 正式美术 P1（主角 51 帧、屠夫 30 帧、敌人 64 帧、特效 15 帧） | README §7 |
| M7 | 美术 P2：特效接入、武器挂件、8 向躯干、spy / ijaspy | README §7 |
| M8 | 五层视差分区背景、四档掩体三态、上瞄枪管穿头修复 | README §7 |
| M9 | UI 与品牌视觉：纸片 / 月份牌皮肤、主菜单、关卡选择、结算字幕 | README §7 |
| M10 | 四段程序化 BGM、统一混音、设置页、URP 2D、Windows 构建 | README §7 |
| M11 | 三张月份牌过场插画、GGC Press UI 字体、燃烧瓶手持 / 前摇 | README §7 |
| M12 | 性能与 GC 审计、F1 性能面板、全局调试键、构建设置不变式、最终验收 | README §0、§7 |
| M12.1 | macOS 独立包热修 | README §0.8 |
| M12.2 | 输入直读、鼠标连续瞄准、双人隐藏 | README §0.9 |
| M12.3 | 键盘通了但仍不移动 / 弹道分叉 / missing script 的修复 | README §0.10 |
| M13 | 录屏逐帧复核：HUD 弹药/重生文字重叠、双人提示门控、曳光加粗、枪口火花、受击射线收敛、血迹缩小 | `Docs/Review_M13.md` |
| M14 | 自绘准星、受击方向箭头、敌人血条只显示受伤者、曳光/敌弹高于雨层、玩家脚下光圈、任务卡文案 | `Docs/Review_M14.md` |

M1–M11 各版 README **未随仓库提供**，上表 M1–M12 摘自仓库 `README.md` 的里程碑表；M13/M14 摘自 `Docs/Review_M13.md`、`Docs/Review_M14.md`。

---

## 2. 环境与打开方式

1. 安装 Unity Hub + **Unity 2022.3.23f1**（含 Windows Build Support）。
2. Unity Hub → Add → 选择工程根目录 → 打开。
3. 打开时会跑 `Assets/Editor/M5ProjectSetup.cs`（幂等）：
   - 校验 `Assets/Scenes/M5_Boot.unity` 是否存在，缺失则生成并写入 Build Settings（第 0 位）；
   - 写入 URP 2D、输入后端、色彩空间等设置。
4. 直接 `Play`。任意场景都能跑：`M5Bootstrap` 会补一个 `GameRoot`。

> 仓库里**没有** `EditorBuildSettings.asset` 和 `Library/`。如果一打开就报「场景列表为空」，让它重新生成一次即可，不要手工新建场景。

---

## 3. 操作键位

### 3.1 P1（键鼠，默认）

| 动作 | 键 |
| --- | --- |
| 移动 | `A` / `D` |
| 瞄准 | 鼠标（连续瞄准） |
| 开火 | 鼠标左键 / `J` |
| 跳跃（可二段） | `Space` |
| 冲刺 | `Left Shift` |
| 翻滚 | `Left Ctrl` |
| 切枪 1/2/3 | `1` / `2` / `3` |
| 上一把 / 下一把 | `Q` / `E` |
| 换弹 | `R` |
| 燃烧瓶 | `G` |
| 暂停 | `Esc` |
| 菜单导航 / 确认 / 返回 | 方向键或 `W`/`S` / `Enter` 或 `Space` / `Esc` |

### 3.2 P2（当前隐藏）

手柄：左摇杆移动、右摇杆瞄准、`RT` 开火、`A` 跳、`B` 冲刺、`X` 翻滚、`Y` 燃烧瓶、`LB/RB` 切枪、`Start` 加入。
键盘方向键是一套兜底绑定，**不可重绑**（README §5.3）。恢复双人 = 把 `SimConst.CoopEnabled` 改回 `true`。

### 3.3 调试键（不参与重绑，任何状态可用）

| 键 | 作用 |
| --- | --- |
| `F1` | 帮助条 + 性能面板（`FRAME / GC / ALLOC / ENT / BUL / PROP / TICK`） |
| `F2` | P2 加入（`CoopEnabled=false` 时无效） |
| `F3` | 美术档位循环：Final → Placeholder → Procedural |
| `F4` | 自伤测试（验证受击反馈/无敌帧） |

---

## 4. 调试与观测

- **F1 性能面板**（`Assets/Scripts/Game/Hud.cs`）：帧时间滑动均值 + 1 s 最差值、FPS、Gen0/1/2 每秒 GC 次数、托管堆、每帧分配、实体/子弹/道具/ tick 计数。验收口径：`FRAME ≤ 16.7 ms`、`GC 0/0/0`、`ALLOC` 接近 0（第三关满编）。
- **重生/死亡诊断日志**（M12 起）：`[M12] respawn: point=..., floor=..., cause=...` 与 `[M12] death: cause=fall|damage`。排查「掉坑 / 复活即死」时先看这两行。
- **后端自检日志**：启动时打印 `[M5] Build ready. Art quality: ... frames loaded: ... missing: ...`，可直接看出缺图与当前美术档。
- **离线脚本**（不开 Unity 就能跑）：

```
python3 Tools/verify_cs.py           # 51 .cs / 95 类型，语法与引用体检
python3 Tools/verify_smoke.py        # 323 项契约（输入边沿、hitscan、池、双人开关、构建设置…）
python3 Tools/verify_ui_layout.py    # 安全边距 / 元素重叠 / 9u 字号下限
python3 Tools/verify_art_spec.py     # 349 个美术文件：画布、alpha、调色板、帧名
python3 Tools/verify_aim_grip.py     # 8 方向握枪是否穿头
```

其它生成器（`Tools/gen_*.py`）：`gen_final_art.py` 出正式图、`gen_placeholder_art.py` 出占位图、`gen_ui_art.py` 出 UI 片、`gen_m11_font.py` 出字体、`gen_m11_story_art.py` 出三张月份牌、`gen_env_cover_art.py` 出环境封面；`preview_layout.py` 预览 HUD 布局。

---

## 5. 打包

1. 菜单 `M10 > Validate Build Settings` → 看到 `result : OK`（启动场景唯一且第 0 位）。
2. 菜单 `M10 > Build Windows x64`。
3. 产物：`Builds/Windows/M12RunAndGun.exe`。
4. 构建前会强制写：产品名 `M12 Run And Gun`、公司 `cj`、版本 `1.2.0`、窗口 1280×720 可缩放、`runInBackground`、Linear、Input System 后端、启动场景。

macOS 包见 README §0.8 的热修说明（不在本轮范围内）。

---

## 6. 交付流程（不用 GitHub）

```
# 1. 确认工作区干净
git status --short

# 2. 提交（本机没有全局身份时先设仓库级身份，否则报「作者身份未知」）
git config user.name  <name>
git config user.email <email>
git add -A && git commit -m "..."

# 3. 出包（zip 里只含提交内容，不含 .git / Library / Builds）
git archive --format=zip -o /workspace/<Name>.zip HEAD
```

约定：

- **不 push、不建 CI、不用 Actions**（本机无法访问 GitHub）。
- zip 名按批次命名（`M14RunAndGun_polish.zip`、`GGC_Wiki.zip`），放在 `/workspace`。
- 每批交付附一份 `Docs/Review_Mxx.md`：时间戳/条目 → 问题 → 处理 → 文件:行 → 验证方式。
- `*.zip` 已在忽略列表里，不会二次进库。

---

## 7. 已知限制

来自 README §5（16 条），按影响排序的摘要：

1. 无 Unity PlayMode 自动化测试，离线证据是静态检查 + 语法树；真编译、IMGUI、重绑、音频、出包仍需编辑器。
2. IMGUI 自身每帧分配，`ALLOC` 不可能真正归零。
3. P2 键盘方向键兜底不可重绑；多手柄共用一套 P2 绑定。
4. 暂停只冻结模拟，闸门/浮动/火焰/BGM duck 仍走渲染时间。
5. 存档只存进度（解锁、最快时间、结局），不存关内血量/弹药/检查点。
6. 无 M4 → M5 存档迁移。
7. 音效是单声道 2D 占位，无 3D 衰减。
8. 粒子上限 240、音效事件 64/帧，极端连锁会丢事件（有意）。
9. 可破坏物贴花悬空（箱子碎了箱顶血迹不跟着消失）。
10. Boss 拉远 198/180 非整数倍，破坏严格像素对齐。
11. 闸门单面封锁，没有破门路线。
12. 无本地化，全部英文占位。
13. 第三关大背景是运行时绘制，首次进入有一次创建尖峰。
14. 字幕整段匀速滚动，不做逐行淡入。
15. 敌人视图池跨关不清空（无泄漏，内存不回落）。
16. 启动场景与 `EditorBuildSettings.asset` 已在仓库，但「列表正确」仍以 `M10 > Validate Build Settings` 的输出为准。

---

## 8. 排障

### 8.1 键盘/鼠标完全没反应

- 先确认 Player Settings 的 **Active Input Handling = Input System Package**（`activeInputHandler = 1`）。改成 Both/Old 会导致 `InputRouter` 收不到事件。
- 只能是新输入系统：如果 Console 有 `InvalidOperationException: You are trying to read Input using the UnityEngine.Input class`，说明有代码走了旧 Input，把该处改成 `InputRouter`/`Mouse.current`。
- 鼠标瞄准需要窗口有焦点；失焦时 `runInBackground` 仍跑模拟，但鼠标位置不更新。
- 单帧点击丢失 → 看 `StepSimulation` 的边沿缓存是否被清（`StripEdges` 只清 pressed，不清 held）。

### 8.2 死亡循环 / 复活就掉坑

- M12 已修：检查点触发时记录玩家接地位置，重生时优先用这个点；若当时在空中，向下 `SolidTopBelow` 取最近实心地面并在 `top + 2` 重生；找不到则回退关卡 `SpawnA`。
- 复现时看日志 `[M12] respawn: point=..., floor=..., cause=...`：
  - `cause=fall` 且 `point` 在坑上 → 检查点 x 下方没有实心地面（单向平台不算），需要改关卡几何。
  - `cause=damage` → 不是重生点问题，看是不是复活在敌人攻击范围里（M12 只保证地面安全，不保证没有敌人）。
- 三个关卡每个检查点的位置见 `LevelOne/Two/Three.Checkpoints`。

### 8.3 启动黑屏 / 没画面

- 先看 Console 有没有 `missing script`：`M5_Boot` 场景是生成的，脚本 GUID 对不上时会出现空对象。
- `GameRoot.SetupServices()` 会**禁用场景里所有现有 Camera** 再新建 `CameraRig`，所以场景里自带相机是正常的，不要以为被删了。
- 没有 `GameRoot` 时 `M5Bootstrap` 会补一个；如果连它都没有（场景被换掉），新建空场景 Play 也不会出画面——确认启动场景是 `M5_Boot`。
- `Assets/Scenes/M5_Boot.unity` 不存在 → 关闭 Unity 重开，让 `M5ProjectSetup` 重新生成。

### 8.4 GitHub 不可达 / push 失败

- 本工程**不依赖** GitHub：不用 Actions，不拉子模块，交付走 zip。
- 如果 `git commit` 报「作者身份未知」，设仓库级 `user.name` / `user.email` 即可。
- 不要反复重试 push；远端凭据缺失时错误不会自己消失。需要远端时再单独处理，交付物以 zip 为准。

### 8.5 出包后 F1 面板数据异常

- `ALLOC` 含 IMGUI 内部控件分配，看到 0.1–0.5 KB/f 属正常；关键是不要出现持续增长。
- `FRAME` 尖峰只在第三关首次进入出现（大背景生成），属已知项。
- `GC` 每秒 > 0 说明又有每帧字符串/装箱，回看 `Hud` 的 `CachedPair/CachedInt` 缓存是否被绕过。
