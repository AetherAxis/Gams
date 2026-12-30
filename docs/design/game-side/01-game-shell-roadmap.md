# game-cs 成长路线（Shell 路线图 · 供后续 agent 接力）

> 拍板（2026-12-30）：**只留 game-cs 为游戏本体**（Demo2D/Demo3D 的资产与相机经验并入后退役）；
> 玩家—世界对接按 [00-player-world-binding.md](00-player-world-binding.md)（tick 在场暂停·远征一息·
> 宿营推 12 息·a 档 NPC 纯背景）。本文给「先像游戏、核心逻辑慢慢理」的成长序列与接手指引。

---

## 1. UI 架构（Shell v1 起）

```
GameShell（根控件——常驻）
├── HUD（顶栏）：年份 · 灵晶 · 随身灵气 · 血气 · 战力 · 菜单（百科）
├── WorldView（中央·可替换）：v1＝地点面板（坊市/猎林/宿营）；v2+＝真场景
│     坊市 → 打开 ShopPanel（商店＝地点触发，不是常驻——Dota 野外商店式）
│     猎林 → 远征动作（采草/看兽/猎杀——各耗一息）
│     宿营 → 推 12 息（一夜：蕴藏到账/市场成交/兽袭/世界播报）
└── Panels（模态浮层）：
      InventoryPanel（TAB 键）：背包（灵晶/灵气/丹药）＋ 合成配方表
        （content/recipes.yaml 全 43 方——生存游戏式配方列表；v1 只展示，
          实操合成在丹房/器坊工坊切片接 CraftPill/CraftByRecipe）
      ShopPanel（坊市触发）：丹架列表（名/价/量）＋买入＋寄售状态
      GuideBrowser（菜单进·全屏可回）——百科降级为参考书
输入：TAB＝背包开合 · Esc＝关浮层 · 鼠标点地点/动作
```

**世界视图是可替换槽**：v1 用按钮面板占位；未来 HD-2D 场景（2D sprite＋3D 小倾角＋光照烘焙）
替换 WorldView 即可，HUD/面板/WorldHost 逻辑不动。

## 2. 逻辑层（已就绪·勿重写）

- `World/WorldHost.cs`：持 `WildsSimSession`（QiCycle Application 内嵌会话）；
  开局预推至**第 200 年丰水期**（2400 息·钱包 75 万·丹架已备——天地钱包吃空-回血周期里
  选丰水点开局，吃空期资源冻结是世界的真实 hardship 不是 bug）；
  远征＝`BeginTick→玩家回合→EndTick`（息内先手——暂停世界里息间残渣被 NPC 剥净，
  玩家必须入息内行动）；宿营＝`StepTicks(12)`。
- 玩家动作全部走 QiCycle 公共 API（对接白名单见 00 文档）——与 NPC 同一套规则。
- 死亡流：兽噬/夜袭→死则袋律→「转世重开」（世界不重置）。

## 3. 成长序列（每步一验收：dotnet test 全绿＋godot-mono --headless 冒烟＋恒等误差 0）

| 步 | 内容 | 备注 |
|---|---|---|
| v1（已落） | Shell 骨架：HUD＋地点面板＋TAB 背包/配方＋坊市商店＋宿营＋远征动作 | 占位 UI |
| v2 | 采/猎的反馈循环打磨：兽情面板、战利品入包播报、蕴藏进度条；**开局预推异步化**（2400 息同步预推 ≈ 100 秒——需加载态/后台线程） | — |
| v3 | **场景化**：WorldView 换 2D 俯视占位场景（TileMap＋LPC sprite 行走——Demo2D 资产并入） | Demo2D 退役点 |
| v4 | **HD-2D**：3D 小倾角正交＋sprite billboard＋光照烘焙（Demo3D 相机经验并入） | Demo3D 退役点；核显 gl_compatibility·不押后处理 |
| v5 | 工坊切片：丹房/器坊实操合成（CraftPill/CraftByRecipe·学费照烧）＋TAB 配方表接实操 | — |
| v6 | 田与社：下种/收成/夺田/雇佃/附庸/决斗（Society 系列） | — |
| v7 | 存档（世界快照序列化）＋主菜单 | — |
| v8 | 挖盖据点（卷二挖盖细则）＋传闻 ticker（事件流演出 b 档） | — |

## 4. 接手指引（未来 agent 读这段）

- **文件地图**：`game-cs/Main.cs`（启动）· `game-cs/UI/GameShell.cs`（外壳）·
  `game-cs/World/WorldHost.cs`（世界宿主·唯一逻辑层）· `game-cs/Content/`（内容包门面＋百科）。
- **不要**：在 Godot 侧写规则（宪法：业务规则只在 QiCycle）；重做 WorldHost；
  改 QiCycle Domain（除非走实验室先行流程）。
- **验收**：`dotnet test`（仓库根·187 项）；`cd game-cs && godot-mono --headless --path . --quit-after 120`
  （注意用 **godot-mono**——裸 godot 是非 mono 版载不了 C#）；游戏内「核账」按钮恒等误差恒 0。
- **内容改动**：只改 `content/*.yaml`（正本·C# 与百科同读）。
- **经济节奏已知项**：寄售 FIFO 队列长（玩家新寄野粟回款以年计）——玩家早期经济走
  「采草养战力→猎兽」；寄售回款与商店定价的玩家侧节奏是 v2 的调参课题（勿动领域规则）。
- **美术上限**：Intel 核显 gl_compatibility——氛围靠光照烘焙与构图，DOF/bloom 是奢求；
  占位美术先行，HD-2D 化在 v4。
