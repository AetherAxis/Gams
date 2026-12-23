# 修仙录（游戏）

> 放置挂机修仙 · 天地守恒经济 · [Godot 4.8](https://godotengine.org/)——一个产品两版实现：**GDScript 版**（`game/`，现役本体）+ **C# 版**（`game-cs/`，试验场）
>
> 一个把「经济系统当账本做」的修仙放置游戏。设计规格（唯一规格源）见 [DESIGN.md](DESIGN.md)——主线「荒野垦殖」开放世界：地图 13 地点（9 村 3 镇 1 市，地理决定）、首领位子自带权柄、供养走交易；游戏本体按规格逐步镜像实现，验收进度见 [QiCycle/README.md](QiCycle/README.md)。

**共享文档同目录**：项目总览与验证体系见 [README.md](README.md)，设计规格全书见 [DESIGN.md](DESIGN.md)，封闭生态理论手册见 [ECOSYSTEM.md](ECOSYSTEM.md)，经济实验室见 [QiCycle/README.md](QiCycle/README.md)，剧情故事集见 [game/故事/](game/故事/)。

```bash
godot --path game         # 开玩（GDScript 版）
godot -e --path game      # 用编辑器打开
godot-mono --path game-cs # C# 版（试验场——验证 Core 引用链）
```

## 两个版本（GDScript 本体 + C# 试验场）

| | `game/`（GDScript 版） | `game-cs/`（C# 版） |
| --- | --- | --- |
| 引擎 | Godot 4.8 **标准版** | Godot 4.8 **.NET 版** |
| 语言 | GDScript | C#（`Godot.NET.Sdk`，直接引用 [QiCycle/](QiCycle/) 规则核心） |
| 现状 | **现役游戏本体**，玩法随规格实装 | **试验场已激活**（已进 Gams.sln；WorldBridge 节点打印 Core 程序集名——引用链验证通过，退出码 0） |
| 本机开发 | 现装的标准版 `godot` 直接跑 | 已装 .NET 版（`godot-mono` 命令，与标准版并存） |

**平台支持**（口径：[Godot 4.8 官方文档 · C#](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/)）：

| 导出目标 | GDScript 版 | C# 版 |
| --- | --- | --- |
| 桌面 · Windows / macOS / Linux | ✅ 官方支持 | ✅ 官方支持 |
| Android | ✅ 官方支持 | ⚠️ 实验性（4.2 起可用，官方仍标 experimental） |
| iOS | ✅ 官方支持 | ⚠️ 实验性（限制多：须从 macOS 导出、模拟器模板仅 x64；社区反馈稳定性与内存开销欠佳） |
| Web | ✅ 官方支持 | ❌ 不可导出 |

> - 两版渲染同为 `gl_compatibility`——Intel 核显与移动端 GLES3 都友好。
> - **移动端（尤其 iOS）正是 GDScript 版当本体的现实理由**：C# 版桌面全绿，但移动端实验性、Web 不可导出——当初「iOS 选项权」否决 C# 单核、维持双实现，依据就是这张表。C# 版的价值在桌面端直接复用 QiCycle 规则核心。

## 玩法（随规格实装逐步展开）

- **境界**：炼气(9层) → 筑基 → 金丹——三境，人的境界只到金丹；境界定寿元（80/200/300），金丹圆满即人间至境，坐化是唯一出口（无飞升）
- **灵气来源**：没有采集速率、没有每息自动吐纳——灵气只有劳动所得一条来路（种田收成、挖矿、猎兽战利品、买丹药），吃进体内才成灵气
- **修炼与丹药**：吃生灵药效果不好（转化率低、越往后越不顶）；**大境界突破必须吃丹药**（硬前置——不吃丹进不了门）；筑基丹主药三味（碧穗参/垂柳芝/寒泉莲）一村一味，三味齐才成丹
- **首领与聚落**：谁都可以自立为村长/镇长（位子自带功法权与田契权）；兽波额外一头直冲首领——位子是实的，凡体当不稳；同聚落决斗挑战在位者，实力高者胜、败者身亡
- **供养走交易**：不立税——村民到村长的市买功法/买田契/卖收成，对价就是供养；镇长的市向村长的市收货（货上行、灵石下行）
- **天地守恒**：全部转移只走账本两个入口，恒等式逐息可核（`立账之盘 == 钱包 + 载体持有 + 修士持有`）

## 项目结构

| 位置 | 内容 |
| --- | --- |
| `game/` | **GDScript 版工程**：project.godot · scenes/ · scripts/ · assets/（含河对岸地图概念图）· tests/（自检与模拟脚本）· 故事/ |
| `game-cs/` | **C# 版空壳**：project.godot · Gams.CsGame.csproj（引用 QiCycle）· WorldBridge.cs（占位，验引用链） |

> **漂移纪律**：改设定先改 DESIGN.md → 实验室验证 → 镜像回游戏本体 → 跑自检。两边随机数同族不同流，对的是不变量与链路，不是逐笔数值。
