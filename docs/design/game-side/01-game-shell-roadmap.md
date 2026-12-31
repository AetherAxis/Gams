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
日志：右侧 320px 专用侧栏（标题 + 滚动 RichTextLabel·可「收起」只留右缘「日志」小按钮；
     3D 正交相机随侧栏宽度水平偏移 HOffset，让世界视野中心落在剩余画面中央；不再用底部覆盖层压画面）
```

**世界视图是可替换槽**：v1 用按钮面板占位；未来 HD-2D 场景（2D sprite＋3D 小倾角＋光照烘焙）
替换 WorldView 即可，HUD/面板/WorldHost 逻辑不动。

## 2. 逻辑层（已就绪·勿重写）

- `World/WorldHost.cs`：持 `WildsSimSession`（QiCycle Application 内嵌会话）；
  开局预推至**第 18 年**（220 息·约 2 秒·坊市第 6 年已立、三社第 6/13/17 年涌现、
  25/30 灵田有主、丹架成形；停息时世界仍有一头游兽〔蕴灵 1100〕→ 荒野可见妖兽。
  2026-12-30 由第 20 年 240 息改为 220 息：第 20 年停息世界兽栏被众修剥空，
  玩家进荒野看不到妖兽；再早由第 200 年 2400 息缩短：预演约 80 秒且卡；
  要改 `PreRunTicks` 须 bump `SaveSystem.CurrentVersion`·现为 3）；
  预演走后台线程（`StartPreRunBackground`）、主菜单期间预热 `_warmHost`——点开始新游戏
  若已就绪直接进场；远征＝`BeginTick→玩家回合→EndTick`（息内先手——暂停世界里息间残渣被 NPC 剥净，
  玩家必须入息内行动）；宿营＝`StepTicks(12)`。
- 玩家动作全部走 QiCycle 公共 API（对接白名单见 00 文档）——与 NPC 同一套规则。
- 死亡流：兽噬/夜袭→死则袋律→「转世重开」（世界不重置）。

## 3. 成长序列（每步一验收：dotnet test 全绿＋godot-mono --headless 冒烟＋恒等误差 0）

| 步 | 内容 | 备注 |
|---|---|---|
| v1（已落） | Shell 骨架：HUD＋地点面板＋TAB 背包/配方＋坊市商店＋宿营＋远征动作 | 占位 UI（`dc1fa44`） |
| v2（已落） | 开局预推异步化：PreRunStep 分片＋加载层进度条（兽情汇报/战利品日志播报已有；独立蕴藏进度条未做）。2026-12-30 改：预演缩短到 18 年（220 息）＋后台线程预演＋主菜单预热，新游戏基本直接进场（不再每帧阻塞卡顿） | `3ed550d` |
| v3（已落） | **场景化**：2D 俯视 TileMap＋LPC 行走＋四地图（聚居地/药园/矿山/荒野） | `e56ccb0`；Demo2D 退役 |
| v4（已落） | **HD-2D**：3D 小倾角正交＋sprite billboard＋光照＋F 键 2D/3D 切换 | `bdfb442`；Demo3D 退役。2026-12-30 HD-2D 观感升级：程序化像素地表（草地/灵田垄沟/土路/矿岩）＋outside/plants 图集真像素树/灌木/樱树/市集棚＋地面软阴影＋外围森林＋暖阳/冷环境光＋暗角；`World/Hd2DArt.cs` |
| v5（已落） | 工坊切片：丹房/器坊/阵坊三路合炼面板（CraftPill/CraftGood/CraftArray）＋地标 E 交互 | `059feea` |
| v6（已落） | 田与社：FarmPanel（下种/收成/夺田/雇佃/退佃）＋SocietyPanel（投靠/请辞/决斗）＋聚居地灵田/议事地标与药园 E 交互 | 全部走 FarmPlot/WildsWorld 公共 API |
| v7（已落） | 主菜单（开始新游戏/继续读档/返回当前世界/退出）＋确定性重放存档：`World/SaveGame.cs`（`user://savegame.json`＝种子＋玩家行动日志）；读档＝预推＋重放行动还原全部世界账（不序列化 WildsWorld 内部态） | 改模拟规则须 bump `SaveSystem.CurrentVersion`（2026-12-30 预演改为 220 息已 bump 到 3——旧档作废）；HUD 加「存档」「主菜单」 |
| v8（部分已落） | **传闻 ticker**：领域事件只读出口（`WildsSteadySim.Session.tickerEvents`——逐息排水顺带录一份，不入统计/不扰 A/B）→ `WorldHost.DrainRumors` 翻成传闻行 → `GameShell` 右上角滚播（4 秒一条）；另补服丹入口（背包〔服下一粒〕→ `EatPillFromBag`、坊市〔买血气丹/口粮丹·即服〕）。2026-12-30 荒野可见性修复：野草/妖兽改为程序化像素图（`Hd2DArt.HerbTexture/BeastTexture`）＋名称/蓄灵标签＋保证初始镜头内的落点（`NearHerbCells/NearBeastCells`，占位格不刷布景）＋荒野兽径「环顾兽情」入口；野草全株可交互（入息长一息，蓄满 100 缕可采）。**挖盖据点待做**（Domain 尚未建模房子——需实验室先行） | — |
| v9（已落·2026-12-31） | **矿路**（冷启动五路第三路）：矿山图交互——在役矿洞 1~6 情报位（标签＝世界账·工晶/丰度/熟度，E 开 MinePanel）＋「可掘之处」自掘矿洞（`World.OpenMine`·同 sim 新拓轮换·无 NPC 席位绑定——在役洞年满被在役矿工「谁采归谁」先采，投彼为他人作嫁）＋ MinePanel（徒手投工 `InvestLabour`/投晶下井 `InvestStone`/年满采掘 `HarvestAll`——与 NPC 矿工同一套 API）；配套「采幼草自留」（`World.GatherHerb` 整株全额入体——矿路攒工本前置·幼草本不可寄售）；全部进 v7 行动日志（`digmine/mine_labour/mine_stone/mine_harvest/gather_self`）可重放；SelfTest 矿段（自留攒本→掘→投→宿营一年→采掘 40 灵晶→读档比对矿账） | `game-cs/UI/MinePanel.cs`；`WorldView3D/WorldView.SpawnMineInteractables`＋`RefreshMineEntities`（玩家原地不动）；`MapsData.NpcMineCells/DigCells` |
| v10（已落·2026-12-31） | **野采节律＋草甸＋成株提示**（实验室先行·一条一测）：荒·一·采【一岁一采】入领域（`WildsRules.WildGatherCooldownTicks=12`·`Cultivator.LastWildGatherTick`——真采〔tally〕每人采一株后 12 息冷却，与田一年一熟/矿一年一采同拍·防一人竭泽而渔；系统过手 tally=false 不受此律）；**原生草甸**（从零开局满株成株·session 级经 SpawnWildResource 过手——稳态局不铺）；游戏侧镜像：冷却前置闸不耗息（「草息未定」文案）＋兽情报告附草情（成株/将熟株数）＋成株金环（3D 发光地环/2D 脉动圆环——野外采集目标标识）；**存档版本 bump 3→4**（散修采集节律收紧·同种子世界推导改变，旧档作废） | 领域 3 测入 `StageWildsTests.cs`（190 项全绿）；实测：第 18 年草数均衡 25 株不变（真闸是破土节律不是上限）、从零局 60 息人 54/田 15/矿 12 工——草甸冷启动成立 |
| v11（已落·2026-12-31） | **渔路**（冷启动五路第四路·纯游戏侧·零领域改动）：药园鱼泽水畔（地图新地标＋水面视觉：3D 蓝盘低粗造度高光/2D PondMarker 蓝盘微澜）＋ FishPanel（`CastRod` 下竿·野钓入泽——鱼汛七季一至〔与 NPC 渔户同一条确定性公式 (季+序号)%7·镜像 15% 成数·重放安全〕·潭满不钓；`SlaughterFish` 捞大留小——220 缸入体·留种不断）；**竭泽自惩**内置（潭容 16＋蕴灵帽 1200＋留一尾——贪捞到 1 尾引擎自毁，不需另立冷却）；行动日志 `fish_cast/fish_slaughter` 可重放 | 与 NPC 渔户同一套 API：`FishPond.AddWildFish/SlaughterOne`；宰得之肉暂自用养气（换灵晶待 ⬜① 坊市玩家侧卖）；SelfTest 渔段（潭 4 尾 240 缕→宰 220 入体余 3 尾 36 缕——逐笔守恒） |
| v12（已落·2026-12-31） | **坊市玩家侧卖**（⬜① 主体）：ShopPanel 重制（替代 GameShell 内联占位——旧 LineEdit 手输丹名退役）——①丹架买入点选列表＋快捷即服两键；②**寄售卖出**（`SellGoodsOrConsignInUnits`——与 NPC 卖货同一条路·随身灵气折货品上架·平价 1 缕＝1 灵晶·全原料谱按族列行·仓满禁用·「寄售 1/全部寄售」双键）；③**寄售在途**（`ChiefMarket.ConsignedStrandsOf` 新只读读数〔照 CraftDebtOf 先例〕——人各读各的 FIFO 批次）；行动日志 `sell_goods`（A=数量·S=品种）可重放；即时事务不耗息 | 领域仅加只读访问器（读数断言并入既有市六测试·190 项全绿）；实测：灵米仓 0→寄售即成、野粟仓 1500/1500 满仓禁用（FIFO 长队现状即提示）；挂单（喊价撮合）仍 ⬜——NPC 粮单撮合是既有域机制，玩家侧挂单待拍板 |
| v13（已落·2026-12-31） | **道途页**（只读参考书·HUD「道途」进）：从凡体到金丹的九道门阶梯——UNLOCKS 阶梯的游戏内镜像。①「你的位置」实时算（`WorldHost.DaoPosition`：凡体/境界层＋下一道门缺什么——门丹/对口丹的架上实况与价·灵根倍率·五路钱从哪来）；②门前两阶（旷野五路/开脉三门 A买服 B自炼 C血气过渡——蒸馏自 UNLOCKS 第 0/1 层）；③境界阶梯（content 正本现场读：层段对口/子门/大门参数＋`PillLiveText` 架上实况）；④未来境界（元婴/化神/炼虚一行）；**不立任务不设脚本**（靠涌现不靠预设——只照给你看，路由玩家走）；GameContent 补 `StageRow` 结构化层段 | `game-cs/UI/DaoPanel.cs`；SelfTest 位置读数检查（32 项）；把「一堆按钮」变「一条修行路」的观感质变——后续悬赏榜/四境/据点天然挂载点 |

## 4. 接手指引（未来 agent 读这段）

- **文件地图**：`game-cs/Main.cs`（启动）· `game-cs/UI/GameShell.cs`（外壳）·
  `game-cs/World/WorldHost.cs`（世界宿主·唯一逻辑层）· `game-cs/Content/`（内容包门面＋百科）·
  `game-cs/UI/FarmPanel.cs`（v6 灵田）· `game-cs/UI/SocietyPanel.cs`（v6 议事：投靠/请辞/决斗）·
  `game-cs/UI/CraftPanel.cs`（v5 工坊）· `game-cs/UI/MinePanel.cs`（v9 矿山）·
  `game-cs/UI/FishPanel.cs`（v11 鱼泽）· `game-cs/UI/ShopPanel.cs`（v12 坊市）·
  `game-cs/UI/DaoPanel.cs`（v13 道途）·
  `game-cs/UI/WorldView.cs`（2D）· `WorldView3D.cs`（HD-2D）·
  `game-cs/World/SaveGame.cs`（v7 存档·种子＋行动日志重放）。
- **不要**：在 Godot 侧写规则（宪法：业务规则只在 QiCycle）；重做 WorldHost；
  改 QiCycle Domain（除非走实验室先行流程）。
- **验收**：一键 `tools/verify.sh`（编译 game-cs → `dotnet test` 187 项 → 无头冒烟 exit 0＋恒等误差 0
  → `-- --selftest` 无头自检：新开局/采/兽情/宿营/传闻/买丹/合炼/服药/灵田/社/存档读档逐项比对/续玩）。
  单独跑：`cd game-cs && /usr/local/bin/godot-mono --headless --path . --quit-after 120`（冒烟）·
  `… --headless --path . -- --selftest`（自检，ALL PASS 退出码 0）。注意本机 dotnet 用
  `/usr/local/share/dotnet/dotnet`（~/.dotnet 的 SDK9 编不了 net10）；Godot 必须 **godot-mono**。
  游戏内「核账」按钮恒等误差恒 0（注意 `World.Audit()` 会结算挂账废料——已作为 `audit` 行动记入存档日志）。
- **内容改动**：只改 `content/*.yaml`（正本·C# 与百科同读）。
- **经济节奏已知项**：寄售 FIFO 队列长（玩家新寄野粟回款以年计）——玩家早期经济走
  「采草养战力→猎兽」；寄售回款与商店定价的玩家侧节奏是 v2 的调参课题（勿动领域规则）。
  v9 矿路补充：自掘矿洞不设开洞成本（Domain 口径——矿是零灵气容器、产出全看投工，
  资本即上限）；玩家绕过矿工席位的在册投放闸（MoneySupplyTarget 只约束 NPC）——
  若实测玩家侧铸币过快，调参走实验室（如开洞耗料），勿在 game-cs 侧私设规则。
- **美术上限**：Intel 核显 gl_compatibility——氛围靠光照烘焙与构图，DOF/bloom 是奢求；
  占位美术先行，HD-2D 化在 v4。
