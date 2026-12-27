# Gams Godot 行走 Demo · 交付说明

> 两个独立的最小 Godot 项目：2D / 3D 修仙者行走（入门实验·不含战斗/背包/NPC）。

## 运行方法

两个 Demo 都用 **Godot 4.4+ GDScript**（独立项目·不依赖 game-cs 的 C# 引擎）。
本机可用的 Godot 路径（mono 版·C# 项目才需要；这两个 GDScript Demo 任何 Godot 4.x 都能开）：

```
C:\Users\iamch\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe
```

打开方式：Godot → Import → 选 `Godot/Demo2D/project.godot`（或 Demo3D 的）→ F5 运行。
命令行跑：`Godot_console.exe --path e:\Gams\Godot\Demo2D`。

## 键盘操作

| 按键 | 2D | 3D |
| --- | --- | --- |
| W/S | 上/下 | 前/后 |
| A/D | 左/右 | 左/右（相对人朝向） |
| Shift | 加速 | 加速 |
| 鼠标移动 | —（摄像机自动跟随） | 转视角（人随鼠标水平转·相机俯仰） |
| Esc | — | 释放鼠标 |

## 素材及来源

- **2D**：程序生成的占位 PNG（`make_sprites` 由 `tools/SpriteGen` C# 小工具生成）——
  草地噪点地砖 256²/树 96×128/石头 72×52/修仙者 48×64（蓝道袍+发髻·透明底）。
  正式素材就位后直接替换同路径 PNG 即可，场景不用改。
- **3D**：Godot 原生几何体占位（Plane 地面/Capsule 人/圆柱树干+球树冠/Box 石头）+ ProceduralSky。
  人物 GLB 就位后替换 `Player/Model` 下的 Mesh 即可。

## 场景结构

```
Demo2D/Main.tscn            Demo3D/Main.tscn
├── World                   ├── World
│   ├── Ground (草地×9)     │   ├── Ground (StaticBody3D+PlaneMesh+BoxShape)
│   ├── Decorations (树×4·石×3) │   └── Environment (Sun+WorldEnvironment+树×3+石×3·各带 StaticBody)
│   └── Obstacles (StaticBody×7·各自 CollisionShape2D) │
├── Player (CharacterBody2D │── Player (CharacterBody3D+CollisionShape3D+Model)
│   ├── Sprite2D            │   └── CameraRig (SpringArm3D·脚本防穿地)
│   └── CollisionShape2D    │       └── Camera3D
└── Camera2D
```

## 2D vs 3D 实现差异（第三阶段对比）

| 维度 | 2D | 3D |
| --- | --- | --- |
| 角色体 | `CharacterBody2D` + `move_and_slide()`（velocity 2D 向量） | `CharacterBody3D` + 重力项（`velocity.y -= gravity*delta` 贴地） |
| 移动 | `Input.get_vector` 直接给速度——天然归一化（斜向不快） | 方向经 `transform.basis` 旋到人朝向坐标系（人转则前进步方向跟着转） |
| 转向 | Sprite 左右翻转（`flip_h`） | `lerp_angle` 平滑转向移动方向（atan2） |
| 摄像机 | `Camera2D` + 四向 limit（钳在地图内） | `SpringArm3D` 防穿地（射线打墙即缩短弹簧）+ 鼠标控制 `rotate_y`/俯仰钳制 |
| 碰撞 | `RectangleShape2D` 贴图同位 | `BoxShape3D`（树）/`CapsuleShape3D`（人） |
| 光照 | 无（2D 手绘自带领色） | `DirectionalLight3D`（投影）+ `WorldEnvironment`（ProceduralSky） |
| 地面 | 无碰撞地面（边界钳制即可） | `StaticBody3D` 地板（人站上去·重力生效） |
| 鼠标 | 不用（键盘 Demo） | `MOUSE_MODE_CAPTURED` 锁屏 + `_unhandled_input` 吃 `InputEventMouseMotion` |

**共同点**：移动逻辑都在 `Player.gd`（主场景脚本只有胶水）；碰撞体与视觉分离；八方向速度归一化。

## 验收对照

- [x] Godot 正常打开两个项目（headless `--quit` 校验 0 ERROR）
- [x] 2D：修仙者/地图/移动/斜向归一/障碍碰撞/摄像机跟随（limit 钳制）
- [x] 3D：场景/角色/WASD/转向/碰撞/第三人称跟随/鼠标视角/贴地（重力+地板）/不穿地（SpringArm 射线）
- [x] 运行稳定：两 Demo 各跑 600 帧运行自检——0 ERROR（唯一 WARNING 是显卡 ANGLE 兼容提示，非项目问题）
