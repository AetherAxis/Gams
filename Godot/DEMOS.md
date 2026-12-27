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
| 鼠标移动 | —（摄像机自动跟随） | 转视角（人随鼠标水平转·相机俯仰） |
| Esc | — | 释放鼠标 |

## 素材及来源

- **2D**：主场景 `LpcMain.tscn` 用 **LPC 分层行走**开源素材（`Assets/LPC/`·LiberatedPixelCup 生成器，
  许可见同目录 `LICENSE`/`CREDITS.csv`）：body/torso/legs 三层 `*_walk.png`，每张 576×256＝9 列×4 行
  （64×64 一帧·每向 9 帧），场景内三层 Sprite2D 均设 `hframes=9`、`vframes=4`，行序＝朝向
  **下(0)/左(1)/上(2)/右(3)**，三层同帧同步换帧；换装＝换同名 PNG 叠层，不用改代码。
  旧占位场景 `Main.tscn` 保留未删（程序生成的占位 PNG：草地/树/石/修仙者 48×64），
  需切换主场景时改 `project.godot` 的 `run/main_scene` 即可。
- **3D**：环境仍是 Godot 原生几何体占位（Plane 地面/圆柱树干+球树冠/Box 石头）+ ProceduralSky；
  人物已接入同一套 **LPC 分层行走素材**（`Assets/LPC/`，与 2D 同一份 PNG·LICENSE/CREDITS 随素材复制）——
  `Player/Model` 下挂 Legs/Body/Torso 三层 `Sprite3D`（`hframes=9`、`vframes=4`、Y 轴公告板 `billboard=2`、
  `pixel_size=0.025`：64px 帧≈1.6m 与胶囊碰撞体等高），由 `LpcVisual.gd` 按「摄像机在角色本地坐标系的方位」
  选行（下/左/上/右）、按角色水平速度循环 9 帧，三层同帧同步换帧；碰撞仍是原 `CapsuleShape3D`。

## 场景结构

```
Demo2D/LpcMain.tscn（主场景）    Demo3D/Main.tscn
├── World                        ├── World
│   ├── Ground (草地×12)         │   ├── Ground (StaticBody3D+PlaneMesh+BoxShape)
│   ├── Decor (树×2·石×1)        │   └── Environment (Sun+WorldEnvironment+树×3+石×3·各带 StaticBody)
│   └── Obstacles (StaticBody×3·各自 CollisionShape2D) │
├── Player (CharacterBody2D+CollisionShape2D) │── Player (CharacterBody3D+CollisionShape3D)
│   ├── LegsLayer (9×4 帧)       │   ├── Model (LpcVisual.gd)
│   ├── BodyLayer (9×4 帧)       │   │   ├── LegsLayer  (Sprite3D·9×4·billboard)
│   └── TorsoLayer (9×4 帧)      │   │   ├── BodyLayer  (Sprite3D·9×4·billboard)
│                                │   │   └── TorsoLayer (Sprite3D·9×4·billboard)
└── Camera2D (跟随 Player)       │   └── CameraRig (SpringArm3D·脚本防穿地)
                                 │       └── Camera3D
Demo2D/Main.tscn：旧占位版（单 Sprite2D，保留）
```

## 2D vs 3D 实现差异（第三阶段对比）

| 维度 | 2D | 3D |
| --- | --- | --- |
| 角色体 | `CharacterBody2D` + `move_and_slide()`（velocity 2D 向量） | `CharacterBody3D` + 重力项（`velocity.y -= gravity*delta` 贴地） |
| 移动 | `Input.get_vector` 直接给速度——天然归一化（斜向不快） | 方向经 `transform.basis` 旋到人朝向坐标系（人转则前进步方向跟着转） |
| 转向 | LPC 帧表按输入方向选行（下/左/上/右）·三层同步换帧·不翻转 | `lerp_angle` 平滑转向移动方向（atan2）+ LPC 行按摄像机在角色本地方位选（公告板 Sprite3D） |
| 摄像机 | `Camera2D` + 四向 limit（钳在地图内） | `SpringArm3D` 防穿地（射线打墙即缩短弹簧）+ 鼠标控制 `rotate_y`/俯仰钳制 |
| 碰撞 | `RectangleShape2D` 贴图同位 | `BoxShape3D`（树）/`CapsuleShape3D`（人） |
| 光照 | 无（2D 手绘自带领色） | `DirectionalLight3D`（投影）+ `WorldEnvironment`（ProceduralSky） |
| 地面 | 无碰撞地面（边界钳制即可） | `StaticBody3D` 地板（人站上去·重力生效） |
| 鼠标 | 不用（键盘 Demo） | `MOUSE_MODE_CAPTURED` 锁屏 + `_unhandled_input` 吃 `InputEventMouseMotion` |

**共同点**：2D 移动/帧动画在 `LpcPlayer.gd`（旧占位场景在 `Player.gd`），3D 移动在 `Player.gd`、LPC 帧动画在 `LpcVisual.gd`；主场景脚本只做边界/摄像机胶水；碰撞体与视觉分离；八方向速度归一化。

## 验收对照

- [x] Godot 4.8 正常打开两个项目（headless `--quit` 校验 0 ERROR）
- [x] 2D：LPC 三层分层行走/地图/移动/斜向归一/障碍碰撞/摄像机跟随（limit 钳制）——运行时自检：按键后位移 69.7px、帧坐标不越界、摄像机跟随
- [x] 3D：场景/LPC 三层公告板角色/WASD/转向/碰撞/第三人称跟随/鼠标视角/贴地（重力+地板）/不穿地（SpringArm 射线）——运行时自检：按键后位移、三层帧坐标不越界、行/帧随移动更新
- [x] 运行稳定：两 Demo 各跑 120 帧 headless 自检——0 ERROR·退出码 0
