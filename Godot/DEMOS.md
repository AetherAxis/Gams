# Gams Godot 行走 Demo · 交付说明

> 两个独立的最小 Godot 项目：2D / 3D 修仙者行走（入门实验·不含战斗/背包/NPC）。

## 运行方法

两个 Demo 都用 **Godot 4.8（GDScript）**（独立项目·不依赖 game-cs 的 C# 引擎）。
`config/features` 已统一标为 `"4.8"`（与 `game-cs/project.godot` 一致·全仓库只认 4.8）。
本机已装 Godot 4.8-stable 的两个版本：**标准版**与 **mono 版**——这两个 GDScript Demo 两版都能开；
`game-cs/` 是 C# 工程，必须用 mono 版。mono 版路径：

```
C:\Users\iamch\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe
```

打开方式：Godot → Import → 选 `Godot/Demo2D/project.godot`（或 Demo3D 的）→ F5 运行。
命令行跑：`Godot_v4.8-stable_mono_win64_console.exe --path e:\Gams\Godot\Demo2D`（Demo3D 同理）。
无窗冒烟：`..._console.exe --headless --path e:\Gams\Godot\Demo2D --quit-after 120`（两 Demo 均 0 ERROR·退出码 0）。

## 键盘操作

| 按键 | 2D | 3D |
| --- | --- | --- |
| W/S | 上/下 | 前/后 |
| A/D | 左/右 | 左/右（相对人朝向） |
| Shift | 加速 | 加速 |
| J | 攻击（slash 6 帧） | — |
| K | 施法（spellcast 7 帧） | — |
| L | 受伤（hurt 6 帧·单行） | — |
| R | 循环换装（青衫/赤霞袍/玄霄袍/素衣） | — |
| 鼠标移动 | —（摄像机自动跟随） | 转视角（人随鼠标水平转·相机俯仰） |
| Esc | — | 释放鼠标 |

## 素材及来源

- **2D**：主场景 `LpcMain.tscn` 用 **LPC 分层行走**开源素材（`Assets/LPC/`·LiberatedPixelCup 生成器，
  许可见同目录 `LICENSE`/`CREDITS.csv`）：legs/body/torso/head 四层 `*_walk.png`（`head_walk.png` 为 LPC human/male 头层），每张 576×256＝9 列×4 行
  （64×64 一帧·每向 9 帧），场景内四层 Sprite2D 均设 `hframes=9`、`vframes=4`，行序＝朝向
  **上(0)/左(1)/下(2)/右(3)**（LPC 标准行序），四层同帧同步换帧；换装＝换同名 PNG 叠层，不用改代码。
  旧占位场景 `Main.tscn` 保留未删（程序生成的占位 PNG：草地/树/石/修仙者 48×64），
  需切换主场景时改 `project.godot` 的 `run/main_scene` 即可。
  **角色深度（2D）**：`LpcPlayer.gd` 状态机 `IDLE ↔ WALK / ATTACK / CAST / HURT`
  （动作态播完自动回 IDLE，受伤可打断一切）；LPC 动作帧表每层各 5 份：
  `idle`(2 帧) / `walk`(9 帧) / `slash`=攻击(6 帧) / `spellcast`=施法(7 帧) / `hurt`(6 帧·单行)，
  行序仍为上/左/下/右，`hurt` 表只有 1 行（朝向行固定 0）；切动作时按贴图尺寸自动设 `hframes/vframes`。
  **八向判定**：输入向量量化成 8 向 `dir8`（E/SE/S/SW/W/NW/N/NE·单位向量），斜向按水平主分量映射 LPC 四行。
  **换装系统**：`Outfits.gd` 正本——每套服装按 `legs/body/torso/head/hair` 五层配置 PNG 前缀+染色，
  贴图命名 `Assets/LPC/<prefix>_<sheet>.png`；`HairLayer` 用 `hair_bun_*`（LPC bangs_bun 发髻），
  素衣层 prefix 为空即隐藏；R 键循环换装，所有动作/方向同步换贴图，底部 `UI/HintLabel` 显示操作与当前服装。
  **地图系统（2D·2026-12-28 重构）**：`Maps.gd` 是地图数据正本（每图 40 列×行数不等×32px，ASCII 布局：
  `#` 障碍边界 / `.` 草地 / `D` 泥土 / `T` 小树 / `R` 树桩 / `O` 矿石堆 / `E` 出口光门；
  另有 `grass_palette` 草地色系、`wall_style`（forest 密林 / stone 石壁）与 `landmarks` 地标），
  四张图：**主角的家**（默认起始页·产业枢纽）⇄ **药园**（嫩绿草地+泥土田垄）/ **矿山**（石壁+矿石堆）/ **十万大山**（密林·危险采集区）。
  家页地图布局：帐篷（"家"）+ 围栏 + 三个产业位地标（丹台=木桶 / 阵台=谷袋 / 器台=木柴堆，带悬浮标签）；
  三个出口光门：西→药园、东→矿山、南→十万大山。冷启动不需要进十万大山。
  各子图唯一出口回「家」。
  **地图美术（LPC 开源素材·`Assets/LPC/Terrain/`·许可见 `NOTICE.md`/`CREDITS-*.txt`）**：
  - 背景：`terrain-v7.png` 第 12 行 LPC 草地瓦片（0-2 翠绿 / 3-5 嫩绿）+ 第 5 行泥土瓦片（8 种变体·`D` 格/药园田垄），
    铺在 `GroundLayer`（`TileMapLayer`）；草地格按哈希 4% 撒 `plants.png` 的小花贴花。
  - 边界：`BlockLayer`（`TileMapLayer`）只保留隐形整格碰撞（层 `modulate` alpha=0）；forest 风格由 `outside.png` 的阔叶大树/松树
    铺满 `#` 密林格（按 Y 排序混种、微抖），棋盘外再补一圈树冠；stone 风格（矿山）用 `outside.png` 石墙（64×64 缩至每格一块）。
  - 物件：`T` = `plants.png` 小树（3 种变体+树干碰撞）、`R` = `plants.png` 大树桩（底部碰撞）、
    `O` = `spr_ore.png` 矿石堆（灰石+金脉·程序生成·底部碰撞）、
    地标 = `outside.png` 樱花树 / `spr_tent.png` 帐篷（家）/ `spr_fence.png` 栅栏 / `spr_barrel.png` 木桶 /
    `spr_sacks.png` 麻袋 / `spr_grain.png` 谷袋 / `spr_logs.png` 木柴堆 / `spr_cart.png` 手推车（均可带 label 悬浮标注）、
    光门 = 脉动圆环+方向标签。
  - 踩近出口光门 → 切换地图（重建瓦片与实体、换出生点、重设 `Camera2D` limit、左上角地图名更新）。
- **3D**：环境仍是 Godot 原生几何体占位（Plane 地面/圆柱树干+球树冠/Box 石头）+ ProceduralSky；
  人物已接入同一套 **LPC 分层行走素材**（`Assets/LPC/`，与 2D 同一份 PNG·LICENSE/CREDITS 随素材复制）——
  `Player/Model` 下挂 Legs/Body/Torso/Head 四层 `Sprite3D`（`hframes=9`、`vframes=4`、Y 轴公告板 `billboard=2`、
  `pixel_size=0.025`：64px 帧≈1.6m 与胶囊碰撞体等高），由 `LpcVisual.gd` 按「摄像机在角色本地坐标系的方位」
  选行（上/左/下/右）、按角色水平速度循环 9 帧，四层同帧同步换帧；碰撞仍是原 `CapsuleShape3D`。

## 场景结构

```
Demo2D/LpcMain.tscn（主场景）    Demo3D/Main.tscn
├── World                        ├── World
│   ├── GroundLayer (TileMapLayer·草地瓦片) │   ├── Ground (StaticBody3D+PlaneMesh+BoxShape)
│   ├── BlockLayer (TileMapLayer·密林墙+碰撞) │   └── Environment (Sun+WorldEnvironment+树×3+石×3·各带 StaticBody)
│   └── Entities (Y 排序·森林树/小树/树桩/花/樱花/光门) │
├── UI (CanvasLayer·地图名 Label) │
├── Player (CharacterBody2D+CollisionShape2D) │── Player (CharacterBody3D+CollisionShape3D)
│   ├── LegsLayer (9×4 帧)       │   ├── Model (LpcVisual.gd)
│   ├── BodyLayer (9×4 帧)       │   │   ├── LegsLayer  (Sprite3D·9×4·billboard)
│   ├── TorsoLayer (9×4 帧)      │   │   ├── BodyLayer  (Sprite3D·9×4·billboard)
│   ├── HeadLayer (9×4 帧)       │   │   ├── TorsoLayer (Sprite3D·9×4·billboard)
│   └── HairLayer (9×4 帧)       │   │   └── HeadLayer  (Sprite3D·9×4·billboard)
└── Camera2D (跟随 Player)       │   └── CameraRig (SpringArm3D·脚本防穿地)
                                 │       └── Camera3D
Demo2D/Main.tscn：旧占位版（单 Sprite2D，保留）
```

## 2D vs 3D 实现差异（第三阶段对比）

| 维度 | 2D | 3D |
| --- | --- | --- |
| 角色体 | `CharacterBody2D` + `move_and_slide()`（velocity 2D 向量） | `CharacterBody3D` + 重力项（`velocity.y -= gravity*delta` 贴地） |
| 移动 | `Input.get_vector` 直接给速度——天然归一化（斜向不快） | 方向经 `transform.basis` 旋到人朝向坐标系（人转则前进步方向跟着转） |
| 转向 | LPC 帧表按输入方向选行（上/左/下/右）·四层同步换帧·不翻转 | `lerp_angle` 平滑转向移动方向（atan2）+ LPC 行按摄像机在角色本地方位选（公告板 Sprite3D） |
| 摄像机 | `Camera2D` + 四向 limit（钳在地图内） | `SpringArm3D` 防穿地（射线打墙即缩短弹簧）+ 鼠标控制 `rotate_y`/俯仰钳制 |
| 碰撞 | `RectangleShape2D` 贴图同位 | `BoxShape3D`（树）/`CapsuleShape3D`（人） |
| 光照 | 无（2D 手绘自带领色） | `DirectionalLight3D`（投影）+ `WorldEnvironment`（ProceduralSky） |
| 地面 | LPC 草地瓦片（`terrain-v7.png` 32px 变体）+ 隐形瓦片物理碰撞层 + 成片 LPC 森林树边界 + 边界钳制 | `StaticBody3D` 地板（人站上去·重力生效） |
| 鼠标 | 不用（键盘 Demo） | `MOUSE_MODE_CAPTURED` 锁屏 + `_unhandled_input` 吃 `InputEventMouseMotion` |

**共同点**：2D 移动/帧动画在 `LpcPlayer.gd`（旧占位场景在 `Player.gd`），3D 移动在 `Player.gd`、LPC 帧动画在 `LpcVisual.gd`；主场景脚本只做边界/摄像机胶水；碰撞体与视觉分离；八方向速度归一化。

## 验收对照

- [x] Godot 4.8 正常打开两个项目（headless `--quit` 校验 0 ERROR）
- [x] 2D：LPC 五层分层角色（含头层+发髻层）/五动作状态机（idle·walk·attack·cast·hurt）/八向判定/四套换装/LPC 草地瓦片地图/隐形瓦片碰撞层/成片森林边界/小树树桩花樱花物件/移动/斜向归一/障碍碰撞/摄像机跟随（limit 钳制）——运行时自检：1200 地面格、154 碰撞格带碰撞多边形且能把人物挤出墙格、按键位移、出口「荒野↔灵田」双向往返切换、帧坐标不越界、摄像机跟随；截图目检两张地图背景/边界/物件通过
- [x] 3D：场景/LPC 四层公告板角色/WASD/转向/碰撞/第三人称跟随/鼠标视角/贴地（重力+地板）/不穿地（SpringArm 射线）——运行时自检：按键后位移、四层帧坐标不越界、行/帧随移动更新
- [x] 运行稳定：两 Demo 各跑 120 帧 headless 自检——0 ERROR·退出码 0
