# M11 Run And Gun

M11 在 M10 之上补 **叙事画面与排版**：三张 640×360 月份牌日场过场插画（第一关任务卡、第二关任务卡、终局 / 结局），一套 GGC Press 民国印刷风拉丁 UI 字体（HUD / 菜单 / 结算 / 字幕，9 u 仍可读，F3 切到 Procedural 时回退 Unity 默认字体），修掉燃烧瓶没有手持与投掷前摇视觉的问题，并把任务卡与结局字幕按 640×360 重排。玩法数值、波次、Boss 与碰撞一律未改。详见 §0。

M1 的单场景斜坡原型，经过 M2 连续关卡、M3 可破坏物 / Boss 闸门 / 掉落 / 暂停重绑 / 程序化音效、M4 第二关、M5 三关战役、M6-M8 角色 / 特效 / 背景 / 掩体、M9 UI、M10 音频与设置之后，M11 补齐过场与字体层：

- 第三关：**百乐门入口与舞厅 → 后台走廊与化妆间 → No.76 总部顶层**，三段式推进。
- 敌人组合：伪军、间谍、日军、日军间谍、重装枪手、尸化犬，第三关 20 波按区域递进。
- 关底最终 Boss **THE OVERSEER**：三阶段，滑步保距 + 点射 / 扇形弹幕 + 核心弱点 + 两次召唤。
- Boss 死亡 → **结算报告** → **MISSION COMPLETE** → **结局插画 + 滚动字幕** → 回主菜单；三关各自保存最快时间。

世界层角色、特效、背景与掩体读取 `Assets/Resources/Art/` 下的 PNG，缺图逐级回退 **Final → Placeholder(PH_) → Procedural**；UI 层走 `UiSkin`，`Procedural` 档回到 M5 的纯代码面板，字体同时回退默认字库。

- 引擎：Unity **2022.3.23f1**（以 `ProjectSettings/ProjectVersion.txt` 为准；URP 14.0.11 对应的就是 2022.3 LTS。历史 README 写的 6000.0.58f1 与工程文件不一致，本批按工程文件记录）
- 包：Cinemachine 2.9.7、Input System 1.7.0、Universal RP 14.0.11（M10 起由编辑器脚本尝试启用 2D 管线）
- 输入后端：Project Settings → Player → Active Input Handling = **Input System Package (New)**
- 启动场景：`Assets/Scenes/M5_Boot.unity`（首次导入后自动生成，也可用菜单 `M5 > Setup Project` 重建）
- 分支：`feature/m11-cutscenes`
- 基线：`origin/feature/m10-audio-settings` @ `ed55c5a`（`main` @ `24f7cc5` 不含 `ed55c5a`，按规则从 M10 分支新建）
- 美术规范：GGC-Art v1.0（`art-spec.md`），M11 新增 3 张过场插画与 1 套 UI 字体


---

## 0. M11 过场插画、UI 字体与燃烧瓶动作（本次交付）

一句话：**三张月份牌过场 + 一套可落地的拉丁 UI 字体 + 燃烧瓶手持 / 前摇动作 + 640×360 任务卡与字幕重排**，玩法层零改动。

### 0.1 交付物

| 内容 | 位置 | 说明 |
| --- | --- | --- |
| 三张过场插画 | `Assets/Resources/Art/Story/` | `story_stage1_card` / `story_stage2_card` / `story_ending`，640×360 |
| 插画生成器 | `Tools/gen_m11_story_art.py` | 复用 M9 光栅器与 PNG 写入器，色板逐像素对齐 §1 |
| UI 字体 | `Assets/Resources/Fonts/GgcPress.ttf` | 13 KB，ASCII 32-126，95 字形 |
| 字体生成器 | `Tools/gen_m11_font.py` | 5×7 骨架 → TrueType 轮廓，需 `fonttools` |
| 字体运行时 | `Assets/Scripts/Art/UiFont.cs` | 新文件；F3 Procedural / 缺字库时返回 null |
| 插画全屏绘制 | `Assets/Scripts/Art/UiSkin.cs` | 增量：`Story` / `StoryTex` / 共享 `Cover` |
| 任务卡与字幕重排 | `Assets/Scripts/Game/Hud.cs` | 增量：左侧 280 u / 320 u 纸面板，字体接入 |
| 燃烧瓶手持与前摇 | `Assets/Scripts/Game/PlayerView.cs` | 增量：副手瓶、0.10 s 抬瓶、躯干前后倾 |
| 投掷姿态计时 | `Assets/Scripts/Core/SimPlayer.cs` | 仅表现字段 `MolotovPoseT`，不改速度 / 冷却 / 伤害 |
| 投掷瓶显隐 | `Assets/Scripts/Game/FxView.cs` | 前 0.10 s 不画飞行瓶，让手持瓶接上 |
| 菜单 / 设置字体 | `PauseMenu.cs` / `SettingsPanel.cs` | 增量：同一字体与 F3 回退 |
| 校验脚本 | `Tools/verify_cs.py` / `verify_ui_layout.py` / `verify_art_spec.py` | 增量：story 字面量、字体存在、3 张插画规格、新面板安全区 |
| 完整工程包 | `M11RunAndGun.zip` | 不含 `Library/`、`Temp/`、`obj/`、`Builds/` |

### 0.2 三张月份牌日场过场

| 文件 | 场景 | 画面主体 | 文字接入点 |
| --- | --- | --- | --- |
| `story_stage1_card.png` | 第一关任务卡：石库门巷口晨光，砖墙 / 玉绿招牌 / 灯笼 / 远景天际线 | 主角背影（64 u × 2.3）在右侧走向弄堂，副手可辨 | 任务卡左侧纸面板 |
| `story_stage2_card.png` | 第二关任务卡：码头、水面、仓库山墙、吊机与木箱 | 挎枪主角在右侧栈桥，木箱打 “76” 钢印 | 任务卡左侧纸面板 |
| `story_ending.png` | 终局 / 结局：江面日出、远景城市、堤岸 | 两名跑者背影走向低太阳，猩红 / 黄铜围巾 | 结局字幕左侧纸面板 |

**硬约束（已按规范执行）**

- 画布 **640×360**，全幅不透明，二值 alpha，**每个像素都是 §1 色板原色**，无渐变、无羽化。
- 外轮廓沿用 **2.4 u 墨边 `#14100E`**，每材质最多 3 阶；半调点只出现在天空区。
- **文字层不挡主体**：三张图的主体都排在 `x ≥ 326`；任务卡面板 `x = 24..304`，结局面板 `x = 24..344`，`verify_ui_layout.py` 把这两条写成硬检查。
- 第一 / 二关任务卡直接铺插画；第三关没有专属插画，复用主菜单 `ui_menu_daycard`，版式与字体保持一致。任何 PNG 缺失时回退 `UiSkin.DayCardFallback()` 的纯代码色带。

### 0.3 GGC Press UI 字体

- **字形**：95 个 ASCII 字形（32-126），5×7 骨架与 `Tools/gen_ui_art.py` 的世界内招牌字同一套骨架；1000 upm、capHeight 700、xHeight 500、ascender 800 / descender -200。
- **风格**：厚重、方切、字距偏紧的月份牌 / 铅印标题字；基线上每一行多 8 u 的“油墨外扩”，避免纯像素方块感。小写按月份牌惯例做成 **85% 小型大写**（`No.76` 显示为 `NO.76`）。
- **落地**：真 TrueType 轮廓，不是位图字体，所以 720p / 1080p / 1440p 都由 Unity 动态栅格化；**正文仍保持 9 u 下限**，标题 18 u / 栏头 13 u / 正文 10 u / 按钮 11 u。
- **接入范围**：`Hud`（HUD、主菜单、关卡选择、结算、任务卡、结局字幕）、`PauseMenu`、`SettingsPanel` 的所有可读样式。
- **回退**：`UiFont.Load()` 在 `ArtLibrary.Quality == Procedural`（F3）或 TTF 缺失时返回 null；三个面板按 `UiFont.Available` 变化重建样式，自动回到 Unity 默认字体，不残留半套字体。
- 生成方式：`python3 Tools/gen_m11_font.py`（需先 `pip install fonttools`；仓库只提交 TTF 与脚本，运行时不依赖 fonttools）。

### 0.4 燃烧瓶手持与投掷前摇

问题：此前燃烧瓶只有飞行体与火区，出手瞬间没有手持物、没有抬瓶动作，玩家读不出“我扔了”。

- **手持**：`PlayerView` 新增副手 `HandL` 与 `ArtDraw.Molotov()` 瓶身（0.6×），只要 `Molotovs > 0` 就挂在腰侧，随走路轻微起伏，朝向跟随 `Facing`。
- **前摇**：`SimPlayer.MolotovPoseT` 是**纯表现计时器**，投掷成功时置 0.30 s。0–0.10 s 瓶身从腰侧抬到肩后、旋转 -55°、躯干后仰 1.6 u；0.10 s 起瓶身隐藏、躯干前倾 2.2 u 做释放跟随。
- **飞行体衔接**：`FxView` 在瓶子生命的前 0.10 s 不画飞行贴图，让“手持瓶”与“飞行瓶”不在同一帧重复；`SimBottle` 的位置、速度、碰撞体与火区生成完全没动。
- **未改玩法**：`WeaponTable` 的 `MolotovCooldown / SpeedX / SpeedY / Gravity / Life`、`SimWorld.ThrowMolotov`、所有碰撞与伤害判定保持 M10 原值。手持瓶只出现在表现层，不参与碰撞。
- 已知取舍：主角帧表没有专门的“投掷”动画帧，前摇靠瓶身轨迹 + 躯干倾角表达，不改 51 帧资产、不改 Animator。

### 0.5 任务卡与结局字幕版式（640×360）

| 面板 | 矩形（u） | 内容 | 约束 |
| --- | --- | --- | --- |
| `mission_panel` | `24, 48, 280, 264` | FIELD ORDER / STAGE / 区域 / MISSION 两行 / 区域列表 / 跳过倒计时 | 右侧 `x ≥ 320` 留给插画主体；不进右下 190×120 闷键区 |
| `credits_panel` | `24, 24, 320, 312` | Logo / THE END / 结束语 / 23 行滚动字幕 / 返回提示 | 右侧 `x ≥ 352` 留给双人主体；字号 9–13 u |
| `results_panel` | `80, 34, 480, 292` | 结算数据（沿用 M9 版式） | 全屏状态，不参与 HUD 重叠检查 |

- `StageCards` 原来一行放不下 640×360 的面板，M11 在 `   -   ` 处拆成两行（如 `CLEAR THREE WAVES` / `BREAK THE BUTCHER`），10 u 正文不再挤成一条。
- 所有文字仍走 `U(x, y, w, h, s)` 设计单位，12 u 安全边、9 u 字号下限、闷键区规则与 M9 一致。

### 0.6 校验结果

```
python3 Tools/verify_cs.py
→ 51 .cs files, 92 types declared
→ UI literals referenced: 19, PNGs on disk: 28
→ story literals referenced: 3, plates on disk: 3
→ UI font: GgcPress.ttf
→ 0 problem(s)

tree-sitter C# 语法树解析（/tmp 脚本，未入仓库）
→ 51 files parsed, 0 syntax error

python3 Tools/verify_ui_layout.py
→ HUD elements: 14, overlay plates: 3
→ fonts: title=18u, heading=13u, body=10u, small=9u, button=11u
→ layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor

python3 Tools/verify_art_spec.py
→ 28 UI assets ok
→ 3 cutscene plates ok (640x360 full bleed, palette exact)
→ 349 files checked, 0 problem(s)
```

- 沙箱内**没有 Unity、没有 dotnet / mono / Roslyn**，以上是括号 / `#if` / `Type.Member` / 资源字面量检查 + tree-sitter 语法树，**不是 Roslyn / Unity 编译**；真编译与目视验收见 §0.7。
- 字体文件另做了离线轮廓渲染抽样（ASCII 三行 + `No.76 / 100% / x4`），确认字形闭合、窄标点不重叠；Unity 内的最终显示仍需编辑器确认。

### 0.7 需要在 Unity 编辑器里目视确认

1. **真编译**：打开工程 Console 0 error；新增 `UiFont.cs`、`Tools` 不影响编译。
2. **字体导入**：选中 `Assets/Resources/Fonts/GgcPress.ttf`，确认 Font Importer 正常、无缺字警告；`Resources.Load<Font>("Fonts/GgcPress")` 返回非空。
3. **字号可读性**：720p（2×）/1080p（3×）/1440p（4×）各看一遍 HUD 的 9 u 正文、结算表、字幕行，确认不糊、不叠字、不被纸面板裁切。
4. **F3 回退**：在 HUD / 主菜单 / 设置页 / 结局字幕各按一次 F3 切到 Procedural，确认字体立刻回默认、再切回 Final/Placeholder 时 GGC Press 恢复；不能出现半截样式或空字。
5. **三张插画**：主菜单进入第一 / 二关看任务卡，确认左侧面板没有压住人物 / 木箱 / 吊机；第三关复用日场背景是否可接受；结局看字幕滚动时双人主体是否完整露出。
6. **字幕滚动**：23 行从 `THE END` 下方滚到底，最后一屏能看到 `M1 - M11 / ALL STAGES UNLOCKED`，底部返回提示不被面板裁掉。
7. **燃烧瓶**：P1 / P2 各扔一瓶，确认腰侧有瓶、0.10 s 抬瓶、释放后飞行瓶从手前方出现；左右朝向、上下瞄准、翻滚 / 倒地 / 死亡时不出现悬浮瓶；F3 Procedural 下同样成立。
8. **玩法回归**：随便打一关，确认投掷冷却、火区伤害、敌人受击、碰撞与 M10 一致（本批只改表现）。
9. **工程包**：解压 `M11RunAndGun.zip` 到空目录用 Unity 2022.3.23f1 打开，确认 `Assets/Resources/Art/Story`、`Assets/Resources/Fonts` 都被导入，启动场景与三关可进。

### 0.8 未完成 / 已知限制

- **字体不含 CJK**：工程当前 UI 全英文，字体只覆盖 ASCII 32-126；后续要做中文化需另出中文字库。
- **只有一个字重**：`FontStyle.Bold` 由 Unity 沿用同一套轮廓，没有真正的 Heavy / Medium 两档；标题靠字号与色块区分。
- **小写是小型大写**：这是月份牌风格的有意选择，不是排版错误；如需真小写需补 26 个独立字形。
- **插画是程序化海报构成**，不是手绘原画；640×360 源图在 1440p 下会双线性放大变软，正式发行建议按 2× 重出。
- **没有专用投掷动画帧**：前摇是瓶身 + 躯干倾角的叠加表现，未新增 51 帧角色资产。
- **沙箱无法编译 / 无法看 Unity 画面**：§0.7 的 9 项必须由有编辑器的环境确认。

---

## 0A. M10 音频、设置与打包（上一批）

一句话：**四段程序化循环 BGM + 统一混音 + 可持久化的设置页 + URP 2D 初始化脚本 + Windows 构建脚本**，玩法层零改动。

### 0.1 交付物

| 内容 | 位置 | 说明 |
| --- | --- | --- |
| 四段循环 BGM 合成与淡入淡出 | `Assets/Scripts/Game/MusicPlayer.cs` | 新文件，菜单 + 三关各一段 |
| 混音总线 / 暂停与结算淡出 | `Assets/Scripts/Game/AudioDirector.cs` | 新文件，Master × Music / Master × SFX |
| 设置持久化 | `Assets/Scripts/Game/GameSettings.cs` | 新文件，PlayerPrefs 读写与显示应用 |
| 设置页 IMGUI | `Assets/Scripts/Game/SettingsPanel.cs` | 新文件，AUDIO / DISPLAY / KEYS 三页签 |
| 19 个音效接入总线 | `Assets/Scripts/Game/SfxPlayer.cs` | 增量：`SetBusVolume` / `StopAll` |
| 暂停菜单改为设置入口 | `Assets/Scripts/Game/PauseMenu.cs` | 重绑列表移入设置页 |
| 菜单流程 / BGM 切换 / 设置页入口 | `Assets/Scripts/Game/GameRoot.cs` | 增量：SETTINGS 菜单项、音乐状态、暂停联动 |
| 主菜单 SETTINGS 项与信息卡 | `Assets/Scripts/Game/Hud.cs` | 增量 |
| 设置页左右调整键 | `Assets/Scripts/Game/InputRouter.cs` | 增量：`ValueAxisPressed`（键鼠 / 手柄） |
| URP 2D 初始化 | `Assets/Editor/M10UrpSetup.cs` | 新文件，自动尝试 + 菜单 + 回退 |
| Windows 构建与校验 | `Assets/Editor/M10BuildWindows.cs` | 新文件，`M10 > Build Windows x64` |
| 构建入口复用 | `Assets/Editor/M5ProjectSetup.cs` | 增量：`EnsureBootScene()` |
| URP 下的射线 shader 兼容 | `Assets/Scripts/Game/HurtRaysView.cs` | 增量：SRP 激活时用 URP Sprite-Unlit |
| 完整工程包 | `M10RunAndGun.zip` | 不含 `Library/`、`Temp/`、`obj/`、`Builds/` |

### 0.2 音频架构

**四段循环（全部运行时合成，无音频文件）**

| 段落 | BPM | 和声 | 配器 | 长度 |
| --- | --- | --- | --- | --- |
| 主菜单 | 76 | i - iv - V7 - i（Am Dm E7 Am） | 弱音主旋律 + 拨弦贝斯 + 7 和弦短切 + 刷鼓 | 8 小节 ≈ 25.3 s |
| 第一关 | 96 | i - VI - V - i（Am F E7 Am） | 同上，节奏更密 | 8 小节 ≈ 20.0 s |
| 第二关 | 104 | i - III - V - i（Am C E7 Am） | 加 ride 叮点，码头感更快 | 8 小节 ≈ 18.5 s |
| 第三关 | 84 | i - bII - V - i（Am Bb E7 Am） | 更低、更空，降二度制造黑色感 | 8 小节 ≈ 22.9 s |

- A 和声小调（A B C D E F G#），swing 八分音符；主旋律是 4 小节乐句 + 第二遍上行变奏 + 终止式，不是随机音符。
- 合成：22.05 kHz 单声道；主旋律 = 正弦 + 2/3 次泛音 + 5.1 Hz 颤音；贝斯 = 基频 + 2/3 次泛音的拨弦衰减；和弦 = 三音短切；刷鼓与 thump 用确定性噪声（固定 seed）。
- **无缝循环**：渲染长度 + 1.6 s 尾巴，再把尾巴折回开头；整段归一化到峰值 0.55（克制，不抢枪声）。
- 首次进入菜单 / 关卡时生成对应段落，耗时落在菜单首帧或任务卡 2.4 s 冻结期间。

**混音**

- 两条总线：`Master × Music` 与 `Master × SFX`；19 个音效共用 12 个 AudioSource 声部，`AudioSource.volume` 就是 SFX 总线，正在播放的 one-shot 也会跟随。
- `AudioDirector.Update` 每帧读 `GameSettings`，所以设置页拖动音量**当帧生效**，无需确认。
- 默认值 80 / 70 / 90（主 / 音乐 / 音效）；BGM 源再乘 0.70，整体比音效低一档。
- 音效事件音量（`SfxEvent.Volume`，0.12-0.8）保持不变，只在总线上缩放，19 个音色的相对关系不变。

**淡入淡出**

| 场景 | 行为 |
| --- | --- |
| 菜单 → 关卡 | 新段落从 0 淡入 0.8 s（菜单 1.0 s） |
| 关卡 → 关卡 | 切段 + 0.8 s 淡入 |
| 暂停 | 0.30 s 压到 0（循环仍在跑），恢复 0.30 s 回升，不重启 |
| 结算报告 | 0.6 s 淡出，报告期间静音 |
| 回标题 / 字幕 | 回菜单段落并淡入 |
| 清台/回标题时的残留枪声 | `StopAll()`，避免菜单里还在响爆炸 |

> 不再使用 `AudioListener.pause`：它会把 AudioSource 直接冻住，淡出与尾音都会被切断。

### 0.3 设置页

- **入口**：主菜单第 4 项 `SETTINGS`（START / CONTINUE / STAGE SELECT / **SETTINGS** / QUIT），暂停菜单的 `SETTINGS` 按钮；两处打开的是同一个面板。
- **操作**：鼠标点击；`↑/↓` 或 `W/S` 选行；`←/→` 或 `A/D` 调整；`Enter` 激活；`Esc` / 手柄 B 返回（暂停中只在设置页内关闭，不会误恢复游戏）。
- **AUDIO**：主音量 / 音乐 / 音效三行，`-` / `+` 5% 步进，血条 / 玉绿 / 黄铜三色条 + 百分比，实时可听。
- **DISPLAY**：全屏开关（WINDOWED / FULLSCREEN）；5 档分辨率 `1280×720 / 1366×768 / 1600×900 / 1920×1080 / 2560×1440`；`RESET DISPLAY` 回 1280×720 窗口；底部显示当前窗口尺寸。
- **KEYS**：KEYBOARD + MOUSE / GAMEPAD 两个页签，2 列 × 7 行，点值或 Enter 进入重绑，`RESET BINDS` 清空覆盖；沿用 M3/M5 的 `InputBindings`（`M5.binds.keyboard` / `M5.binds.gamepad` JSON）。
- **持久化键**：`M10.audio.master` / `music` / `sfx`，`M10.display.fullscreen` / `width` / `height`。启动时只有这些键存在才 `Screen.SetResolution`，全新解包仍按工程默认 1280×720 窗口启动。
- 全屏 / 分辨率通过 `Screen.SetResolution(w, h, FullScreenWindow | Windowed)` 立即应用；键位重绑与音量一样，退出重进保留。

### 0.4 URP 2D 初始化

- `Assets/Editor/M10UrpSetup.cs`，`[InitializeOnLoad]` + `delayCall`：首次打开工程时（且当前未指定任何 SRP）自动尝试：
  1. 创建 `Assets/Settings/URP2D/URP_2D_Renderer.asset`（`Renderer2DData`）与 `URP_2D_Asset.asset`（`UniversalRenderPipelineAsset`）；
  2. 用 `SerializedObject` 写入 `m_RendererDataList[0]`、`m_DefaultRendererIndex = 0`，并尽量补上 `UniversalRenderPipelineEditorResources`；
  3. 赋值 `GraphicsSettings.defaultRenderPipeline`，并给**所有 Quality 等级**赋同一个资产；
  4. `AssetDatabase.SaveAssets()` 落盘。
- 已指定 SRP 时只记一条日志并跳过；`SessionState` 保证一个编辑器会话只尝试一次。
- **URP 包缺失 / 离线 / 类型被包版本改名**时只 `LogWarning`，把包名、菜单路径和手动步骤写清楚，工程继续用内置管线，不会因此打不开。
- 菜单：`M10 > Rendering > Setup URP 2D Pipeline`（手动重跑，带对话框）、`Report Rendering Pipeline`（打印当前 Graphics / Quality 指向）、`Revert To Built-in Pipeline`（一键退回，资产保留）。
- 运行时 shader 兼容：`HurtRaysView` 的动态 Mesh 在 SRP 激活时优先 `Universal Render Pipeline/2D/Sprite-Unlit-Default`，找不到才回退 `Sprites/Default`；其余 `SpriteRenderer` 继续用内置 `Sprites/Default`（URP 2D 的 SRPDefaultUnlit 通道会绘制，只是不吃 2D 灯光）。
- **不能保证的部分**：URP 资产必须由 Unity 生成 GUID，沙箱内无法预生成，也没有 Unity 可以验证 2D Renderer 的序列化字段。若自动创建失败或画面异常，按 §0.7 第 6 条手动处理。

### 0.5 打包

- 菜单 `M10 > Build Windows x64`：
  1. `M5ProjectSetup.EnsureBootScene()`：缺 `Assets/Scenes/M5_Boot.unity` 时先保存当前场景再生成，并保证它在 Build Settings 里；
  2. 写 Player Settings：`cj` / `M10 Run And Gun` / `1.0.0`、默认 1280×720、`Windowed`、可缩放、后台运行、Linear；
  3. `BuildPipeline.BuildPlayer` → `Builds/Windows/M10RunAndGun.exe`（StandaloneWindows64），日志打印结果、体积与耗时。
- 菜单 `M10 > Validate Build Settings`（只写 Console，适合批处理）：检查启动场景存在、场景列表第一位是 `M5_Boot`、窗口 / 色彩空间、Active Input Handling、当前渲染管线；有问题的项标 `PROBLEM` 并 `LogWarning`。
- 需要安装 **Windows Build Support (Mono)** 模块；`Builds/` 已在 `.gitignore`。
- 命令行等价步骤写在 §1.1。

### 0.6 校验结果

```
python3 Tools/verify_cs.py
→ 50 .cs files, 91 types declared
→ UI literals referenced: 19, PNGs on disk: 28
→ 0 problem(s)

tree-sitter C# 语法树解析（/tmp 脚本，未入仓库）
→ 50 files parsed, 0 syntax error

python3 Tools/verify_ui_layout.py
→ layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor

python3 Tools/verify_art_spec.py
→ 346 files checked, 0 problem(s)
```

- 沙箱内**没有 Unity、没有 dotnet / mono / Roslyn**，apt 镜像也不可达，因此无法做真正的语义编译，也无法试听 BGM。以上是括号 / `#if` / `Type.Member` / `ui_*` 字面量检查 + 语法树解析，属于"能离线抓到的那部分"。
- 已知未验证项全部列在 §0.7；真编译、试听、URP 画面、Windows 出包必须在 Unity 编辑器里完成。
- **玩法零改动**：`Assets/Scripts/Core/` 与 `LevelOne/Two/Three.cs`、`LevelBuild.cs` 未改一行；碰撞体、数值、波次、Boss 阈值保持 M9 状态。

### 0.7 需要在 Unity 编辑器里确认

1. **真编译**：打开工程看 Console 是否 0 error（新增 4 个运行时脚本 + 2 个编辑器脚本）。
2. **BGM 听感**：四段循环是否顺、接缝是否可闻、菜单 / 三关切换是否自然；与枪声 / 爆炸的比例是否合适；把音乐调到 0 再回 100 是否立即生效。
3. **淡入淡出**：暂停 0.3 s 压下、恢复 0.3 s 回来；Boss 死亡进入结算时 0.6 s 淡出；下一关淡入；回标题不残留枪声。
4. **设置页版式**：1080p（3×）与 720p（2×）下三个页签、音量行、分辨率行、键位 2 列 7 行是否溢出 / 重叠；鼠标 + 键盘 + 手柄各走一遍。
5. **显示设置**：全屏 ↔ 窗口切换、五档分辨率、`RESET DISPLAY`；退出重进后是否保持；多显示器下是否落在预期屏幕。
6. **URP**：看 Console 是否有 `[M10] URP 2D pipeline ready`；`M10 > Rendering > Report Rendering Pipeline` 确认 Graphics 与所有 Quality 指向 `URP_2D_Asset`；进关卡确认精灵颜色、血贴花、受击射线、视差层、IMGUI 皮肤都正常（尤其 `HurtRaysView` 的 Mesh 不应是洋红）。异常时用 `Revert To Built-in Pipeline` 退回，并把 `Assets/Settings/URP2D` 下的资产重建。
7. **Windows 构建**：`M10 > Validate Build Settings` 应打印 `result: OK`；`M10 > Build Windows x64` 出 `Builds/Windows/M10RunAndGun.exe`，运行后主菜单 / 三关 / 设置 / 退出都正常。
8. **暂停菜单**：原来的重绑列表已移到设置页，确认 RESUME / RESTART STAGE / QUIT TO TITLE / SETTINGS 四个按钮与 448×216 面板不空、不挤。
9. **键位重绑**：改一个键后进关卡确认生效，退出重进仍生效；`RESET BINDS` 恢复默认；重绑中 `Esc` 取消。

### 0.8 未完成 / 已知限制

- **BGM 是程序化占位**，不是 1937 原声采样；风格靠和声小调、swing、7 和弦与刷鼓逼近，不能替代真实录音。要换正式音乐时，把 `MusicPlayer.Build` 换成 `Resources.Load<AudioClip>` 即可，混音与淡入淡出不用改。
- **没有独立 AudioMixer 资产**：总线由两条 AudioSource 音量实现，因此没有 Mixer 的快照 / 可视化曲线；如果后续要加低通"暂停闷音"，需要引入 `.mixer` 资产。
- **分辨率表固定 5 档**，没有读取 `Screen.resolutions`，超宽屏 / 非 16:9 只能选这五档（窗口模式可手动拉伸）。
- **设置页仍是英文**，沿用 Unity 内置字体（内置字体缺中文字形）。
- **URP 自动创建依赖包内类型名**（`Renderer2DData` / `UniversalRenderPipelineAsset`），URP 大版本升级后若改名会退回内置管线；脚本已把手动步骤写进 Warning。
- **首次生成 BGM 有约 100-200 ms 的卡顿**，位置在菜单首帧或任务卡冻结期；若以后接真实音频文件，这一段会消失。
- **没有做音量滑条的拖动**：设置页用 `-` / `+` 5% 步进 + `←/→`，没有连续拖拽控件。

---

## 0B. M9 UI 与品牌视觉（上上批）

一句话：**把 M5 的代码面板换成一套可替换的纸片皮肤，并补上标题 Logo、主菜单、关卡选择、任务卡、结算与字幕。**

### 0.1 交付物

| 内容 | 位置 | 数量 |
| --- | --- | --- |
| UI 皮肤 / 品牌 PNG | `Assets/Resources/Art/UI/` | **28 张**（含 11 个图标） |
| 运行时皮肤 | `Assets/Scripts/Art/UiSkin.cs` | 1 个新脚本 |
| HUD / 菜单 / 结算 / 字幕重做 | `Assets/Scripts/Game/Hud.cs` | 全文件重写 |
| 暂停菜单重皮 + 重开 / 回标题 | `Assets/Scripts/Game/PauseMenu.cs` | 全文件重写 |
| 菜单流程 / 任务卡计时 / 结果返回 | `Assets/Scripts/Game/GameRoot.cs` | 增量修改 |
| 菜单上下 / 返回键（键鼠 + 手柄） | `Assets/Scripts/Game/InputRouter.cs` | 3 个输入分支都补齐 |
| UI 导入规则（PPU 4、pivot 居中） | `Assets/Editor/ArtImportRules.cs` | 增量修改 |
| UI 生成器 | `Tools/gen_ui_art.py` | 1 个新脚本 |
| 资源规格校验（扩到 UI） | `Tools/verify_art_spec.py` | 增量修改 |
| 版式校验（安全区 / 不重叠 / 9u 下限） | `Tools/verify_ui_layout.py` | 1 个新脚本 |
| C# 离线检查 | `Tools/verify_cs.py` | 1 个新脚本 |
| 素材总览 / 三张画面 mock | `Docs/ArtPreview/ui_kit.png`、`ui_menu_mock.png`、`ui_hud_mock.png`、`ui_results_mock.png`、`ui_screens.png` | 5 张 |
| 完整工程包 | `M9RunAndGun.zip` | — |

### 0.2 资源规格

所有 UI 图都是 **调色板 1:1、硬边 alpha（0 / 255）、无羽化**；1 u = 4 px。

| 资产 | 画布 | 9-slice 边 | 用途 |
| --- | --- | --- | --- |
| `ui_panel_paper` | 96×96 | 20 px = 5 u | 玩家面板、信息卡、结算底板；纸面 + 2.4 u 墨边 + 黄铜角钉 |
| `ui_panel_ink` | 96×96 | 20 px | 深色卡（字幕 / 暂停备用） |
| `ui_btn_idle / hover / active / locked` | 96×48 | 12 px = 3 u | 菜单与按钮四态；active 为猩红 CTA，locked 为纸-2 + 墨色斜纹 |
| `ui_slot_frame / ui_slot_active` | 48×24 | 8 px = 2 u | 三个武器槽；当前槽猩红 |
| `ui_bar_frame` | 64×16 | 8 px | 血条 / 救援条 / Boss 条凹槽 |
| `ui_bar_fill_hp / gold / jade` | 32×12 | — | 三色填充，各 3 阶（亮 / 基 / 暗，不加黑） |
| `ui_boss_frame` | 160×40 | 20 px | Boss 铭牌，黄铜内线 + 角钉 |
| `ui_stamp_frame` | 128×48 | 12 px | 检查点 / CLEARED 印章，中间镂空可叠字 |
| `ui_icon_*` | 32×32 | — | hp / ammo / weapon / molotov / boss / clock / lock / check / pause / star / wave，共 11 个 |
| `ui_logo_title` | 512×160 | — | **SHANGHAI NOIR** 两行锁版：墨描边 + 纸字 + 黄铜侧饰 + 猩红分隔 |
| `ui_menu_daycard` | 640×360 | — | 月份牌日场：暖色三段天空、日轮、砖楼、玉绿拱门、灯笼、1937 日历牌、墨 + 黄铜画框 |
| `ui_menu_photo` | 192×128 | — | 菜单右侧月份牌人像（玉绿椭圆、旗袍、折扇） |

生成：`python3 Tools/gen_ui_art.py`（自带栅格器，无 PIL；同时重出 `Docs/ArtPreview/` 的 5 张预览）。

### 0.3 HUD 版式（640×360，最小 9 u）

| 元素 | 位置 (x, y, w, h) | 说明 |
| --- | --- | --- |
| P1 面板 | 12, 12, 244, 64 | 血滴图标 + `P1` + 武器名 + `82/100 HP` + 血条 + 三槽 + 弹量 + 燃烧瓶数 |
| P2 面板 | 12, 82, 244, 64 | 双人时出现，强调色改黄铜金 |
| 状态面板 | 384, 12, 244, 46 | `STAGE / ZONE` + `WAVE n/m` + `TIME` |
| 阶段提示 | 262, 62, 248, 22 | 开局 3.2 s，任务卡期间隐藏 |
| 闸门提示 | 262, 86, 248, 22 | 关门 / 开门 |
| 拾取提示 | 262, 112, 168, 26 | 弹药 / 燃烧瓶图标 + `+6 AMMO` |
| 检查点印章 | 208, 148, 224, 52 | 有队友倒地时让位，不叠 |
| 倒地卡 | 262, 140 / 192, 228, 46 | 倒计时 + 救援进度条（金） |
| 拾取交互 | 262, 206, 248, 22 | 有人倒地时不画 |
| P2 加入提示 | 176, 228, 264, 20 | 单人且 Boss 未出场时 |
| Boss 铭牌 | 150, 248, 296, 38 | 名字 + 阶段 / 弱点提示 + 血条 |
| Boss 击破卡 | 150, 240, 296, 52 | 占用 Boss 铭牌位置，1.4 s 后进结算 |
| 帮助条 | 12, 296, 320, 52 | 三行 9 u 操作说明，F1 折叠 |

- 字号：标题 18 u / 小标题 13 u / 按钮 11 u / 正文 10 u / 最小 9 u；不允许 9 u 以下正文。
- 命中白闪、受击放射线、血贴花仍然走 M6-M8 的管线，未改。
- `Tools/verify_ui_layout.py` 把上表固化成检查：12 u 安全边、互斥元素、右下 190×120 闷键区、9 u 下限。

### 0.4 主菜单、关卡选择与 Logo

菜单不是一张静态图，而是 `GameRoot` 的小状态机（`MenuPage` 0 = 根菜单，1 = 关卡选择）：

| 项 | 行为 |
| --- | --- |
| START STAGE 1 | 直接开局第一关 |
| CONTINUE STAGE n | 从已解锁的最高关继续（`ContinueLevel`） |
| STAGE SELECT | 进入三关列表：编号、分区、**锁定态**、**最快时间** |
| QUIT | 编辑器内 `isPlaying = false`，Player 里 `Application.Quit()` |

- 键盘 `W/S`、`↑/↓`、手柄十字键 / 左摇杆上下移动；`Enter / Space / 手柄 A` 确认；`Esc / 手柄 B` 返回。鼠标可直接点按钮与关卡行。
- 右侧信息卡随选中项切换：关卡、最快时间、战役进度，并放月份牌人像。
- 标题区优先读 `ui_logo_title`；缺图时退回 `SHANGHAI NOIR` 文本标题，不会空白。
- 关卡选择的三行都是可点区域：未解锁行画锁定纹理 + 锁图标，点击无效。

### 0.5 结算、MISSION COMPLETE 与滚动字幕

- 结算底板是 480×292 的纸卡，背景是月份牌日场 + 62 % 墨色遮罩，不再压暗游戏画面；标题 18 u、数据 13 u、说明 9 u。
- 1 / 2 关标题为 `STAGE n CLEAR`，第 3 关为 **MISSION COMPLETE**，副标 `No.76 HAS FALLEN - THE CAMPAIGN IS OVER`。
- 右侧盖 `CLEARED / COMPLETE` 印章与通关时间；左侧 TIME / KILLS / ACCURACY + 双人阵亡数。
- 主按钮走 `ui_btn_active`（猩红）；`ResultsDelay > 0` 时禁用 1.4 s；`Esc` 回标题。
- 字幕：`SHANGHAI NOIR` 小 Logo + 21 行制作名单（CAST / STAGES / ART / SOUND / M1-M9），组内裁剪滚动，`Enter / Space / A` 回菜单。

### 0.6 关卡开始任务卡

- 每次 `StartLevel` 冻结固定步长 **2.4 s** 并叠一张 360×196 纸卡：`STAGE n`、分区、MISSION 一行目标、分区列表、`ENTER / SPACE TO SKIP`。
- 任意确认 / 返回键立即跳过；冻结期间不推进模拟，敌人不会偷跑。
- 这是"过场卡"的版式实现，**P2-4 的三张手绘过场插画未出图**（见 §0A.9）。

### 0.7 程序化回退与 F3

- `UiSkin.Active` 直接看 `ArtLibrary.Quality`：`Procedural` 档不加载任何 UI PNG，`Plate / Bar / Slot / Button / DayCard` 全部走代码画法（纸面 + 墨边 + 硬投影）。
- 单个文件缺失只影响该元素：例如没有 `ui_bar_frame`，血条退化为墨框 + 纸槽；没有 Logo 就画文本标题。
- F3 循环三档，HUD 与菜单立即换肤，不需要重开关卡。

### 0.8 校验结果

```
python3 Tools/verify_art_spec.py
→ 346 files checked, 0 problem(s)     # 318 张旧资产 + 28 张 UI

python3 Tools/verify_ui_layout.py
→ HUD elements: 14, fonts: title=18u ... small=9u
→ layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor

python3 Tools/verify_cs.py
→ 44 .cs files, 82 types declared
→ UI literals referenced: 19, PNGs on disk: 28
→ 0 problem(s)
```

- UI 资产：28 张全部尺寸命中、纯调色板、0/255 alpha；面板/按钮外圈闭合墨边；印章中间镂空；图标有墨线且不触边。
- C#：花括号 / 圆括号 / 方括号配对、`#if/#endif` 配对、`Type.Member` 交叉引用（`Root.*` / `UiSkin.*` / `ArtSpec.*`）、`ui_*` 字面量对应的 PNG 存在，44 个文件 0 问题。**不是 Roslyn 编译**，仍需 Unity 里真编译（§0A.9 第 1 条）。
- 未改动：`SimPlayer` / `SimEnemy` / `SimWorld` / `SimProp` / `Models` 的数值、碰撞盒、64 u / 96 u 比例、波次与 Boss 逻辑。

### 0.9 需要在 Unity 编辑器里目视确认

1. **真编译**：打开工程看 Console 是否 0 error；`Assets/Resources/Art/UI/` 首次导入应为 Sprite / PPU 4 / pivot 居中 / Clamp / 无 mipmap（`ArtImportRules`）。
2. **HUD 字号**：1080p（3×）与 720p（2×）各跑一关，确认 9 u 说明、10 u 弹量、`WAVE / TIME` 不糊、不截断；重点看双人时 P2 面板与右侧提示是否挤压。
3. **9-slice 接缝**：把窗口改成非 16:9（如 16:10、4:3），检查面板四角不变形、纸面不出现拉伸条纹、黄铜角钉保持 5 u。
4. **菜单**：键盘上下 + 鼠标悬停 + 手柄十字键各走一遍；确认选中项猩红 CTA、未选中纸按钮、信息卡随项切换、`STAGE SELECT` 的锁定行不可点、最快时间与 `ProgressStore` 一致。
5. **任务卡**：每次开局看 2.4 s 冻结与跳过；卡面文字不溢出，分区名与本关一致。
6. **结算 / 字幕**：三关各打一次（可用 `MISSION COMPLETE` 路径），确认长 Boss 名、双人阵亡数、`CLEARED` 印章、按钮禁用 1.4 s、Esc 回标题、字幕滚动不越界。
7. **暂停**：重绑列表 2 列 7 行是否可读，RESUME / RESTART STAGE / QUIT TO TITLE 是否都生效，重开后是否保留双人。
8. **F3 回退**：切到 `Procedural`，HUD / 菜单 / 结算应回到代码面板且不报错；再切回 `Final` 应恢复 PNG。
9. **闷键区**：HUD 最右下 190×120 不应出现提示文字（本批已按坐标避开，仍建议目视确认一次）。

### 0.10 未完成 / 已知限制

- **标题 Logo 是程序生成的像素字锁版**，不是手绘字形；`NOIR` 的描边在 4K 下可能显粗，需要手绘字时直接覆盖同名 512×160 PNG 即可。
- **P2-4 的三张手绘过场插画未出图**：任务卡只做了版式与文字，没有人物 / 场景插画层。
- **没有引入自定义字体**：正文仍用 Unity 内置字体，9 u 在低分辨率下不如专用像素字锐利；`Assets/Resources/Fonts` 仍是空的。
- **界面文案只有英文**：内置字体缺中文字形，本批没有做中文 UI；`SHANGHAI NOIR` 品牌名与关卡名保持英文。
- **菜单没有音量 / 显示设置页**，暂停页仍只做重绑；手柄导航没有焦点音效。**→ M10 §0.3 已实现设置页（主菜单 + 暂停双入口）。**
- 字幕时间轴与滚动速度写死在 `Hud.DrawCredits`（16 u/s），没有编辑期配置。

---

## 0C. M8 场景与掩体（上上上批）

三件事：**十套分区背景（9 个既有 BackdropZone + 新增巷口）**、**四档掩体三态加碎片**、**上/下瞄准枪管穿头修复**。

> 关于"九套"：规范 P2-1 的 9 套按既有 `BackdropZone` 计（街道/酒吧/广场/码头/仓库/装卸/百乐门/后台/顶层）。任务清单把第一关的**巷口**也单列，所以本批实际出 **10 套**：新增 `BackdropZone.Alley = 9`，第一关 0–1300 不再裸用视差城市，而是有自己的巷口玩法层。多出的一套不影响任何既有分区。

### 0.1 交付物

| 内容 | 位置 | 数量 |
| --- | --- | --- |
| 分区背景层（640×360） | `Assets/Resources/Art/Env/` | **60 张**（10 区 × sky/far/mid/play/fore/fx） |
| 掩体图（PPU 4） | `Assets/Resources/Art/Cover/` | **16 张**（4 档 × intact/broken/ruined/debris） |
| 掩体图集页 + 切图清单 | `Assets/Resources/Art/Cover/cover_atlas_{kind}.png/.json` | 4 页 512×512 |
| 运行时接入 | `ArtLibrary.cs` / `ArtDraw.cs` / `ParallaxCity.cs` / `LevelBuild.cs` / `LevelOne.cs` / `PropView.cs` / `PlayerView.cs` / `GameRoot.cs` / `ArtImportRules.cs` | 9 个脚本 |
| 生成器（背景 + 掩体 + 预览） | `Tools/gen_env_cover_art.py` | — |
| 规格校验器（扩到背景 / 掩体 / 图集） | `Tools/verify_art_spec.py` | — |
| 瞄准挂点校验器 + 8 方向预览 | `Tools/verify_aim_grip.py` / `Docs/ArtPreview/aim8_grip.png` | — |
| 分区合成 / 掩体状态预览 | `Docs/ArtPreview/env_zones.png`、`cover_states.png` | 2 张 |
| 完整工程包 | `M8RunAndGun.zip` | — |

### 0.2 五层视差与分区切换

命名：`env_{zone}_{layer}_a.png`，`layer ∈ {sky, far, mid, play, fore, fx}`，`zone ∈ {alley, street, bar, plaza, docks, warehouse, loading, paramount, backstage, hqtop}`。

| 层 | 因子 | M8 内容 | 运行时位置 |
| --- | --- | --- | --- |
| L0 sky | 0 | 三色带夜空 + 墨边月亮 + 平涂云 | `ParallaxCity` 平铺，屏幕固定 |
| L1 far | 0.18 | 城市剪影 / 码头吊机 / 钟楼，亮窗 `#F6C877` | `ParallaxCity` |
| L2 mid | 0.42 | 店铺立面、酒吧窗景、石拱廊、集装箱、仓库钢墙、百乐门夜景、后台砖廊、顶层天际线 | `ParallaxCity` |
| L3 play | 1.0 | 分区后墙 / 矮墙 / 闸门 / 门洞，室内挖窗洞透 L2 | `LevelBuild.Backdrop` 按 640 平铺 |
| L4 fore | 1.25 | 灯柱、线缆、幕布、吊链、栏杆，纯墨 60–85 % | `ParallaxCity`，排在角色前 |
| FX | 0.5 | 雨丝 + 溅点、灯光锥、蒸汽、灰尘 | 有 PNG 时替换程序化雨/雾 |

- `ArtLibrary.Env(zone, layer)` 用 **PPU 1、pivot (0,0)** 建 Sprite，画布 1 px = 1 u；`play` 层放在 `y = -42`，让设计地面线 318 正好落在世界 y=0。
- `ParallaxCity.SetZone("ALLEY" | "STREET" | …)` 由 `GameRoot` 在开局与每次 `world.ZoneName` 变化时调用，只换 Sprite 与平铺位置，不重建层级。
- **程序化回退保留**：`ArtDraw.ZoneBack`、`Sky/City/Facade/Foreground/Rain` 一行未删；`ArtQuality.Procedural` 或 PNG 缺失时走旧画法。背景/掩体没有 PH 版本，所以 `Placeholder` 档也读取正式图（`Procedural` 档才是纯代码）。
- L3 的每段墙按 `ZoneOrder` 递增排序（巷口最低、顶层最高），后一段自然盖住前一段 640 平铺多出的尾巴，不会出现半张墙压住下一区。

### 0.3 四档掩体三态 + 碎片

| 档 | 文件前缀 | 画布（PPU 4） | 完好 | 受损 | 破碎 | 碎片 |
| --- | --- | --- | --- | --- | --- | --- |
| 木箱 | `cover_wood_*` | 240×160（60×40 u） | 木板 + 黄铜角 | 裂纹、缺角 | 塌落木板堆 | 散落木条 |
| 金属柜 | `cover_metal_*` | 216×184（54×46 u） | 铆钉铁柜 + 警示条 | 凹陷、弹孔、裂口 | 压扁柜体 | 铁皮 + 铆钉 |
| 砖石墩 | `cover_masonry_*` | 256×224（64×56 u） | 砖缝 + 石膏压顶 | 贯穿裂缝、掉角 | 砖砾堆 | 碎砖块 |
| 油桶 | `cover_explosive_*` | 104×144（26×36 u） | 铁桶 + 双黄铜箍 + 警示带 | 弹孔、鼓包 | 压瘪桶 | 桶皮 + 箍 |

- 状态由 `PropView` 按 `Hp / MaxHp` 选：`> 66%` intact、`0–66%` broken、`SimProp.Broken` 后 ruined；`debris` 在破碎时作为背景层叠在废墟下。
- **碰撞尺寸零改动**：`AddProp(...)` 传入的 `w/h` 与 `SimProp` 一字未改，视觉只按 `Model.Size / canonical` 做非等比缩放，最大偏差 8 %（60×52 的砖墩）。
- 油桶保持原逻辑：引信点亮时只闪红，爆炸后整件隐藏（`Exploded`），不显示废墟。
- 图集页：512×512，四个 256 单元（intact/broken/ruined/debris），JSON 给出每个单元的 rect / pivot / PPU；运行时仍读单张 PNG，图集供手绘替换与引擎侧打包用。

### 0.4 上/下瞄准枪管穿头修复

M7 的挂点固定 `hand_r = (±4, 34)`，武器 22–26 u 长、约 9.5 u 厚，90° 上瞄时枪身横跨 x≈-7…2、y≈29…59，正好穿过帽檐与脸。

M8 的规则（`PlayerView.AimGun` / `GunFlip`）：

```csharp
float rise = Mathf.Abs(aim.y);          // 0 水平，1 垂直
float lift = Mathf.Max(0f, aim.y);      // 只在上瞄时抬高
gunPivot.localPosition = new Vector3(side * (4f + 10f * rise), 34f + 6f * lift, 0f);

// 上瞄时把武器排到躯干后面一档：残余重叠被身体挡住，不再"刺穿"脸
steepUp = aim.y > 0.35f;
gunSprite.sortingOrder = steepUp ? order - 1 : order + 2;
```

- 垂直瞄准时 `flipY` 改由 `Facing` 决定（`GunFlip`），让枪身落在头部外侧，而不是压回脸中间。
- 水平瞄准仍是原来的 `(±4, 34)`、`order + 2`，左右跑射手感不变。
- 8 方向像素级校验（`Tools/verify_aim_grip.py`）：修复前上瞄有 **1809** 个枪像素落在头部剪影内；修复后 **0 个可见穿插**（90° 仅 6 px 被头部遮挡，45° / 135° 为 0 px）。预览见 `Docs/ArtPreview/aim8_grip.png`。

### 0.5 校验结果

```
python3 Tools/verify_art_spec.py
→ 318 files checked, 0 problem(s)

python3 Tools/verify_aim_grip.py
→ before fix: 1809 head pixels covered by the barrel
→ after fix : 0 visible head pixels across 10 sector/facing cases
→ PASS
```

- 背景：60 张全部 640×360；RGB 只用规范色板；`play` 层在 y=318 以下完全透明（不盖地面）；非 sky 层保留透明视差区；室内区（仓库/装卸/后台）有顶棚，不会透出月亮。
- 掩体：16 张画布尺寸与上表一致、硬边 alpha、全色板、闭合墨边（含内部破洞与贴地边缘）；4 页图集 512×512 与 JSON 单元数对齐。
- C# 侧（沙箱无 Unity 编辑器）：**43 个 `.cs` 花括号/圆括号/方括号配对 0 问题**，M8 新增符号（`Env` / `Cover` / `CoverSize` / `CoverKind` / `EnvKey` / `SetZone` / `AimGun` / `GunFlip`）与调用点交叉引用全部命中。**这不是完整语义编译**，仍需在 Unity 里做一次真编译（见 §0.6 第 1 条）。
- 未改动：`SimPlayer` / `SimEnemy` / `SimWorld` / `SimProp` / `Models` 的数值、碰撞盒、角色 64 u / Boss 96 u 比例。

### 0.6 需要在 Unity 编辑器里目视确认

1. **真编译与导入**：打开工程先看 Console 是否 0 error；`Assets/Resources/Art/Env/` 第一次导入应把 `env_*` 设为 PPU 1、pivot (0,0)，`cover_*` 设为 PPU 4、pivot (0,0)（`ArtImportRules`）。
2. **分区切换**：第一关从巷口跑到街道/酒吧/广场，第二关码头/仓库/装卸，第三关百乐门/后台/顶层；每次过区时 L0–L2、L4、FX 应整体换图，不能出现两层叠影或 1 px 地平线漂移。
3. **接缝**：每层都是 640 平铺，重点看 640 的整数倍处（建筑/集装箱边界）是否出现明显重复或接缝；如有，记录具体区与 x。
4. **室内不穿帮**：酒吧、仓库、装卸、后台、百乐门抬头看天花板，不应看到月亮/雨；酒吧与百乐门的窗洞应透出缓慢移动的 L2 夜景。
5. **掩体状态**：打木箱/金属柜/砖墩，观察 66 % 血线切图是否干净；打碎后废墟不挡路（碰撞已关），碎片层不遮住角色脚部。
6. **油桶**：引信闪烁期间仍是"受损"桶，爆炸后整件消失，不残留废墟。
7. **上/下瞄准**：鼠标缓慢绕一圈，重点看 45°/90°/270°；枪应在头侧或头后，枪口不被脸截断，水平方向仍握在手上。再切 `Procedural` 档确认程序化枪条也不穿头。
8. **F3 三档**：`Final` / `Placeholder` 都应是新背景 + 新掩体；`Procedural` 回到 M2 的程序化墙面与方块掩体，且不报错。
9. **像素密度**：背景是 1 px = 1 u、角色是 PPU 4，两者在 1080p 下都应清晰；若背景被 Bilinear 拉糊，确认 `env_*` 的导入 PPU 没有被改成 4。

### 0.7 未完成 / 已知限制

- **画风**：背景与掩体仍是程序化矢量平涂（3 阶色 + 墨边），不是手绘线稿；建筑细节、雨丝方向、砖块磨损达不到手绘上限，属于"可上线的正式占位"。
- **L4 前景与 FX 是静态 PNG**：雨丝、灯光锥 baked 在图里，没有程序化雨的滚动；`Procedural` 档才保留 M7 的动态雨。若需要动态雨，下一批把 FX 拆成两张滚动 tile。
- **接缝**：10 套背景按 640 无缝平铺设计，但随机窗格/广告牌在个别 x 会有重复感，需目视确认（§0.6 第 3 条）。
- **掩体只有 4 档**：规范 P1-6 的 21 种 × 3 状态尚未补齐；本批是四档基础形，其它家具/车辆仍是 `ArtDraw` 程序化（`Crate` / `Container` / `Stone`）。
- **P2 其余项未做**：狙击手 / 掷弹兵（P2-2）、标题 Logo（P2-3）、过场插画（P2-4）、奖励卡（P2-5）、雨雾预设（P2-6）、UI 皮肤（P1-8）。
- **巷口是新增第 10 个分区**：`BackdropZone.Alley = 9`，如果后续要保持"9 套"口径，可把巷口并回街道（删 `LevelOne` 的 `AlleyBack` 一行即可）。

---

## 0D. M7 美术 P2（上上上上批，已完成）


三件事：**特效接运行时**、**武器挂件 + 8 方向躯干**、**剩余两种敌人换正式帧**。仍然是"文件驱动"：`ArtLibrary` 按规范路径加载，丢 PNG 进去即生效，代码只负责换算尺寸与选择帧。

### 0.1 交付物

| 内容 | 位置 | 数量 |
| --- | --- | --- |
| 新增正式角色帧 | `Assets/Resources/Art/Char/` | **68 张**（spy 22 + ijaspy 22 + 主角 fire_d* 24） |
| 武器挂件 | `Assets/Resources/Art/Weapon/` | **4 张** 128×64 |
| 运行时接入 | `ArtLibrary.cs` / `BloodView.cs` / `FxView.cs` / `ParticleFx.cs` / `PlayerView.cs` | 5 个脚本 |
| 生成器（扩到 M7 资产） | `Tools/gen_final_art.py` | — |
| 规格校验器（扩到武器 / 敌种 / 方向帧） | `Tools/verify_art_spec.py` | — |
| 帧序预览（免开 Unity） | `Docs/ArtPreview/{spy,ijaspy}_frames.png`、`weapons.png`、`player_frames.png`（已含方向帧） | 3 张新增 |
| 完整工程包 | `M7RunAndGun.zip` | — |

### 0.2 特效接入运行时

`ArtLibrary.Vfx(name)` 只读 `Assets/Resources/Art/VFX/`，pivot 居中、PPU 4；**没有 PH 版本**，所以只有 `Final` 档才加载，`Placeholder` / `Procedural` 档自动用回程序化画法。

| 资源 | 使用点 | 回退 |
| --- | --- | --- |
| `vfx_blood_flash_00` | `BloodView` 命中白闪 | `ArtDraw.Disc()` + `#FFF6DC` |
| `vfx_blood_splat_00` | `BloodView` 永久地面贴花（24 个 FIFO 池不变） | `ArtDraw.Splat()` |
| `vfx_blood_pool_00` | `BloodView` 死亡血泊 | `ArtDraw.Pool()` |
| `vfx_muzzle_00..02` | `ParticleFx` 枪口火焰（按寿命抽 3 帧） | `ArtDraw.Star()` |
| `vfx_spark_00..02` | `FxView` 命中火花（按寿命抽 3 帧） | 白色圆片 |
| `vfx_explosion_00..05` | `FxView` 油桶 / 爆炸（按寿命抽 6 帧，含油墨圈） | 墨色圆片 + 灯光色圆片 |
| `weapon_molotov` | `FxView` 投掷中的燃烧瓶 | `ArtDraw.Molotov()` |

尺寸换算：一个特效 cell 是 32×16/32 u（128 px / PPU 4），实际内容只占其中一段，因此视图用"内容尺寸常量"做除法，保证换成 PNG 后画面上的覆盖面积与 M6 程序化版本一致：

```csharp
// ArtLibrary.cs
public const float VfxFlashU = 17.0f;     // 白闪
public const float VfxSplatU = 27.0f;     // 血贴花
public const float VfxPoolU  = 30.5f;     // 血泊
public const float VfxMuzzleU = 24.0f;    // 枪口（第 0 帧，后两帧本来就更小）
public const float VfxSparkU = 15.0f;     // 火花（第 0 帧）
public const float VfxExplosionU = 31.5f; // 爆炸（第 5 帧）
```

`BloodView` / `FxView` / `ParticleFx` 监听 `ArtLibrary.QualityChanged`，**F3 切档时销毁并重建自己的池**，不需要重开关卡就能在 Final / Placeholder / Procedural 之间切换。

### 0.3 武器挂件

| 文件 | 游戏内 | 说明 |
| --- | --- | --- |
| `weapon_mauser.png` | 手枪 `MAUSER`（槽 1） | 长套筒 + 前置弹匣 + 黄铜拉机柄 |
| `weapon_mp18.png` | 汤普森 `THOMPSON`（槽 2） | 木托 + 鼓形弹匣 + 前握把 |
| `weapon_arisa.png` | 霰弹枪 `ARISAKA`（槽 3） | 长枪管 + 管状弹仓 + 木托与泵动护木 |
| `weapon_molotov.png` | 燃烧瓶 | 玉绿瓶身 + 纸标签 + 灯火 |

- 画布 **128×64**（32×16 u），PPU 4；三把枪的握把统一在画布 `(5.0, 4.6)`，所以 pivot 是 `(5/32, 4.6/16)`；燃烧瓶居中，pivot `(0.5, 0.5)`。
- 挂点仍是 `hand_r = (±4, 34)`，随 `Aim` **连续角度**旋转（不锁 45°），`aim.x < 0` 时 `flipY`，因此向左射击枪身不倒置。
- `ArtLibrary.WeaponPivot(id)` 与 `Assets/Editor/ArtImportRules.cs` 的导入 pivot 已对齐，覆盖 PNG 不需要改导入设置。

### 0.4 8 方向射击躯干

`ArtLibrary` 的玩家 clip 表新增 `fire_d0 … fire_d7`（每个 3 帧后坐，24 fps），命名仍是规范公式 `char_player_fire_d{N}_{nn}.png`：

| clip | 方向 | clip | 方向 |
| --- | --- | --- | --- |
| `fire_d0` | 右 | `fire_d4` | 左 |
| `fire_d1` | 右上 | `fire_d5` | 左下 |
| `fire_d2` | 上 | `fire_d6` | 下 |
| `fire_d3` | 左上 | `fire_d7` | 右下 |

- `PlayerView` 用 `round(atan2(aim.y, aim.x) / 45°) mod 8` 选 clip，射击（`MuzzleT > 0`）时生效，其余动作不变。
- **左半边方向在生成时就整体镜像**（头部、围巾、大衣一起翻），所以这 8 个 clip 不再叠加 `flipX`；其他 clip 仍按 `Facing` 翻转。
- 躯干按 45° 一档，枪仍按精确角度旋转；找不到方向帧时自动回退旧 `fire`（3 帧胸口后坐），再回退 PH → Procedural。

### 0.5 剩余敌人 spy / ijaspy

| 单位 | 触发场景 | 帧数 | 画布 / 身高 | 辨识要点 |
| --- | --- | --- | --- | --- |
| `spy` 伪军间谍 | `EnemyKind.Knifer`（近战突进） | 22 | 320×320 / 56 u | 墨绿风衣 + 鸭舌帽压低 + 短刀，`fire` 是突刺 |
| `ijaspy` 日军间谍 | `EnemyKind.EliteGunner`（精英枪手） | 22 | 320×320 / 58 u | 深绿制服 + **金色领章** + 步枪，比 `ija` 更暗 |

两者帧表与 `puppet` / `ija` 完全一致（idle 4 / walk 6 / fire 3 / hurt 2 / death 5 / crouch 2），只换 PNG，`EnemyView` 与 `ArtId` 映射未改。

### 0.6 校验结果

```
python3 Tools/verify_art_spec.py
→ 234 files checked, 0 problem(s)
```

新增覆盖：spy / ijaspy 帧集合与身高（55.5 u / 57.2 u，规范 ±2 u）、`fire_d*` 24 帧齐全、4 个武器 128×64 + 全色板 + 闭合墨边 + 不被画布裁切、`weapon_molotov` 与 PH 同名同尺寸。

C# 侧（沙箱无 Unity 编辑器，只能做有限编译校验）：

- Roslyn 语法解析 **43 个 `.cs` → 0 error / 0 warning**；
- `ArtSpec.cs` + `ArtLibrary.cs` 对 Unity API 桩做**语义编译 0 error / 0 warning**（覆盖新增的 `Vfx` / `WeaponPivot` / clip 表）；
- `Models` / `SimConst` / 碰撞盒 / `VisualHeight` / `PivotOf` 均未改动，角色 64 u、Boss 96 u 比例不变。

### 0.7 需要在 Unity 编辑器里目视确认

1. **F3 → Final**，Console 的 `Art quality -> Final loaded: N missing: M` 中 `missing` 应为 0；进关卡后 `loaded` 随枪口/血/爆炸出现继续增长（VFX 是按需加载的）。切到 `Placeholder` 档时 `missing` 会显示 8，因为 8 个 `fire_d*` 方向帧没有对应 PH（预期行为，会自动回退旧 `fire`）。
2. **特效尺寸**：血贴花、血泊、火花、爆炸换成 PNG 后与 M6 程序化版本对比，不应出现明显变大 / 变小；贴花上限仍是 24 个 FIFO。
3. **血贴花颜色**：正式贴花用 `#8E1117`（比旧程序的 `#B01B1B` 暗），确认地面上不抢角色。
4. **上 / 下瞄准**：枪挂在 `(4, 34)`、枪长 22 u，向上瞄准时枪管会穿过帽檐/脸部，向下会穿过大腿——这是固定挂点 + 长枪的几何结果（M6 的 PH 枪同样存在）。**→ M8 §0.4 已改为随仰角外移 + 上瞄排到躯干后，1809 px 穿插降到 0。**
5. **向左射击**：`fire_d4..d7` 是整体镜像帧，确认围巾、帽檐、大衣都在正确一侧，没有出现左右双层剪影。
6. **武器对位**：三把枪的握把是否正好落在双手之间（pivot 是 5.0 / 4.6 u）；霰弹枪最长 26 u，确认不挡住脸；燃烧瓶投掷物的大小。
7. **派系辨识**：`spy` vs `puppet`、`ijaspy` vs `ija` 在 25% 缩放下能否一眼区分（金领章是 ijaspy 唯一暖色点）；在 `#14100E` 与 `#256A67` 背景各截一张。
8. **脚底与翻转**：spy / ijaspy 的 idle/death 脚底是否贴 y=318，左行 `flipX` 后帽子与刀是否正常。

### 0.8 未达正式质量 / 仍保留占位

- **画风**：生成器是程序化矢量风（胶囊拼装 + 3 阶平涂 + 墨边），不是手绘线稿；轮廓、比例、动作节奏符合规范，但衣褶、表情、布料抖动达不到手绘 C 档上限。仍属"可上线的正式占位"。
- **上/下瞄准的枪管穿插**：见 §0.7 第 4 条，本轮不调挂点（会牵动全部帧的手部对位）。**→ M8 §0.4 已修。**
- **燃烧瓶没有手持状态**：`SimPlayer` 只有 `MolotovCd`，没有投掷前摇，所以 `weapon_molotov` 只用于**投掷中的瓶体**（`FxView`）与拾取物，不挂在手上。要手持得先给 sim 加 windup 状态（交互改动，未做）。
- **8 方向只有射击躯干**：idle / walk / run 仍是单一朝向 + `flipX`，没有拆 8 套移动帧。
- **P2 其余项未做**：9 套房间背景（P2-1）**→ M8 §0.2 已出 10 套**、掩体图集（P1-6）**→ M8 §0.3 已出四档四态**；狙击手 / 掷弹兵（P2-2）、标题 Logo（P2-3）、过场插画（P2-4）、奖励卡（P2-5）、雨雾预设（P2-6）、UI 皮肤（P1-8）仍未做。
- **Boss 倒地帧仍占左右留白**：96 u 平躺接近内容区宽度，只保证不越出画布、不穿地。

---

## 0E. M6 正式美术 P1（历史批次，已完成）

把第一批占位美术（`Assets/Resources/Art/PH/`）替换为正式资源，全部遵循 `art-spec.md` 的尺寸、色板、线宽与命名规则。**只新增 PNG 与两个工具脚本，没有改任何运行时代码**：`ArtLibrary` 的最终档路径（`Assets/Resources/Art/Char/char_{unit}_{action}_{nn}.png`）本来就在，丢文件进去即可加载，缺图自动回退 `PH_`，再退 `Procedural`。

### 0.1 交付物

| 内容 | 位置 | 数量 |
| --- | --- | --- |
| 正式角色帧 | `Assets/Resources/Art/Char/` | **145** 张 |
| 正式特效帧（128 px 单元） | `Assets/Resources/Art/VFX/` | **15** 张 |
| 特效图集页 2048×2048 + 切图清单 | `Assets/Resources/Art/VFX/vfx_atlas_00.png` / `.json` | 1 页 |
| 帧序预览（免开 Unity 直接看） | `Docs/ArtPreview/{player,boss,puppet,ija,dog}_frames.png` | 5 张 |
| 生成器（纯 Python，无 PIL/numpy） | `Tools/gen_final_art.py` | — |
| 规格校验器 | `Tools/verify_art_spec.py` | — |
| 完整工程包 | `M6RunAndGun.zip` | — |

### 0.2 生成方式

```bash
python3 Tools/gen_final_art.py            # 全部：角色 145 帧 + 特效 15 帧 + 图集
python3 Tools/gen_final_art.py player     # 只重出主角（player / boss / puppet / ija / dog）
python3 Tools/gen_final_art.py vfx        # 只重出特效与图集
python3 Tools/gen_final_art.py sheet player /tmp/player.png   # 出帧序预览拼图
python3 Tools/verify_art_spec.py          # 规格校验，0 problem 才通过
```

生成器自带扫描线光栅器（凸图元：胶囊 / 可旋转椭圆 / 多边形），流程是：

1. 每个部件先按 **2.4 u 外扩**刷一遍墨色 `#14100E`，再刷部件自身的 3 阶色 —— 并集的内侧墨边被颜色盖掉，只留闭合外轮廓；
2. 结构线 1.4 u / 细节线 0.9 u 用纯墨胶囊单独画在最上层；
3. 3 倍超采样后用 **硬边多数表决**降采样（不羽化、不做 alpha 混合），每个输出像素都保持色板原色；
4. 后处理：补掉单像素孔洞，并把剪影边界上非墨色的像素统一压成墨色，保证"描边闭合"这条硬约束；
5. 整体按 `k = (高 − 2×2.4u) / 高` 缩放，让"填充 + 墨边"正好等于规范里的 256 / 224 / 384 / 104 px，墨边底边正好落在 pivot 线上。

所有颜色都写成 `art-spec.md` §1 的 16 进制值，没有任何近似色或中间色。

### 0.3 替换清单

| 单位 | 帧数 | 画布 | Pivot | PPU | 帧表 |
| --- | --- | --- | --- | --- | --- |
| 主角 `player` | **51** | 320×320 | (0.5, **0.100**) | 4 | idle 8 / walk 8 / run 8 / fire 3 / reload 4 / crouch 2 / hurt 2 / death 8 / climb 4 / hang 2 / dash 2 |
| 伪军 `puppet` | 22 | 320×320 | (0.5, 0.100) | 4 | idle 4 / walk 6 / fire 3 / hurt 2 / death 5 / crouch 2 |
| 枪手 `ija` | 22 | 320×320 | (0.5, 0.100) | 4 | 同上（卡其军装 + 钢盔 + 步枪） |
| 屠夫 Boss `boss` | **30** | 448×448 | (0.5, **0.071**) | 4 | idle 6 / walk 6 / fire 4 / hurt 2 / death 8 / roar 4 |
| 猎犬 `dog` | 20 | 320×192 | (0.5, **0.167**) | 4 | idle 4 / run 8 / hurt 2 / death 4 / jump 2 |

帧名严格是 `char_{unit}_{action}_{nn}.png`，序号 00 起连续、无跳号，与 `ArtLibrary` 的 clip 表逐项对齐（`Tools/verify_art_spec.py` 会校验集合是否完全一致，多一张少一张都算失败）。

特效（`vfx_{类别}_{序号}.png`，128×128 / 32 u 单元）：

| 文件 | 内容 |
| --- | --- |
| `vfx_blood_flash_00` / `vfx_blood_splat_00` / `vfx_blood_pool_00` | 血液三阶段：白闪 → 落地贴花 → 血泊 |
| `vfx_muzzle_00..02` | 枪口火焰 3 帧（白心 + 灯光色尖角） |
| `vfx_spark_00..02` | 命中火花 3 帧 |
| `vfx_explosion_00..05` | 爆炸 6 帧（墨边 + 灯光核心 + 烟团） |

### 0.4 需求动作与帧表的对应

| 需求 | 落到哪几帧 | 说明 |
| --- | --- | --- |
| 待机 | `idle` 8 | 呼吸 1 u，围巾/头部独立摆动 |
| 跑 | `run` 8（另带 `walk` 8） | 前倾 9°，大衣后摆加大；`walk` 保留给旧调用 |
| 跳 / 落 | `climb` 4 / `hang` 2 | `PlayerView.PickAction` 在离地时按 `Vel.y` 正负二选一 |
| 冲刺 / 翻滚 | `dash` 2 | 引擎里 `Rolling` 与 `Dashing` 共用该 clip |
| 8 方向射击 | `fire` 3 + 武器挂件 | 躯干只有 3 帧后坐；8 个方向由武器挂件按 `Aim` 旋转实现（引擎现有做法），未拆 8 套躯干帧，见 §0.7 |
| 受击 | `hurt` 2 | 剪影保持，闪白由 `EnemyView/PlayerView` 用 `#FFF6DC` 着色，不烘进图里 |
| 死亡 | `death` 8 | 前 2 帧定性 + 6 帧倒地，倒地时脚底仍贴 pivot 线 |

### 0.5 验收结果

`python3 Tools/verify_art_spec.py` → **162 files checked, 0 problem(s)**（M6 批次当时的数量；M7 扩到 234），退出码 0。逐项覆盖：

- [x] 画布尺寸与 §3.1 一致（320×320 / 448×448 / 320×192 / 128×128）
- [x] 每帧 alpha 只有 0 / 255，无羽化；每个不透明像素都是色板原色（无近似色、无渐变）
- [x] 内容不越出四周 32 px 留白，墨边底边不越过 pivot 线（倒地帧贴地）
- [x] 剪影边界逐像素检查：全部是 `#14100E`，轮廓闭合
- [x] 四点极限位置的外轮廓宽度落在 2.4 u 档（4 px 线宽档位之外没有别的线宽）
- [x] 帧名公式、序号连续性、与 `ArtLibrary` clip 表集合完全一致（145/145）
- [x] 与 PH 同名同尺寸配对 145/145，可直接"覆盖 PNG"替换，不需要改导入设置
- [x] 渲染剪影高度：主角 63.8 u / 屠夫 95.0 u / 伪军 55.2 u / 枪手 58.2 u / 猎犬 25.0 u（规范 64 / 96 / 56 / 58 / 26 u，误差 ≤ 1 u）
- [x] 特效帧 128×128、血特效只用 `blood / blood_lt / blood_dk` 三阶、图集页 2048×2048 且清单坐标一致

### 0.6 需要在 Unity 编辑器里目视确认

脚本能验的只有几何与色板，以下必须在编辑器里看：

1. 进 Play，按 **F3** 循环画质到 `Final`，看 Console 的 `[M5] Art quality -> Final loaded: N missing: M`：`loaded` 应随镜头推进增长，`missing` 应为 0（若不为 0，说明 Resources 路径或文件名对不上）。
2. **脚底贴地**：站到平地，确认墨边底边正好压在 y=318 的地面线上，没有悬空或陷进地面（本批资源是按"含墨边 256 px"对齐的，若引擎侧再缩放会出现 1–2 px 偏差）。
3. **武器挂件对位**：主角是空手帧 + 独立武器 Sprite，确认 `hand_r` 处枪的位置落在双手之间，射击/装填帧不脱手（挂点是引擎固定 (4, 34)，本批所有帧的右手都按这个点摆位）。
4. **翻转**：向左跑时 `flipX` 后帽子、围巾、武器都正常，没有镜像文字类问题。
5. **25% 缩放眯眼测试**：主角 / 远程敌 / 近战敌 / 犬 / Boss 五类剪影能区分；在 `#14100E` 纯黑背景与 `#256A67` 天空背景下各截一张，轮廓都清楚。
6. **Boss 死亡**：屠夫平躺帧会用到左右留白（96 u 身高平躺几乎占满 384 px 内容区），确认在场地边缘/掩体旁不穿帮。
7. **排序**：角色与可破坏物交叠时，`orderInLayer = -round(y*10)` 下脚下优先的观感是否正常。

### 0.7 未完成与已知限制

按"时间只够一部分时优先主角和屠夫"的顺序，本批完成：主角 → 屠夫 → 三种敌人 → 特效出图。以下明确**未完成**（前四条已在 M7 处理，保留原文作为批次记录）：

- **特效未接运行时**：`BloodView` / `FxView` 仍走 `ArtDraw` 的程序化圆片与贴花，`Assets/Resources/Art/VFX/` 里的正式图已就绪但没有任何代码加载它们（接它要改 `BloodView`/`FxView` 的缩放与池化逻辑，与"尽量不改代码"冲突，留给下一批）。因此在 `Final` 档下，特效仍是程序化绘制，不是本批 PNG。**→ M7 §0.2 已接入。**
- **武器挂件未重制**：`weapon_mauser/mp18/arisa/knife` 仍是 `PH_` 占位（P1-4）。**→ M7 §0.3 已出 mauser/mp18/arisa/molotov 正式图；`knife` 仍为 PH（spy 的刀画在躯干帧里，不需要挂件）。**
- **P1 其余项未做**：3 套房间背景（P1-5）、掩体图集（P1-6）、UI 皮肤（P1-8）。**→ 仍未做。**
- **其它敌种未重制**：`spy` / `ijaspy` 仍用 `PH_`（第一关实际只用 puppet / ija / dog，不影响第一关观感）。**→ M7 §0.5 已出正式帧。**
- **8 方向射击**没有拆成 8 套躯干帧：`ArtLibrary` 的 clip 表是固定的 51 帧，拆方向必须扩表（代码改动），本批按"同名同帧数"约束保持 3 帧后坐。**→ M7 §0.4 已扩表为 75 帧（51 + 8×3）。**
- **倒地帧会占用左右留白**：96 u 的 Boss 平躺时长度约等于内容区宽度，横向 32 px 留白无法完全保住；已保证不越出画布、不穿地。
- 生成器是程序化矢量风（胶囊拼装 + 3 阶平涂 + 墨边），**不是手绘线稿**：轮廓、比例、动作节奏符合规范，但笔触细节（衣褶、面部表情、布料抖动）不如手绘细腻，属于"C 档可上线的正式占位"。

---

## 1. 快速开始

### 1.1 打开工程

1. 解压 `M11RunAndGun.zip`。
2. Unity Hub → Add → 选择解压后的 `M11RunAndGun` 文件夹，用 **2022.3.23f1** 打开（`ProjectSettings/ProjectVersion.txt`）。
3. 等首次导入结束：
   - M10 会自动尝试创建并启用 URP 2D 管线（`Assets/Settings/URP2D/URP_2D_Asset.asset` + `URP_2D_Renderer.asset`），Console 出现 `[M10] URP 2D pipeline ready`。失败只 `LogWarning`，工程仍可用内置管线，手动步骤见 §0.4。
   - 若当前是空场景，Editor 脚本会自动生成 `Assets/Scenes/M5_Boot.unity` 并加入 Build Settings；没有自动生成就点 `M5 > Setup Project (scene + build settings)` 或 `M5 > Open Boot Scene`。
4. 打开 `M5_Boot`，按 Play，出现 `SHANGHAI NOIR` 主菜单后：`↑/↓` 选择 + `Enter` 确认，或直接按 `1` / `2` / `3`，也可用鼠标点按钮。第 4 项 `SETTINGS` 打开音量 / 显示 / 键位页（暂停菜单里也有同一入口）。
5. 出包：先 `M10 > Validate Build Settings`，Console 应为 `result: OK`；再 `M10 > Build Windows x64`，产物在 `Builds/Windows/M10RunAndGun.exe`（需要 Windows Build Support 模块）。

`M5Bootstrap` 提供兜底：任意场景按 Play 时，如果场景里没有 `GameRoot`，会自动创建一个再运行。

> 如果本地还留着 M4 时期的 `M4_Boot` 场景，可以直接删除，Build Settings 里也无需保留；M10 只使用 `M5_Boot`。

### 1.2 一键验证（不打开 Unity）

M11 的交付校验全部是仓库内的 Python 脚本，不依赖 Unity，也不改工程：

```bash
python3 Tools/verify_art_spec.py    # 角色 / 特效 / 武器 / 背景 / 掩体 / UI / 过场：349 个文件
python3 Tools/verify_ui_layout.py   # HUD 安全区、重叠、闷键区、9 u 字号下限
python3 Tools/verify_cs.py          # C# 括号、#if、Type.Member、UI/story 字面量、字体（51 文件）
```

- 沙箱里没有 Unity / dotnet / mono，**`verify_cs.py` 不是 Roslyn 编译**；本批另外用 tree-sitter C# 语法树把 51 个文件解析了一遍（0 error），仍然只是语法级。
- URP 管线创建、BGM 试听、Windows 构建只能在 Unity 编辑器里确认，清单见 §0.7。

历史说明：M1-M5 曾用 .NET 8 + Unity API 桩做无头断言（125 条）与三关波次探针，桩和测试工程不在交付包内；M10 / M11 没有改动玩法数值与碰撞，因此沿用其结果。

---

## 2. 操作

暂停菜单 / 设置页里的绑定列表就是当前生效的键位；下表是**默认值**。绑定存档键为 `M5.binds.keyboard` / `M5.binds.gamepad`，音量与显示存档键为 `M10.audio.*` / `M10.display.*`。

### P1：键鼠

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
| 菜单确认 / 打开设置 | `Enter` / `Space` / 手柄 A |
| 菜单返回 / 关闭设置 | `Esc` / 手柄 B |
| 设置页选行 / 调整 | `↑/↓` 选行，`←/→` 或 `A/D` 调整（音量 5% / 次） |

### P2：手柄 / 键盘方向键

按 `F2` 或用任意手柄按 `Start` / `A` 加入。第三关同样可以在开局或中途加入。

| 动作 | 手柄默认 | 键盘兜底 |
| --- | --- | --- |
| 移动 | 左摇杆 X | `←` / `→` |
| 瞄准 | 右摇杆 | `↑` / `↓` + 左右 |
| 射击 | RT | `Enter` / 小键盘 `Enter` |
| 跳跃 | A（South） | `Right Shift` |
| 冲刺 | B（East） | `Right Ctrl` |
| 翻滚 | X（West） | `/` |
| 燃烧瓶 | Y（North） | 小键盘 `.` |
| 换枪 | — | 小键盘 `1` / `2` / `3` |
| 装填 | 十字键下 | 小键盘 `0` |
| 上一把 / 下一把 | LB / RB | — |
| 暂停 | Start | `Esc` |

调试键（不参与重绑）：`F1` 帮助、`F2` 加入、`F3` 切换美术精度（Auto/1x/2x）、`F4` 自伤测试受击放射线。

---

## 3. M5 新增内容

### 3.1 第三关：百乐门与 No.76 约 5200 u

| 区域 | x 范围 | 内容 |
| --- | --- | --- |
| PARAMOUNT 入口与舞厅 | 0–1800 | 门廊雨棚、售票亭、吧台、舞池、拱窗、吊灯、包厢、舞台幕布；5 层平台、4 个实体家具/立柱 |
| BACKSTAGE 后台与化妆间 | 1800–3400 | 砖砌走廊、化妆间门与灯泡镜、服装架、道具箱、猫道与后楼梯；9 层平台、4 个实体柜体 |
| HQ No.76 顶层 | 3400–5200 | 接待台、办公室、保险柜、会议桌、顶层竞技场；6 层平台、4 个实体家具、竞技场闸门（4580） |

- 检查点：`60 / 720 / 1420 / 1900 / 2400 / 2900 / 3450 / 4000 / 4620`；复活点 = 检查点 + 34 u（P1），P2 再 +34。
- 闸门在 `x = 4580`，检查点 `4620`、复活点 `4620 / 4654` 都在门内，Boss 触发点 `4700`，Boss 生成点 `5060`。
- 沿用 M1 的 640×360 画布、1 u = 1 像素、64 u 角色比例与同一套色板。
- 可破坏物 **33 个**：12 木箱 / 8 金属柜 / 5 砖石墩 / 8 油桶；四档 HP、掉落表、连锁爆炸规则与第一、二关一致。

### 3.2 三张新占位背景

`ArtDraw.ZoneBack` 新增三个区域，仍以 1 px = 1 u 直接画在玩法层，不参与视差：

- `Paramount`（1800 宽）：左侧黑色门廊 + 黄铜雨棚灯泡 + 绯红竖招 + 红毯，右侧舞池墙面：拱形夜景窗、黄铜吊灯、绯红包厢、金色舞台幕帘。
- `Backstage`（1600 宽）：砖墙勾缝、顶部双排管线、星星门牌的化妆间、灯泡镜框、服装架、旧海报、壁灯。
- `HqTop`（1800 宽）：深色木护墙板、夜景窗与城市剪影、红针地图板、No.76 绯红金印、电台桌与黄铜吊灯。

调色板只使用 `ArtSpec` 中已有颜色，没有新增外部贴图。

### 3.3 敌人组合升级与重装枪手

第三关共 **20 波**（第一关 19 波、第二关 18 波），触发点按区域推进；波次仍要求“上一波清空 + 队伍到达触发 x”。

- 百乐门：门廊近战开场，雨棚/包厢/舞台上的枪手分层压制，舞池首次出现重装枪手。
- 后台：猫道交叉火力 + 化妆间刀手，`PROP STORE` 与 `BACK STAIRS` 各出 1 名重装。
- No.76：办公室重装 + 精英 + 顶层双枪手，`TOP FLOOR GUARD` 与 `FINAL WATCH` 是关底前的最后压力。
- **重装枪手**（`EnemyKind.HeavyGunner`，占位美术沿用 `ija` 帧 + 铁灰胸甲 / 黄铜弹链）：
  - HP 300（普通枪手 100、精英 170），移速 44，体型 30×58；
  - 保持 150–320 u，0.5 s 瞄准后打出 **5 发连射**（每发 8 伤害，320 u/s，0.13 s 间隔，交替上下偏角）；
  - 0.45 s 恢复 + 2.4 s 冷却；
  - **正面装甲**：从正面命中只吃 55 % 伤害，绕后/侧翼命中吃满伤害。
- 第三关共 9 名重装（百乐门 2、后台 3、No.76 4），Boss 一阶段入场另带 2 名重装守卫，两次阶段切换再召唤 3 名重装。

### 3.4 关底最终 Boss：THE OVERSEER（三阶段）

| 项目 | 数值 |
| --- | --- |
| HP | 3200（单人基准，按人数 ×(1 + 0.35×(n−1))） |
| 移动 / 滑步 | 58 / 560 u/s（滑步 0.34 s，仅保距，不造成接触伤害） |
| 点射 | 一阶段 5 发 / 二阶段 7 发 / 三阶段 9 发；每发 8 / 9 / 10 伤害，420 u/s，间隔 0.12 / 0.10 / 0.085 s |
| 扇形弹幕（二阶段起） | 5 发（三阶段 7 发），±34°（三阶段 ±46°），每发 7 伤害，360 u/s |
| 近身推击 | 距离 < 96 u 时 0.32 s 前摇，14 伤害 |
| 核心弱点 | 每次点射/弹幕结束 **开启核心** 1.4 / 1.15 / 0.9 s；开启时承伤 **×2.5**，关闭时 **×0.7** |
| 阶段 | HP ≤ 62 % 进二阶段：召唤 2 名重装 + 1 只猎犬，核心开启 1.8 s；HP ≤ 30 % 进三阶段：召唤 1 名重装 + 2 只猎犬，核心开启 1.6 s |
| 外观 | 复用 Boss 占位帧，叠加暖黄铜 tint、双手汤普森短枪、胸口金色核心（开启时脉冲放大） |

与屠夫、码头主的区别：没有劈砍、没有踏地冲击波、没有冲撞，改为滑步保持 190–330 u 的射击走廊；弱点不在背后，而是周期性开启的胸口核心；阶段变化靠召唤与提速，而不是新增近战招式。Boss 入场另有 2 名重装守卫，而不是普通杂兵。

### 3.5 结局、字幕与战役流转

**流程**：启动菜单 → 第一关 → 屠夫死亡 → 结算 → 第二关 → 码头主死亡 → 结算 → 第三关 → 监守者死亡 → 结局结算 → 滚动字幕 → 回主菜单。

- Boss 死亡后 1.4 s 进入结算（先让倒地反馈播完），期间模拟冻结、只保留渲染。
- 结算界面显示：**TIME** / **KILLS** / **ACCURACY** / **CO-OP**（`SOLO RUN` 或双人 + 各自死亡数 + P2 是否在场）/ `SHOTS` 与 `HITS`。
- 第三关结算标题为 `MISSION COMPLETE`，按钮为 `ROLL CREDITS`；确认后进入字幕页，Boss 场地保持冻结作为背景。
- 字幕页滚动显示 CAST / STAGES / `ALL THREE STAGES UNLOCKED` / `BEST TIMES SAVED`，`Enter` / `Space` / 手柄 A 返回主菜单（进入 0.8 s 后才接受输入，避免连打误触）。
- **存档**（`ProgressStore`，PlayerPrefs）：
  - `M5.progress.level2` / `M5.progress.level3`：关卡解锁；
  - `M5.progress.bestTime1` / `bestTime2` / `bestTime3`：三关最快通关时间，只在更快时覆盖；
  - `M5.progress.ending`：结局已看，主菜单显示 `CAMPAIGN COMPLETE - ALL STAGES OPEN`；
  - 到达关卡即解锁该关（中途退出也保留）；第三关结算时调用 `CompleteCampaign()` 一次性解锁三关。
- **主菜单**：三行关卡按钮，未解锁显示 `LOCKED - CLEAR STAGE n-1` 且不可点；副标题行显示三关最快时间；`1` / `2` / `3` 可任选，`Enter` 默认第一关。

### 3.6 第三关沿用的系统

| 系统 | 第三关状态 |
| --- | --- |
| 本地双人 / 倒下 / 救援 / 出血倒计时 | 可用，跨关保留人数；P2 中途仍可按 `F2` / 手柄加入 |
| 检查点 / 复活 / 补弹 | 9 个检查点，竞技场内复活点 4620 / 4654 |
| 暂停 / 键位重绑 / `RESET BINDS` | 可用，`Esc` / Start 暂停，绑定写入 `M5.binds.*` |
| 可破坏物四档 / 连锁爆炸 / 掉落 | 可用，33 个可破坏物、四档掉落表一致 |
| 弹药 / 燃烧瓶拾取 | 可用，HUD 提示与上限规则不变 |
| 程序化音效 / 粒子 / 血迹 / 受击放射线 | 可用，Boss 战仍有 1.1× 镜头拉远 |
| Boss 场地闸门 | 可用，4580 落下、Boss 死亡后升起 |

---

## 4. 关卡与节奏（数值）

| 节奏 | 第一关 | 第二关 | 第三关 |
| --- | --- | --- | --- |
| 开场 | 0–1300 ALLEY | 0–1700 DOCKS | 0–1800 PARAMOUNT |
| 中段 | 1300–2700 STREET | 1700–3600 WAREHOUSE | 1800–3400 BACKSTAGE |
| 后段 | 2700–3900 BAR | 3600–5000 LOADING | 3400–5200 HQ |
| 终段 | 3900–5100 PLAZA | 并入 LOADING 竞技场 | 并入 HQ 顶层竞技场 |

- 波次：第一关 19 波 + 屠夫；第二关 18 波 + 码头主；第三关 20 波 + 监守者。
- 检查点：第一关 `70 / 1330 / 2740 / 3940 / 4210 / 4364`；第二关 `60 / 780 / 1720 / 2620 / 3560 / 4020 / 4460`；第三关 `60 / 720 / 1420 / 1900 / 2400 / 2900 / 3450 / 4000 / 4620`。
- 武器：手枪 18 伤害 / 0.26 s；Thompson 10 / 0.085 s；霰弹 6×10 / 0.78 s；燃烧瓶 165 / 6 s，最多 4 瓶。
- 玩家 HP 100，冲刺/受击/翻滚沿用 M2 帧数据。

---

## 5. 验收清单

### 5.1 自动校验（已完成）

- [x] `ENABLE_INPUT_SYSTEM`：0 error / 0 warning（含 Editor 脚本）
- [x] `ENABLE_LEGACY_INPUT_MANAGER`：0 error / 0 warning
- [x] 无输入宏：0 error / 0 warning
- [x] 125 条无头断言全部通过
- [x] 第三关构建：33 个可破坏物、四档齐全、9 检查点、闸门与三张背景创建成功
- [x] 第三关布局：可破坏物与地面、舞台、立柱、柜体无穿插，道具之间不重叠
- [x] 三关波次生成点均不落在实体几何内（本次修正了 M4 第二关 10 处生成点落在集装箱/货架/拖车内的问题）
- [x] 第三关波次：20 波全部消费后 Boss 生成，入场带 2 名重装守卫
- [x] 监守者：3200 HP、62 % / 30 % 两次阶段切换、两次召唤、核心 ×2.5 / 关闭 ×0.7、死亡开门
- [x] 重装枪手：HP 300、五连发、正面 55 % / 侧后 100 % 伤害
- [x] 第三关爆炸物连锁：4970 / 5002 相邻油桶连锁爆炸
- [x] 第三关掉落拾取、双人倒下/救援、检查点推进
- [x] 暂停：`SetPaused` 冻结模拟；M10 起 BGM 用 0.30 s duck，不再停 `AudioListener`
- [x] 战役流转：菜单 → 第一关 → 第二关 → 第三关 → 结算 → 字幕 → 菜单；三关解锁与最快时间逐段校验
- [x] 第一/二关回归：19 / 35 个可破坏物、19 / 18 波、2000 / 2400 HP Boss、4320 / 4410 闸门

### 5.2 需要在 Unity 编辑器里目视确认

自动校验只能证明编译与逻辑，下面这些必须打开 `M5_Boot` 按 Play 逐项看：

- [ ] **启动菜单**：三行关卡按钮排版正常；未解锁显示 `LOCKED` 且点击无反应；三关最快时间行不重叠；`1` / `2` / `3` 能分别开局
- [ ] **第三关三段背景**：百乐门雨棚/舞池吊灯、后台砖墙/灯泡镜/猫道、No.76 木墙/夜景窗/No.76 金印，三段切换处不出现空白或颜色跳变
- [ ] **比例与色板**：舞台、吧台、化妆台、保险柜与角色 64 u 比例一致；新背景只用既有色板
- [ ] **可破坏物布局**：33 个木箱/金属柜/砖石墩/油桶不与家具、立柱、楼梯穿插
- [ ] **平台连通性**：雨棚、舞池包厢、后台猫道、后楼梯、顶层夹层都能通过二段跳到达；没有卡死点
- [ ] **重装枪手**：铁灰胸甲 + 黄铜弹链可辨认；0.5 s 前摇后五连发；正面打不动、绕后有明显增伤反馈
- [ ] **监守者外观**：暖黄铜 Boss + 双枪；胸口核心在 `CORE OPEN` 时脉冲发亮、关闭时变铁灰
- [ ] **监守者行为**：保持距离、点射、二阶段扇形弹幕、近身推击；没有沿用屠夫劈砍或码头主踏地/冲撞
- [ ] **监守者阶段**：62 % 召唤 2 重装 + 1 猎犬、30 % 召唤 1 重装 + 2 猎犬；阶段提示与血条不重叠
- [ ] **核心窗口**：HUD `CORE OPEN / CORE SHUT` 与实际承伤倍率一致；核心开启时能明显加快掉血
- [ ] **结局结算**：`MISSION COMPLETE` 面板排版正常，1.4 s 内不可误触；`ROLL CREDITS` 进入字幕
- [ ] **字幕页**：滚动不压住标题与底部提示；0.8 s 后可确认；返回菜单后进度保留
- [ ] **自动存档**：通关第三关后退出 Play 再进入，三关均可选、三个最快时间仍在
- [ ] **第三关双人**：P2 按 `F2`/手柄加入；倒下、救援、检查点复活正常
- [ ] **第三关暂停/重绑**：Esc 冻结敌人/子弹/Boss；改键后第三关生效；`RESET BINDS` 恢复
- [ ] **第三关掉落/爆炸**：打碎木箱/金属柜出现弹药或燃烧瓶；4660/4692、4970/5002 等油桶可连锁
- [ ] **第三关闸门**：清完 `FINAL WATCH` 后越过 4580，铁栅落下并显示 `ARENA SEALED - DEFEAT THE OVERSEER`；Boss 死后升起
- [ ] **HUD**：`STAGE 3  PARAMOUNT/BACKSTAGE/HQ`、Boss 名 `THE OVERSEER`、阶段/核心提示不与血条重叠
- [ ] **镜头**：Boss 战拉远 1.1×，拉远时左右不露出关卡外
- [ ] **性能**：第三关 33 个可破坏物 + 二十波混编 + 三阶段召唤 + 双人时 1080p 帧率稳定

### 5.3 M10 自动校验（离线，已完成）

- [x] `python3 Tools/verify_cs.py` → 50 个 `.cs`、91 个类型、0 problem（括号 / `#if` / `Type.Member` / `ui_*` 字面量）
- [x] tree-sitter C# 语法树解析 50 个文件 → 0 syntax error（沙箱无 Roslyn / Unity）
- [x] `python3 Tools/verify_ui_layout.py` → 安全边、重叠、闷键区、9 u 下限通过
- [x] `python3 Tools/verify_art_spec.py` → 346 个文件 0 problem（M10 未新增美术）
- [x] `git diff` 确认 `Assets/Scripts/Core/`、`LevelOne/Two/Three.cs`、`LevelBuild.cs` 未改，玩法与碰撞零改动
- [x] 新增代码的 `Type.Member` 交叉引用全部命中（`GameSettings.*` / `MusicTrack.*` / `M10BuildWindows` 调 `M5ProjectSetup.EnsureBootScene`）
- [ ] BGM 试听、设置页版式、URP 画面、Windows 出包 → 必须在 Unity 编辑器里做，见 §0.7

---

## 6. 已知限制

1. **重绑菜单是鼠标驱动的**：手柄可以暂停/继续，但页签和绑定行需要用鼠标点；没有做手柄焦点导航。**→ M10 设置页支持 ↑/↓ 选行 + Enter 选中，但页签切换与阀门仍以鼠标为主。**
2. **P2 方向键兜底不可重绑**：P2 键盘方案固定为方向键；可重绑的是 P1 键鼠和手柄。
3. **多手柄共用一套绑定**：`GamepadMap` 不按设备隔离，两个手柄都会驱动 P2。
4. **暂停只冻结模拟**：闸门升降、掉落物浮动、火焰闪烁仍使用渲染时间；敌人/子弹/伤害/计时完全冻结。
5. **结算与字幕同样只冻结模拟**：背景粒子、闸门等表现仍可能继续动。
6. **存档只保存进度**：解锁、三关最快时间与结局标记；不保存关内检查点、玩家血量或武器状态，退出 Play 后重来。
7. **没有从 M4 存档键迁移**：M4 的 `M4.progress.*` / `M4.binds.*` 不会自动带到 `M5.*`，需要重新通关解锁或重新绑定。
8. **音效是单声道 2D 占位**：没有 3D 衰减；M10 增加了 Master × SFX 总线，同时爆炸很多时仍只做 12 路复用。
9. **粒子上限 240、音效事件上限 64/帧**：极端连锁会丢弃多余粒子/音效，这是有意的性能保护。
10. **可破坏物上的贴花会悬空**：箱子被打碎后，原本落在箱顶的血迹不会跟随消失。
11. **Boss 拉远破坏严格像素对齐**：198/180 不是整数倍，Boss 战期间像素会有轻微缩放。
12. **没有 Unity PlayMode 自动化测试**：本次校验是 .NET 桩编译 + 无头逻辑测试 + 三关探针；渲染、IMGUI、真实 Input System 重绑、音频仍需编辑器目视/手听。
13. **Boss 场地闸门是单面封锁**：闸门关闭后玩家和敌人都不能通过；没有破门/钥匙路线。
14. **没有本地化**：HUD、暂停菜单、结算、字幕均为英文占位。
15. **第三关背景是运行时绘制的单张大贴图**：Paramount 1800×360、HqTop 1800×360、Backstage 1600×360，低端机上会增加一次性创建开销；仍在 Unity 常规纹理预算内。
16. **字幕不做逐行淡入**：整段按固定速度滚动，只在进入 0.8 s 后开放确认；没有逐字动画。

---

## 7. 工程结构（M11 变更）

```text
Assets/
  Editor/
    ArtImportRules.cs           # 首次导入把 Resources/Art 设为 Sprite、PPU 4、pivot
    M5ProjectSetup.cs           # 生成 M5_Boot、加入 Build Settings；M10 增 EnsureBootScene()
    M10UrpSetup.cs              # M10：首次打开创建 / 切换 URP 2D，含 Report 与回退菜单
    M10BuildWindows.cs          # M10：Windows x64 构建 + Player Settings / 场景列表校验
  Scripts/
    Core/
      EncounterDirector.cs      # M5：三关独立波次表 + 各自 Boss 触发点；修正第二关 10 处生成点
      SimEnemy.cs               # M5：HeavyGunner（正面装甲五连发）、Boss3 三阶段 / 核心 / 滑步
      SimWorld.cs               # M5：Boss3 阶段阈值、召唤、核心受击倍率、重装守卫
      SimConst.cs               # M5：HeavySize
      SimProp.cs                # M3：PropTier / PropShape，四档 HP、引信、闪烁
      SimPickup.cs              # M3：地面掉落物（弹药/燃烧瓶）
      SimEvents.cs              # M3：SfxId / ParticleKind / 事件结构
      SimPlayer.cs              # M3：GiveAmmo / GiveMolotov / 携带上限
      BloodSim.cs               # M3：贴花/血泊/火区按平台高度落地
      CollisionWorld.cs         # M3：SurfaceTopBelow 向下查询
    Game/
      MusicPlayer.cs            # M10：菜单 + 三关四段循环 BGM，程序化合成、无缝折叠、淡入淡出
      AudioDirector.cs          # M10：Master × Music / Master × SFX 总线，暂停 duck
      GameSettings.cs           # M10：音量 / 全屏 / 分辨率，PlayerPrefs 持久化
      SettingsPanel.cs          # M10：AUDIO / DISPLAY / KEYS；M11 接 GGC Press 字体
      Hud.cs                    # M9 皮肤；M11 任务卡 / 结局字幕重排 + 字体
      LevelOne.cs               # M4：第一关，19 个可破坏物、闸门 4320
      LevelTwo.cs               # M4：第二关 5000 u，35 个可破坏物、闸门 4410
      LevelThree.cs             # M5：第三关 5200 u，33 个可破坏物、闸门 4580
      LevelBuild.cs             # M5：三关共用的几何/道具/检查点/背景构建 + Stone 立柱
      ProgressStore.cs          # M5：三关解锁、三关最快时间、结局标记
      GameRoot.cs               # M5 状态机；M10 接 BGM 切换、设置页、暂停联动
      M5Bootstrap.cs            # M5：任意场景兜底启动
      ArenaGateView.cs          # M3：铁栅落下/升起 + 关闭时碰撞
      PickupView.cs             # M3：弹药箱/燃烧瓶 + 呼吸灯
      ParticleFx.cs             # M3：池化占位粒子
      SfxPlayer.cs              # M3：程序化合成 19 个音效；M10 加 SetBusVolume / StopAll
      InputBindings.cs          # M5：M5.binds.* 绑定存档
      PauseMenu.cs              # M3 暂停；M10 改为 RESUME / RESTART / QUIT / SETTINGS
      InputRouter.cs            # M5：确认键 / 1-3 选关键；M10 加 ValueAxisPressed
      HurtRaysView.cs           # M3：锥形收细动态 Mesh；M10 加 URP shader 兜底
      CameraRig.cs              # M4：关卡切换后重新夹取相机范围
      EnemyView.cs              # M5：重装胸甲/弹链、监守者胸口核心
      ParallaxCity.cs           # M2：五层视差 + 雨
      PlayerView.cs             # M11 副手燃烧瓶 + 0.10 s 投掷前摇（仅表现）
      FxView.cs                 # M11 前 0.10 s 隐藏飞行瓶，接住手持瓶
      PropView.cs / BloodView.cs / SpriteFactory.cs
    Art/
      ArtDraw.cs                # M5：Paramount / Backstage / HqTop 三张背景
      ArtLibrary.cs / ArtSpec.cs
      UiFont.cs                 # M11：GGC Press 加载 + F3 Procedural / 缺字库回退
Tools/
  gen_placeholder_art.py        # 占位美术生成脚本（可选，工程本身不依赖）
  gen_final_art.py              # M7：正式美术生成器（角色 213 帧 + 武器 4 张 + 特效 15 帧 + 图集）
  verify_art_spec.py            # M6/M11：资源规格校验（尺寸/pivot/色板/描边/帧序 + 3 张过场）
  verify_ui_layout.py           # M9/M11：HUD 安全区 / 重叠 / 闷键区 / 9 u 下限 / 插画主体区
  verify_cs.py                  # M9：C# 括号 / #if / Type.Member / UI + story 字面量 / 字体存在
  gen_m11_story_art.py          # M11：三张 640x360 月份牌过场插画
  gen_m11_font.py               # M11：5x7 骨架 -> GGC Press TTF（需 fonttools）
  preview_layout.py             # 关卡布局预览脚本
```

---

## 8. 交付与提交

- 分支：`feature/m11-cutscenes`
- 基线：`origin/feature/m10-audio-settings` @ `ed55c5a`（`main` @ `24f7cc5` 不含 `ed55c5a`，按规则从 M10 分支新建）
- 交付物：
  - `M11RunAndGun.zip`（完整工程，含 M9 + M10 + M11；不含 `Library/`、`Temp/`、`obj/`、`Builds/`）
  - 本 README
  - 新增：3 张 640×360 过场插画、1 套 GGC Press TTF、运行时代码 `UiFont.cs`、生成器 `gen_m11_story_art.py` / `gen_m11_font.py`
  - 改动：`UiSkin` / `Hud` / `PauseMenu` / `SettingsPanel` / `PlayerView` / `FxView` / `SimPlayer`（仅表现字段）
  - 玩法数值、波次、Boss 阈值、碰撞体一律未改
- 验收：`python3 Tools/verify_cs.py` → `51 files, 0 problem(s)`；tree-sitter C# 语法树 51 文件 0 error；`verify_ui_layout.py` / `verify_art_spec.py` 通过。**不是 Roslyn / Unity 编译**，真编译与目视确认见 §0.7。
- 推送：结果见本次任务最终报告；若远端拒绝，会附上 `git push` 的原始错误，不反复重试。
