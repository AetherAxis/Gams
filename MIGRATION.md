# MIGRATION.md — 仓库迁移执行文档

> **执行者必读**：本文档是本次迁移的唯一依据，按顺序执行，范围外的一件不做。
> 迁移性质：**纯搬迁 + 工程重组**——不改任何规则、不改任何测试、不修任何 bug。
> 现存的问题行为（世界局 FAIL、资源导入报错、README 旧数字）**照原样保留**，只在验收记录里注明，不要顺手修。
> 基准 HEAD：`3a03b25`（2026-12-23，工作树干净）。预计耗时 30–45 分钟。

---

## 0. 背景与目标

当前架构（**保持不变**）：DESIGN.md 是唯一规格源 → C# 实验室（可执行规格书 / 守恒审计 oracle）→ 镜像回 GDScript 游戏本体。现役游戏 game/ 继续纯 GDScript，**本次不把 C# 接进现役游戏**；另立一个空壳 game-cs/（Godot .NET 工程，直接引用 QiCycle）作为未来新游戏的物理入口——只建文件，不激活（见 4.8）。

本次迁移的三个目的：

1. **编译器接管纪律**：现 lab 是单工程（Exe + 测试混装），「Domain 不碰 Console」靠文件夹自觉；拆分后 Core 是独立类库，物理上不可能有打印输出。
2. **res:// 与 C# 源码树隔离**：Godot 工程从仓库根挪进 `game/`，引擎扫描的 res:// 空间与 C# 目录永不相交（若未来换 Godot .NET 构建，引擎会编译 res:// 下所有 .cs——这颗雷现在拆除）。
3. **QiCycle 成为零第三方依赖的纯 BCL 类库**，引擎无关在依赖清单上一眼可证。
4. **立 game-cs/ 空壳**：一个 Godot + C# 工程直接 ProjectReference QiCycle——「未来直接依赖 Core 的新游戏」的入口。本次只建三个文件，不激活：不进 sln、不构建、不打开（见 4.8）。

## 1. 前置条件（全部满足才开工）

```bash
cd /Users/360jr/Desktop/Gams
git status --porcelain     # 必须无输出
dotnet --version           # 10.x（实测 10.0.404）
which godot                # /usr/local/bin/godot → Godot 4.8 stable 标准构建（非 .NET 版）
```

## 2. 基线固化（动任何文件之前必须完成）

基线 = 迁移前行为的忠实记录。**当前 HEAD 的世界局本身带 FAIL（见附注），这是现状，照录不修。**

```bash
mkdir -p /tmp/gams-baseline

# 2.1 测试套件基线（约 4 分钟）
dotnet test lab/QiCycle.csproj 2>&1 | tail -1 | tee /tmp/gams-baseline/test.txt
# 期望（2026-12-23 实测）：失败 0 · 通过 210 · 跳过 0

# 2.2 世界局基线（约 8 秒）
dotnet run --project lab > /tmp/gams-baseline/world.txt 2>&1
echo "exit=$?" | tee /tmp/gams-baseline/world.exit
# 实测：退出码 1，输出含 [FAIL]（云都口粮断流 / 上行链断流 / 全图流量失衡）——照录

# 2.3 扫局基线（约 5 分钟）
dotnet run --project lab -- --sweep 32 > /tmp/gams-baseline/sweep.txt 2>&1
echo "exit=$?" | tee /tmp/gams-baseline/sweep.exit

# 2.4 Godot 冒烟基线（数秒）
godot --path . --headless --quit-after 120 > /tmp/gams-baseline/smoke.txt 2>&1
echo "exit=$?"                                          # 实测 0
grep "^ERROR" /tmp/gams-baseline/smoke.txt | sort > /tmp/gams-baseline/smoke-errors.txt
# 实测：有 cow_shed_patch.webp 的导入缓存报错（源文件在 assets/river/，属缓存态）——照录
```

**若实测与上述不符（测试数不是 210、冒烟退出码非 0）：停止迁移并报告，不要自行判断。**

中断恢复：迁移必须一次会话完成。若中断：`git reset --hard` 回迁移前提交；基线可在副本里重新生成——
`git worktree add /tmp/gams-pre 3a03b25 && cd /tmp/gams/pre && dotnet test lab/QiCycle.csproj ...`

## 3. 目标结构

```text
Gams/                          ← 仓库根 = 解决方案层
├── Gams.sln
├── DESIGN.md / GAME.md / README.md / MIGRATION.md / .gitignore
│
├── game/                      ← Godot 工程整体迁入（res:// 根随迁）
│   ├── project.godot / game.gd / region.gd（含 .uid）
│   ├── scenes/  scripts/  assets/  tests/  tools/
│   ├── 故事/                  ← 必须随迁：tools/preprocess_concept_art.gd 用 res://故事/概念图
│   └── .godot/                ← 编辑器缓存整体 mv（保导入缓存，不要删）
│
├── game-cs/                   ← 新增空壳：Godot .NET 工程，直接引用 QiCycle（不激活，见 4.8）
│   ├── project.godot          # features 含 "C#"；渲染同 gl_compatibility
│   ├── Gams.CsGame.csproj     # Godot.NET.Sdk；ProjectReference → QiCycle
│   └── WorldBridge.cs         # 占位节点：打印 Core 程序集名验证引用链
│
├── QiCycle/                 ← 唯一规则实现（类库，零 NuGet 依赖）
│   ├── QiCycle.csproj
│   ├── README.md              ← 原 lab/README.md
│   └── src/                   ← Domain/ + Application/，原样不动
│
├── QiCycle.SimRunner/            ← 实验室运行入口（Exe 纯壳）
│   ├── QiCycle.SimRunner.csproj
│   └── Program.cs             ← 原 lab/Program.cs
│
└── QiCycle.Tests/                ← 规则测试
    ├── QiCycle.Tests.csproj
    └── tests/                 ← 30 文件 210 项，原样不动
```

**命名讲究（三层各叫各的名）**：

| 层 | 名 | 是什么 |
|---|---|---|
| 仓库 / 解决方案 | **Gams** | 地方名——sln 层，将来还能装别的工程 |
| 规则核心 | **QiCycle** | 领域名——灵气循环即玩法核心的本质；项目名 = 程序集名 = 命名空间 `QiCycle.*`，三对齐，95 个文件头一个不动 |
| 游戏 | **修仙录** | 产品名——game/（GDScript）与 game-cs/（C#）都是它的实现 |

唯一例外是 Program.cs 的 `QiCycle.ConsoleApp` → `QiCycle.SimRunner`（见 4.5）。game-cs 的程序集名 `Gams.CsGame` 是占位，激活时建议定成产品名拼写（如 XiuXianLu）。

## 4. 迁移步骤（严格按序）

### 4.1 Godot 工程迁入 game/

```bash
mkdir game
git mv project.godot game.gd game.gd.uid region.gd region.gd.uid scenes scripts assets tests tools 故事 game/
mv .godot game/          # 未跟踪的编辑器缓存，直接 mv（导入缓存随迁，保持有效）
```

整体迁移后 res:// 内部路径**零变化**（project.godot 在哪，res:// 根就在哪）；.uid 稳定不重生成。

### 4.2 lab 三拆

```bash
mkdir QiCycle QiCycle.SimRunner QiCycle.Tests
git mv lab/src QiCycle/src
git mv lab/tests QiCycle.Tests/tests
git mv lab/Program.cs QiCycle.SimRunner/Program.cs
git mv lab/README.md QiCycle/README.md
rm -rf lab               # 残余只有未跟踪的 bin/ obj/ .DS_Store
```

### 4.3 三个 csproj（全文照抄）

`QiCycle/QiCycle.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <!-- 唯一规则实现：零第三方依赖，不打印、不做 I/O（由程序集边界强制） -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <RootNamespace>QiCycle</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <InternalsVisibleTo Include="QiCycle.Tests" />
  </ItemGroup>

</Project>
```

`QiCycle.SimRunner/QiCycle.SimRunner.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <!-- 实验室运行入口：参数、stage、报告输出、退出码——纯壳，不含任何规则 -->
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <RootNamespace>QiCycle</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="../QiCycle/QiCycle.csproj" />
  </ItemGroup>

</Project>
```

`QiCycle.Tests/QiCycle.Tests.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <!-- 规则测试：一条一测；只引用 Core，不需要启动 Godot -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <RootNamespace>QiCycle</RootNamespace>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="coverlet.collector" Version="10.1.1" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="../QiCycle/QiCycle.csproj" />
  </ItemGroup>

</Project>
```

依赖方向（唯一允许）：`QiCycle ← QiCycle.SimRunner`、`QiCycle ← QiCycle.Tests`；SimRunner 与 Tests 互不引用。

### 4.4 解决方案

```bash
dotnet new sln -n Gams
dotnet sln add QiCycle/QiCycle.csproj QiCycle.SimRunner/QiCycle.SimRunner.csproj QiCycle.Tests/QiCycle.Tests.csproj
```

### 4.5 唯一的源码改动：Program.cs 一行

`QiCycle.SimRunner/Program.cs` 中：

```csharp
namespace QiCycle.ConsoleApp;   →   namespace QiCycle.SimRunner;
```

除此之外 Program.cs 一个字符都不改，其余所有 .cs 文件一个字符都不改。

### 4.6 README 更新（只改下列内容）

**根 README.md**——「项目结构」表替换为：

```markdown
| 位置 | 是什么 |
| --- | --- |
| `game/` | **游戏本体**（Godot 4.8 工程：project.godot · scenes/ · assets/ · tests/ · 故事/）——`godot --path game` 开玩 |
| `game-cs/` | **C# 游戏空壳**（Godot .NET 工程引用 QiCycle；未激活——需 Godot .NET 版编辑器，见 MIGRATION.md 4.8） |
| `QiCycle/` | **规则核心**（C#/.NET 10 类库：Domain 领域规则 + Application 模拟编排；零第三方依赖，引擎无关） |
| `QiCycle.SimRunner/` | **实验室运行入口**（控制台壳：参数 · stage · 报告 · 退出码） |
| `QiCycle.Tests/` | **规则测试**（xunit 一条一测，`dotnet test` 全库）；详见 [QiCycle/README.md](QiCycle/README.md) |
| `DESIGN.md` / `README.md` / `GAME.md` | 唯一规格源 · 项目总览 · 游戏详解 |
```

「验证」代码块替换为：

```bash
# 实验室侧（C#；每条世界规则一组测试，测试名即规则名）
dotnet test                           # 210 项（仓库根，sln 自动发现 QiCycle.Tests）
dotnet run --project QiCycle.SimRunner   # 世界局模拟（默认种子 7）
dotnet run --project QiCycle.SimRunner -- --sweep 32   # 32 种子扫局

# 游戏侧（Godot 引擎跑）
godot --path game                     # 开玩
```

「实验室实测」行的 **184 项全过** 更新为 **210 项全过**（2026-12-23 实测）。

**QiCycle/README.md**（原 lab/README.md）：
- 标题行「C# / .NET 10，单工程」→「C# / .NET 10，三工程（QiCycle / QiCycle.SimRunner / QiCycle.Tests）」
- 「运行」代码块：`dotnet test lab/QiCycle.csproj` → `dotnet test`；`dotnet run --project lab` → `dotnet run --project QiCycle.SimRunner`（--sweep 行同改）
- 正文路径字样：`lab/src/` → `QiCycle/src/`；其余内容不改

### 4.7 .gitignore

**不改**。`bin/`、`obj/`、`.godot/` 都是通配写法，自动覆盖新工程目录。

### 4.8 新增 game-cs/ 空壳（Godot + C#，引用 Core 的未来入口）

只建下列三个文件。**不进 Gams.sln、不执行构建、不打开任何编辑器**——本机 Godot 是标准版（无 .NET 运行时），激活要等装了 .NET 版编辑器（激活步骤在本节末尾，是用户将来的事，不是本次迁移的事）。

`game-cs/project.godot`：

```ini
; Engine configuration file.
config_version=5

[application]

config/name="修仙录 CS（试验场）"
config/features=PackedStringArray("4.8", "C#")

[dotnet]

project/assembly_name="Gams.CsGame"

[rendering]

renderer/rendering_method="gl_compatibility"
renderer/rendering_method.mobile="gl_compatibility"
```

（渲染与 game/ 保持一致：Intel 核显用 gl_compatibility。）

`game-cs/Gams.CsGame.csproj`：

```xml
<Project Sdk="Godot.NET.Sdk/4.8.0">
  <!-- 空壳：未来「直接依赖 Core 的新游戏」入口。
       版本号 4.8.0 是预估——若还原失败，对齐 nuget.org 上与本机 .NET 版编辑器一致的最新 4.8.x。 -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <RootNamespace>Gams.CsGame</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../QiCycle/QiCycle.csproj" />
  </ItemGroup>
</Project>
```

`game-cs/WorldBridge.cs`：

```csharp
using Godot;

namespace Gams.CsGame;

/// <summary>
/// 空壳占位节点：验证「游戏程序集 → QiCycle」引用链已通。
/// 激活方式：用 Godot .NET 版编辑器打开 game-cs，把本节点挂到任一场景运行。
/// </summary>
public partial class WorldBridge : Node
{
    public override void _Ready()
    {
        GD.Print($"game-cs 空壳就绪，已引用规则核心程序集：{typeof(QiCycle.Domain.World).Assembly.GetName().Name}");
    }
}
```

**已知风险（记档，本次不处理）**：QiCycle 目标是 net10.0，而 Godot.NET.Sdk 可能要求游戏程序集用更低 TFM（如 net8.0）——net8 引用不了 net10 的库。真到激活那天若撞上，把 Core 改成多目标（`<TargetFrameworks>net8.0;net10.0</TargetFrameworks>`）即可；Core 零第三方依赖，此改动成本≈零，且不影响本次迁移验收。

**激活步骤（将来用户做）**：
1. 从官方下载 Godot 4.8 .NET 版（mono 构建，macOS universal 包），可与现有标准版并存；
2. 用 .NET 版打开 game-cs/（**别用标准版打开**——无 C# 支持）；
3. 首次打开若提示版本/还原问题，按提示把 Godot.NET.Sdk 版本与 TFM 对齐；
4. 新建一个场景挂上 WorldBridge 运行，看到打印「已引用规则核心程序集：QiCycle」即引用链通；
5. 那时再把它加进 Gams.sln。

## 5. 验收（全部满足才算完成；任何一条不满足 → 停下排查，不得改代码凑过）

```bash
cd /Users/360jr/Desktop/Gams

# 5.1 测试（约 4 分钟）
dotnet test 2>&1 | tail -1
# 必须：失败 0 · 通过 210 · 跳过 0（与基线一致）

# 5.2 世界局逐字节一致
dotnet run --project QiCycle.SimRunner > /tmp/gams-after-world.txt 2>&1; echo "exit=$?"
diff /tmp/gams-baseline/world.txt /tmp/gams-after-world.txt        # 必须无输出
# 退出码与基线一致（当前为 1——内容不变即可，不是要把它变成 0）

# 5.3 扫局逐字节一致
dotnet run --project QiCycle.SimRunner -- --sweep 32 > /tmp/gams-after-sweep.txt 2>&1
diff /tmp/gams-baseline/sweep.txt /tmp/gams-after-sweep.txt        # 必须无输出

# 5.4 Godot 冒烟
godot --path game --headless --quit-after 120 > /tmp/gams-after-smoke.txt 2>&1; echo "exit=$?"   # 必须 0
grep "^ERROR" /tmp/gams-after-smoke.txt | sort | diff /tmp/gams-baseline/smoke-errors.txt -      # 报错集合不多不少

# 5.5 git 历史未断
git log --follow --oneline -- QiCycle/src/Domain/Common/Qi.cs | head -3   # 能看到迁移前的提交

# 5.6 结构与纯净
ls                                # game/ game-cs/ Gams.sln QiCycle/ QiCycle.SimRunner/ QiCycle.Tests/ + 文档；lab/ 不存在
grep -c "PackageReference" QiCycle/QiCycle.csproj    # 0

# 5.7 game-cs 空壳（只查文件，不构建、不打开）
ls game-cs                        # Gams.CsGame.csproj  WorldBridge.cs  project.godot
grep "QiCycle" game-cs/Gams.CsGame.csproj              # 有 ProjectReference
grep -c "game-cs" Gams.sln        # 0（不进 sln——根级 dotnet test/build 流不受影响）
```

## 6. 明确不做（防过度执行）

- **不做 Godot Adapters；不建 Gams.Godot.Tests；不把 C# 接进现役游戏 game/**（保持纯 GDScript——这是用户拍板，不是待办）。
- game-cs/ 只建 4.8 的三个文件：不写任何游戏功能或场景、不进 Gams.sln、不执行构建、不打开任何编辑器。
- 不改任何 .cs 逻辑（除 4.5 的 namespace 一行）；不修 xUnit2013 警告；不删不增任何测试。
- 不改 `game/` 内任何文件内容（只挪位置）；不改 DESIGN.md / GAME.md / 故事内容。
- 不重命名 QiCycle.* 命名空间（除 4.5）；不引入新 NuGet 包；不加新目录、新脚本、新文档。
- **不「修」世界局的 FAIL、不「修」cow_shed_patch 导入报错、不刷新 README 之外的任何数字**——照原样，留给用户决定。
- 不推送远端（只做本地提交）。

## 7. 完成动作

1. 验收全过后，单次提交（建议信息）：
   `仓库分层：游戏入 game/、立 C# 空壳 game-cs/，lab 拆 QiCycle/SimRunner/Tests——规则零改动，210 项全绿，基线逐字节一致`
2. 在本文档末尾追加「验收记录」小节：日期、各项验收结果、提交哈希。本文档保留为重构记录。

---

## 附：迁移前实测事实（2026-12-23，HEAD 3a03b25）

- 测试套件：**210 通过 / 0 失败 / 0 跳过**，约 4 分钟（README 旧文「184 项」已过时）
- 世界局默认（种子 7，20 万息）：约 8 秒，**退出码 1**，输出含 `[FAIL]`：云都口粮断流、云都天梯无人攀、上行链断流（镇→市 0）、全图流量失衡 3.75 缕/息——**迁移动机之外的既有状态**
- 确定性：20k 息短局两次运行输出逐字节一致（整数账 + splitmix64，无时间戳输出）——「逐字节 diff」验收成立的前提
- 源码纯净度：lab/src 下零 Console 调用、零计时——拆分后 Core「物理无输出」成立
- Godot 冒烟（`--quit-after 120`）：退出码 0；含 `cow_shed_patch.webp` 导入缓存报错（源文件存在于 assets/river/，属 .godot 缓存态，非缺文件）
- game-cs/ 空壳的 Godot.NET.Sdk 版本与 TFM **未验证**（本机只有标准版 Godot，打不开 .NET 工程）——对齐步骤与 TFM 风险见 4.8

---

## 验收记录（2026-12-23 执行）

**基准 HEAD**：`3a03b25` → 迁移提交：本记录所在提交（单次提交，未推送远端）。

| 验收项 | 结果 |
| --- | --- |
| 5.1 测试 | ✅ 失败 0 · 通过 210 · 跳过 0（与基线一致；sln 自动发现 QiCycle.Tests） |
| 5.2 世界局逐字节 | ✅ diff 无输出；exit=1（FAIL 照录：云都口粮断流/天梯无人攀/上行链断流/流量失衡 3.75） |
| 5.3 扫局逐字节 | ✅ diff 无输出；exit=1 |
| 5.4 Godot 冒烟 | ✅ exit=0；报错集合逐字节一致（cow_shed_patch.webp 导入缓存报错 3 条，照录不修） |
| 5.5 git 历史未断 | ✅ `git log --follow QiCycle/src/Domain/Common/Qi.cs` 追到 `41acda5`（迁移前） |
| 5.6 结构与纯净 | ✅ 根下 game/ game-cs/ Gams.sln QiCycle/ QiCycle.SimRunner/ QiCycle.Tests/ ＋文档；lab/ 不存在；QiCycle.csproj 的 PackageReference 计数 0 |
| 5.7 game-cs 空壳 | ✅ 三文件齐、ProjectReference 有、`grep -c game-cs Gams.sln` = 0（未进 sln、未构建、未打开） |

**执行偏差（4 处，均已验证不影响验收）**：

1. `dotnet --version` 实测 **10.0.301**（文档附注记 10.0.404）——同为 10.x，全部命令行为一致；
2. `godot` 不在当前 shell 的 PATH（二进制就在文档所指的 `/usr/local/bin/godot` → Godot.app）——改用绝对路径执行，冒烟结果与文档一致；
3. `dotnet new sln` 在 .NET 10 默认生成 **Gams.slnx**（新 XML 格式）——按第 3 节目标结构以 `--format sln` 重建为传统 **Gams.sln**；
4. WorldBridge.cs 文档示例的 `typeof(QiCycle.Domain.World)` 类型不存在（笔误——`World` 类在 `QiCycle.Domain` 命名空间）——按文档意图（打印 Core 程序集名）改用真实公开类型 `QiCycle.Domain.Wilds.WildsWorld`。

既有问题照原样保留（未顺手修）：世界局 FAIL、cow_shed_patch.webp 导入缓存报错、DESIGN.md 数值总表中的 `lab/src/...` 旧路径字样（文档第 6 节划定不改 DESIGN.md——下次改数值时同步）。
