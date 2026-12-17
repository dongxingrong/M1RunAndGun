# M13 Review — 录屏逐帧复核与打磨

来源录屏：`Screen Recording 2026-12-18 at 07.35.52.mov`
分支：`feature/m13-polish`（基于 `ed0f222`）

## 0. 取证方法与时间轴

```
ffprobe -show_entries stream=codec_name,width,height,r_frame_rate,nb_frames,format=duration
  -> h264, 1292x812, 60/1, 2933 帧, 48.98 s

ffmpeg -vf "fps=1,scale=640:402,tile=3x3"           # 全片 49 帧, 6 张对照表
ffmpeg -vf "fps=8,scale=640:402,tile=4x4"           # 23.5-28.5 s 死亡段
ffmpeg -vf "fps=4,crop=300:120:300:110,tile=4x5"    # HUD 血量/重生文字局部
ffmpeg -vf "crop=...:...,scale=3x"                  # HUD / 角色 / 面板 1:1 放大判读
```

时间轴（后续条目都引用这里的时间点）：

| 时间 | 内容 |
| --- | --- |
| 00:00–00:17.9 | 关卡 1 ALLEY，玩家在门口原地开火，HP 从 100 持续下滑（每击约 10 点） |
| 00:18.0–00:25.3 | 暂停菜单（PAUSED 面板） |
| 00:25.4 | 恢复，HP 10/100 |
| 00:26.8 | 死亡，全屏受击红射线 |
| 00:27.0–00:28.9 | `0/100 HP` + `RESPAWN`，随后切到 macOS 桌面 |

取证限制（影响结论范围，先说明）：

* 这 28 秒里玩家**没有任何移动/跳跃/冲刺输入**，摄像机与角色基本静止，因此「移动、跳跃、瞄准手感、镜头跟随、切枪节奏」缺少可判读证据；下文只对能看到的项下结论，其余标为未取证。
* 录屏在首次死亡后约 1.5 s 结束，**没有覆盖重生之后**的画面，因此本轮不判定「死亡—重生循环」，只在 §5 给出排查入口。
* 未发现洋红/白块/空精灵等资源缺失现象。

## 1. 硬 bug（按影响排序）

| # | 时间点 | 问题 | 证据帧 | 处理 |
| --- | --- | --- | --- | --- |
| H1 | 00:08.0 / 00:10.0 / 00:16.0（全程） | HUD 弹药簇三个元素互相压字：`1/150` 的后两位被燃烧瓶图标盖住，`×2` 叠在数字上；换弹时更明显，`RELOAD` + `×2` 糊成 `RELOTD X2` | `t8.jpg`（80/100 HP, `1/150`+图标+`×2` 三点重叠）、`t10.jpg`（`RELOAD` 与 `×2` 重叠） | **已修**（§4 F1） |
| H2 | 00:27.0 | 死亡态 `RESPAWN` 被画进 HP 条矩形内（高 11 u 的条里塞 9 u 字），文字与条框线相交，读作一条被划掉的状态 | `p27.jpg`、`hp2.jpg` 第 15–17 格 | **已修**（§4 F2） |
| H3 | 00:21.0 | 双人已关闭（`SimConst.CoopEnabled = false`），暂停面板底部仍显示 `F2 JOIN` | `crop_pause.jpg`（暂停面板页脚 `F3 ART QUALITY  F1 HELP+PERF  F2 JOIN`） | **已修**（§4 F3），未动开关本身 |
| H4 | 00:06.0 / 00:16.0 | 敌人与玩家身体重叠：敌人枪管从玩家胸口穿出，且敌人正好站在血泊里，**攻击者被玩家精灵 + 血污一起遮住**——观感上就是「站着不动莫名掉血」 | `t6.jpg`（两人并排重合）、`t16.jpg`（枪管穿过身体，脚下整片血色） | 只列观察：属于玩家/敌人无软分离，涉及已修的碰撞层，按约定不动 |
| H5 | 00:08.0–00:28.0 | 敌人血条画在**玩家头顶**（敌人站在玩家正后方），与玩家自己的面板无关，容易误读成玩家的血 | `t8.jpg`（血条 y 在玩家帽子上方） | 只列方案（§5 P3） |
| H6 | 00:00–00:28.9 | 系统鼠标指针停在画面正中充当准星，没有游戏内准星 | `t2/t8/t16.jpg` 正中白色箭头 | 只列方案（§5 P1）：换 in-game crosshair 要动输入/UI 层，本轮不做 |

## 2. 手感

| # | 时间点 | 问题 | 证据帧 | 处理 |
| --- | --- | --- | --- | --- |
| F1 | 00:02–00:12（持续开火） | 开火没有任何枪口闪光；命中曳光只有 1.2 u 宽、0.07 s 生命，1x 下几乎看不见，弹药数在掉但「子弹在哪」读不出来 | `shot/fire.jpg`（16 帧连拍，枪口无闪光）、`t8.jpg` | **已修**（§4 F4/F5） |
| F2 | 00:26.8 | 受击红射线 16 条、内 95 u 外 340 u、根 alpha 0.85：一次受击就铺满全屏并把战场盖红，连续受击时叠成 0.6 s | `dense/d_02.jpg` 第 13–16 格、`p27.jpg` | **已修**（§4 F6） |
| F3 | 00:00–00:17.9 | 站桩时玩家精灵在 48 帧（2.4 s）内完全静止，没有 idle 呼吸；开火也没有后坐位移 | `shot/player.jpg`（48 帧全同） | 观察：需要新美术帧，属风格工作量，不做 |
| F4 | 00:03–00:26 | 受击只有全屏径向红射线，**没有方向信息**，玩家无法判断伤害来自左侧近战还是远处枪手 | `hp2.jpg`、`t16.jpg` | 方案 §5 P2 |
| F5 | 全程 | 换弹/切枪节奏本身没有异常（`RELOAD` 期间武器名保留、弹药位切文案），唯一问题是文字重叠，已随 H1 处理 | `t10.jpg` | 随 H1 |
| F6 | — | 击杀顿帧（`FxConst.KillHitStop = 0.06 s`）本段未触发（全程没有击杀），无法判读 | — | 未取证 |

## 3. 可读性

| # | 时间点 | 问题 | 证据帧 | 处理 |
| --- | --- | --- | --- | --- |
| R1 | 00:02–00:17 | 血迹贴花 24–40 u、血泊 30–60 u，而玩家身高只有 56 u；几次命中就在门口堆出一整片红块，敌人半个身子陷在血里 | `t6.jpg`、`t16.jpg` | **已修**（§4 F7） |
| R2 | 全程 | 雨丝又长又亮（接近白），在砖墙上高频覆盖，和曳光、敌方子弹同为「亮细线」，互相抢读 | `t8.jpg`、`t16.jpg` | 只列方案（§5 P4），属美术风格 |
| R3 | 00:00–00:28 | 玩家与敌人剪影、明度太接近（都是深色大衣 + 帽子），并排时第一眼分不出哪个是自己 | `t6.jpg` | 方案 §5 P5（不做风格重做） |
| R4 | 00:06 / 00:08 | 顶部中央一条**无框、无标签**的青色条浮在天上，紧贴 STAGE 面板左缘，容易被当成 UI 残块 | `crop_teal.jpg`、`t8.jpg` | 观察：代码里没有对应 UI 绘制，疑似场景霓虹美术，无法确认，不动 |
| R5 | 全程 | HUD 信息密度：244×64 的面板里塞了血条、3 个武器芯片、弹药、燃烧瓶四组信息，这是 H1 的根因 | `crop_hud8.jpg` | 随 H1 重排后留出 12 u 间距 |

## 4. 修复明细（文件:行 + 验证）

### F1 弹药 / 燃烧瓶 / 换弹文字重排
`Assets/Scripts/Game/Hud.cs:463-495`

* 原来弹药文字是 `LabelCenter(U(Safe+150, top+43, 84, 15))`（162–246 u），燃烧瓶图标在 208–220、`×2` 在 222–252，三者完全重叠。
* 改为：弹药/`RELOAD`/`RESPAWN` 统一右对齐到 `U(Safe+140, top+43, 44, 15)`（右边界 196 u），图标仍是 208–220，`×2` 收到 `U(Safe+210, top+42, 26, 16)`（222–248，正好贴住面板 8 u 内边距）。
* 验证：面板内几何为 20..146（芯片）/152..196（弹药）/208..220（图标）/222..248（数量），四段互不相交且都在 20..248 内；`python3 Tools/verify_ui_layout.py` → `layout ok`；录像里 `1/150`、`RELOAD`、`×2` 三种状态都不再压字。

### F2 死亡态 `RESPAWN` 不再画进血条
`Assets/Scripts/Game/Hud.cs:467-480`（原来在 `Hud.cs:487-490` 的 `else if (p.Dead) LabelCenter(..., 228, 11, ...)` 分支已删除）

* `RESPAWN` 改到弹药位绘制（右对齐，44 u 宽、15 u 高），血条只保留空的轨道表示 0 HP，不再出现 9 u 字挤在 11 u 条框里的情况。
* 验证：Dead 分支只走 `LabelRight` 一处，`grep -n "RESPAWN" Assets/Scripts/Game/Hud.cs` 仅剩 1 处；`verify_ui_layout.py` 通过。

### F3 双人关闭时隐藏 `F2 JOIN`
`Assets/Scripts/Game/PauseMenu.cs:102-106`

* 页脚按 `M0.Sim.SimConst.CoopEnabled` 选文案：关闭时输出 `F3 ART QUALITY    F1 HELP+PERF`。
* 只改显示文案，`SimConst.CoopEnabled` 本身仍是 `false`（未动双人开关），`Hud.DrawJoinHint` 早已有同样的门控（`Hud.cs:774`）。
* 验证：`python3 Tools/verify_smoke.py` 中双人开关断言仍为 323 项 0 问题；静态阅读确认没有第二处无条件打印 `F2 JOIN`。

### F4 曳光加粗
`Assets/Scripts/Game/FxView.cs:233-235`

* `SpriteFactory.SetSegment(..., 1.2f)` → `2.2f`，仍然是一条线段一个曳光（不复制弹道）。
* 验证：`Tools/verify_smoke.py:485` 的契约断言同步改为 `2.2f`（原本锁的就是这个宽度），323 项 0 问题。

### F5 枪口一帧闪光
`Assets/Scripts/Core/SimWorld.cs:1021-1024`

* 在生成曳光的同一处补 `Sparks.Add(new Spark { Pos = muzzle, Life = 0.05f, Size = 4f })`，用已有的火花池（`FxView.MaxSparks = 48`），不新增分配路径、不改命中判定。
* 验证：`verify_smoke.py` 全绿；火花数量每发 +1、寿命 0.05 s，8 发/秒上限下最多占 1 个池位。

### F6 受击红射线收敛
`Assets/Scripts/Core/SimConst.cs:172-177`、`Assets/Scripts/Game/HurtRaysView.cs:123-125`

* `HurtRayOuter 340 → 260`（原来从画面中心 340 u 会越过所有屏幕角），根节点 alpha `0.85 → 0.5`；条数、时长、内半径不变，仍是「一次受击一段红」。
* 验证：`verify_art_spec.py`、`verify_cs.py` 通过；改动只影响顶点颜色与半径，不触碰 `SimPlayer.ApplyDamage`。

### F7 血迹 / 血泊尺寸
`Assets/Scripts/Core/SimConst.cs:160-169`

* `DecalSize 24..40 → 16..26`、`PoolSize 30..60 → 20..36`（约 -35%），`DecalCap`、`PoolGrowTime` 不变。
* 验证：`verify_art_spec.py` 通过；按 56 u 玩家身高复核，最大血泊从「比人还高」降到约 2/3 身高。

## 5. 只列方案 / 未改动

**未改动（按约定）**：`SimConst.CoopEnabled` 双人开关、`CollisionWorld.MoveX/MoveY` 碰撞、`GameRoot.StepSimulation` + `StripEdges` 输入边沿、所有玩法数值（伤害、射速、HP、波次、检查点）。

| # | 议题 | 建议 |
| --- | --- | --- |
| P1 | 系统鼠标当准星 | 加一层 UI 准星（十字/圆环，跟随鼠标设计坐标），并把 `Cursor.visible` 在 `Playing` 时关掉；涉及输入层与 HUD，需和架构确认后做 |
| P2 | 受击无方向 | 把全屏径向射线改成「朝向伤害源的一段弧形＋屏幕边缘暗角」，需要 `ApplyDamage` 带上来源坐标，属接口变更 |
| P3 | 敌人血条与玩家面板撞车 | 敌人血条加 2 u 抬高 + 只在敌人可见且距玩家 > 40 u 时显示，避免叠在玩家头顶 |
| P4 | 雨丝抢读 | 雨丝 alpha 降 30%、长度缩 25%，或改成远景层；属美术风格，未动 |
| P5 | 玩家/敌人剪影接近 | 给玩家加一圈 1 u 亮边（`ArtSpec.WhiteHot`）或地面投影区分；属美术资源 |
| P6 | `WAVE 2/19` 与任务卡 `CLEAR THREE WAVES` 矛盾 | `EncounterDirector` 第 1 关实际 19 波，任务卡写的是 3 波。要改的是文案还是波次表，属关卡节奏设计，未动 |
| P7 | 死亡—重生循环 | 本段录屏在首次死亡后 1.5 s 就结束，未覆盖重生；如仍复现，用 M12 的 `[M12] respawn:` / `[M12] death: cause=` 日志取 `point/floor/cause` 再定位，本轮不猜 |

## 6. 验证结果

```
python3 Tools/verify_smoke.py     -> offline smoke checks: 323, 0 problem(s)
python3 Tools/verify_cs.py        -> 51 .cs files, 95 types, 0 problem(s)
python3 Tools/verify_ui_layout.py -> layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor
python3 Tools/verify_art_spec.py  -> 349 files checked, 0 problem(s)
python3 Tools/verify_aim_grip.py  -> PASS (0 visible head pixels across 10 sector/facing cases)
```

沙箱内没有 Unity，**未做真实编译**；上述为静态/契约级验证，IMGUI 实际排版需在编辑器里过一次（F1 面板与 HUD 面板肉眼复核）。
