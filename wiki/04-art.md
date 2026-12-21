# 04 · 美术

> 方向：**1937 年上海霓虹夜 + 月份牌印刷**。程序化背景 + 精灵角色混合管线，工程零外部素材依赖。
> 色板与尺寸以 `Assets/Scripts/Art/ArtSpec.cs` 为准；本章与外部 `art-spec.md`（GGC-Art 接入规范 v1.0）冲突处一律以代码为准。

---

## 1. 美术方向

- **两套语言**：场景是「墨 + 纸 + 霓虹」的冷色夜景（青绿天空、砖红墙、暖黄灯），角色与 UI 是「纸片 + 硬投影 + 墨线」的印刷感（月份牌海报）。
- **冷暖分工是硬规则**：冷色只允许出现在天空与远景，暖色只允许出现在灯光与强调（来自 `ArtSpec` 的色板分组，见 §2）。
- **角色剪影优先**：64 u 高的角色在 640×360 画布上只有约 1/6 屏高，所以描边必须够重、阵营色必须可区分。
- **战斗表现可以夸张**：命中白闪、火花、血浆三帧、受击射线；剧情文本保持克制（月份牌插画 + 片尾字幕）。

---

## 2. 色板（`Assets/Scripts/Art/ArtSpec.cs:50-144`）

### 2.1 墨与纸

| Token | Hex | 用途 |
| --- | --- | --- |
| `Ink` | `#14100E` | 唯一描边色 |
| `Ink2` | `#2A211C` | 阴影块、室内墙、前景剪影 |
| `Paper` | `#F3E5CB` | UI 面板底、纸片 |
| `Paper2` | `#D9C6A6` | UI 硬投影 |
| `WhiteHot` | `#FFF6DC` | 高光、命中白闪、枪口白心 |

### 2.2 天空与远景

| Token | Hex | 用途 |
| --- | --- | --- |
| `Sky0` | `#08232A` | 天顶 |
| `Sky1` | `#12424A` | 中天 |
| `Sky2` | `#256A67` | 近地平 |
| `Far` | `#2C6568` | 远景剪影 |
| `Moon` | `#FBF0CE` | 月/雾光 |

### 2.3 建筑材质

| Token | Hex | Token | Hex |
| --- | --- | --- | --- |
| `Brick` | `#7A3B32` | `BrickLt` | `#9A5448` |
| `BrickDk` | `#4E241F` | `Plaster` | `#A8804F` |
| `Wood` | `#8A5A32` | `WoodLt` | `#B47C48` |
| `Iron` | `#3E454E` | `Brass` | `#D9A441` |
| `Jade` | `#2E8C74` | `Lantern` | `#D8382B` |

### 2.4 光与强调

| Token | Hex | 用途 |
| --- | --- | --- |
| `Lamp` | `#F6C877` | 路灯、窗光 |
| `Window` | `#FFE3A8` | 亮窗、曳光 |
| `Crimson` | `#C8322B` | 危险/受击/选中 |
| `Gold` | `#E8B44A` | 强调、奖励 |

### 2.5 阵营

| 阵营 | Base | Lt | Dk | 对应 |
| --- | --- | --- | --- | --- |
| 玩家 | `#35525F` | `#4E7488` | `#243844` | `PlayerBase/Lt/Dk` |
| 傀儡 | `#5F6A73` | `#7A848C` | `#414A52` | `puppet` |
| 间谍 | `#4A5748` | `#63705E` | `#333E32` | `spy` |
| IJA | `#8A7A4E` | `#A69463` | `#665A38` | `ija` |
| IJA 间谍 | `#3E4A36` | `#55624A` | `#2A3325` | `ijaspy` |
| Boss | `#E4D5B4` | `#F3E5CB` | `#B3A585` | `boss` |
| 皮肤 | `#EBB98D` | `#C98D66` | — | `Skin/SkinDk` |
| 腐化 | `#8A9B6A` | `#6B7A50` | 眼 `#FF6A44` | `Rot*` |

### 2.6 血与特效

`Blood #B01B1B` / `BloodLt #E23B2E` / `BloodDk #6E0E0E` / `Splat #8E1117` / `Smoke #8C7E6C`。

> 新增颜色前先问：能不能用上面某个 Token？色板是验收项（`verify_art_spec.py` 会比对），不要引入近似色。

---

## 3. 比例与尺寸

| 项 | 值 | 位置 |
| --- | --- | --- |
| 设计画布 | 640 × 360，地面线设计 y = 318（世界 y = 0） | `ArtSpec.CanvasW/H` |
| PPU | 4（1 u = 4 px 源图） | `ArtSpec.PPU` |
| 角色视觉高度 | 64 u | `ArtLibrary.VisualHeight` |
| Boss 视觉高度 | 96 u | 同上 |
| 玩家碰撞盒 | 24 × 56 u（**不随精灵缩放**） | `SimConst.PlayerSize` |
| 敌人碰撞盒 | 22×50 / 24×52 / 30×58（傀儡 / IJA / 重装） | `SimConst.*Size` |
| Boss 碰撞盒 | 36 × 88 u | `SimConst.BossSize` |
| 描边三级（外部规范） | 外轮廓 2.4 u / 结构线 1.4 u / 细节线 0.9 u | `art-spec.md` §2.2 |
| 血贴花上限 | 24，FIFO | `FxConst.DecalCap` |

记忆点：**64 u 角色 / 96 u Boss / 24×56 碰撞盒**。美术可以把角色画得比碰撞盒大，但碰撞盒永远不跟着变。

---

## 4. 精灵规格与 pivot

- **画布与 pivot**：`ArtLibrary.CanvasOf(artId)` 给每类单位的源图画布尺寸，`PivotOf(artId)` 给脚底对齐的归一化 pivot。所有角色 pivot 都在脚底中线，保证「站在地面线上」而不是「站在包围盒底」。
- **帧表**：`ArtLibrary` 里每个角色的 clip 名为 `idle / walk / run / fire / reload / hurt / death …`，玩家额外有 8 方向开火 `fire_d0 … fire_d7`（`Assets/Scripts/Art/ArtLibrary.cs:58-79`）。
- **8 方向与翻转**：`PlayerView` 只旋转武器挂点 `AimGun`，**角色根节点恒等旋转**（M12 修过「角色持续顺时针旋转」）；`fire_d*` 帧按象限选帧，左右靠 `flipX`，上下靠 `steerUp/steepUp` 选高位帧，不允许把父节点整体转动。
- **武器挂件**：枪是独立 sprite，挂在 `AimGun` 下，随瞄准角度旋转；枪口位置由玩家中心 + 0.62 身高 + 半宽外推得到（`SimWorld.SpawnShot`）。
- **导入设置**：Sprite (2D and UI)、PPU 4、Filter Point、Compression None、`Generate Mip Maps` 关、`Mesh Type = Full Rect`（外部 `art-spec.md` §3.2；仓库内固化在 `Assets/Editor/ArtImportRules.cs`）。源图必须二元 alpha（无半透明边），否则 `verify_art_spec` 会报。

---

## 5. 占位替换与画质档

`ArtLibrary` 三档，F3 循环：

| 档 | 行为 |
| --- | --- |
| `Final` | 读 `Assets/Resources/Art/**` 正式 PNG（538 张：Char 213、PH 194、Env 60、UI 28、Cover 20、VFX 16、Weapon 4、Story 3） |
| `Placeholder` | 同名读 `PH/` 占位图（同尺寸、同 pivot，方便对比构图） |
| `Procedural` | 不读 PNG，全部走 `ArtDraw` 代码绘制（也是缺图时的最终回退） |

替换规则：**同名同尺寸**替换即可，不在代码里改路径。`Assets/Resources/Art` 下按 `Char / Env / Cover / UI / VFX / Weapon / Story / PH` 分目录，文件名与 `ArtLibrary` 的 ArtId 一致。缺图会在启动日志里报 `missing: N`。

---

## 6. 五层视差

`Assets/Scripts/Game/ParallaxCity.cs:55-63`：

| 层 | 视差系数 | sortingOrder | 程序化贴图宽 | 内容 |
| --- | --- | --- | --- | --- |
| sky | -1000 | -1000 | 680 u | 夜空、月、雾 |
| far | -950 | -950 | 1024 u | 远景城市剪影 |
| mid | -900 | -900 | 1024 u | 街面建筑立面 |
| fore | 4000 | 4000 | 640 u | 前景剪影（栏杆、电线） |
| fx | 2600 | 2600 | 640 u | 霓虹/雨前景特效层 |
| rain | — | 3000 | 全屏 | 雨丝 + 溅点（M14 降一档：alpha 0.13、线宽 0.85 u、38 条） |

分区（ALLEY / STREET / BAR / PLAZA 等）通过 `SetZone` 切背景色调与构图；`LayerShift = -42` 把「地面设计 y = 318」换算到世界 y = 0。

**层序硬规则**：雨在 3000，会盖住一切低于它的东西。所以玩家弹道（曳光 3100、火花 3101）与敌方子弹（3105）必须在雨之上（M14 修）；爆炸 2790/2791、燃烧瓶 2600、火焰 30/31 在雨之下是刻意的。

---

## 7. VFX

| 效果 | 层序 | 规格 |
| --- | --- | --- |
| 曳光 | 3100 | 2.2 u 宽、0.07 s、`Window #FFE3A8`（M13 从 1.2 u 加粗） |
| 火花 | 3101 | 0.05–0.18 s，命中 5 u、击杀 7 u、枪口 4 u |
| 敌方子弹 | 3105 | 7 u 方块、`Lantern #D8382B` |
| 燃烧瓶 | 2600 | 抛体 + 落地引燃 |
| 火焰 | 30 / 31 | 半径 58 u、4 s、24 dps，双层闪烁 |
| 爆炸 | 2790 / 2791 | 光球 + 环 |
| 血迹 / 血泊 | 40 | 贴花 16–26 u、血泊 20–36 u（M13 缩小约 35%） |
| 受击射线 | 屏幕空间 | 16 条、内 95 u、外 260 u、根 alpha 0.5 × 强度（有方向 0.35 / 无方向 0.6） |
| 玩家脚下光圈 | 1999 | 46×14 u、`Jade` alpha 0.20（M14） |
| 拾取光泽 | 2600 | 40 组池 |

原则：**战斗信息（弹道、敌人、命中）永远在环境特效之上**；雨、雾、烟只能压环境，不能压弹道。

---

## 8. UI / 字体 / 过场

- **画布与安全区**：640×360 设计单位，四边 12 u 安全边距，右下 190×120 是「闷键区」，提示文字不得进入（`verify_ui_layout.py` 检查）。
- **字号**：title 18 u / heading 13 u / body 10 u / small 9 u / button 11 u，**9 u 是下限**。
- **皮肤**：`UiSkin` 的纸片九宫 + 硬投影；缺图或 `Procedural` 档时 `Hud` 退回代码绘制（M5 皮肤）。玻璃/金属面板只用于 Boss 血条与闸门提示。
- **字体**：`GgcPress.ttf`（M11 生成，`Tools/gen_m11_font.py`），全大写、字距紧，避免小字号糊成一团。
- **过场**：三张月份牌插画（`Assets/Resources/Art/Story`，`Tools/gen_m11_story_art.py`）作为关卡开场卡底板，文字由 `Hud.StageCardLines` 运行时绘制（所以改文案不用重出图）。
- **结算 / 片尾**：结算显示击杀、命中率、用时；片尾是匀速滚动字幕（不做逐行淡入）。

---

## 9. 验收清单

出图/改图前自查：

- [ ] 画布尺寸与 `CanvasOf` 一致，pivot 在脚底中线。
- [ ] 二元 alpha：没有半透明边缘；描边只在 `Ink #14100E`。
- [ ] 只用了色板里的颜色（`verify_art_spec.py` 会比对）。
- [ ] 帧名与 `ArtLibrary` clip 表一致（8 方向必须是 `fire_d0…fire_d7`）。
- [ ] 64 u 角色 / 96 u Boss 的视觉高度没变；碰撞盒没跟着改。
- [ ] 换图后 `python3 Tools/verify_art_spec.py` 为 0 问题。
- [ ] UI 改动后 `python3 Tools/verify_ui_layout.py` 为 OK（安全边距、无重叠、≥9 u）。
- [ ] 握枪改动后 `python3 Tools/verify_aim_grip.py` PASS（8 方向不穿头）。
- [ ] F3 三档都能跑：Final 有图、Placeholder 有占位、Procedural 纯代码不报错。
- [ ] 新特效的层序遵守 §7：不压弹道、不压敌人血条。
