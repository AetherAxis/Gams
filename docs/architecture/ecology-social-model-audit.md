# Gams 生态与社会统一模型 · 现有代码审计（Phase 0）

> 依据：《Gams 生态系统与修仙社会统一模型 Agent 架构升级任务书 v1.0》（用户提出）。
> 纪律：**只读审计，本阶段未改任何业务代码**。正本优先级沿用仓库惯例（见
> `docs/design/potential-flow/00-agent-brief-v2.md` §1.1）：DESIGN.md > content/*.yaml >
> QiCycle 代码 > QiCycle.Tests > QiCycle.SimRunner。
> 状态标记：✅已实现 · ◐部分实现 · ⬜未实现 · ✗与任务书/规格冲突 · ⊘有意排除（用户拍板）。
> 实测基线（2026-12-29）：`dotnet test` **182 项全绿**（400ms）；工作树干净（HEAD `e0706ca`）。

---

## 0. 结论摘要

**任务书设想的是一次「从无到有的架构升级」，而仓库现状是「模型已基本建成、且多处比任务书更严」。**
核心八条设定（灵草妖兽直吸天地灵气、无食物链、修士只能炼化载体、供养关系涌现、
灵气守恒、账本、无固定剧本、NPC 与玩家统一规则入口）中，六条已是仓库宪法并逐息实测
（DESIGN.md 卷一「七条铁律」＋恒等式审计误差恒为 0）。**推倒式重构没有必要也不被允许**（任务书
十三、禁止事项第 1 条）。

真正有必要动的是 **4 处实锤问题**（详见 §7 与实施计划文档）：

| # | 问题 | 性质 | 证据 |
|---|------|------|------|
| A1 | `DrawForWork`：钱包→修士**直通**的「劳动产出」通道，6 处生产调用 | ✗ 唯一违反铁律 2 之字面的路径 | `WildsWorld.Core.cs:174-187`；调用点见 §4.1 |
| A2 | 三社义仓规则整个住在 Application 层，直调修士 internal 挪灵晶 | 架构纪律（SimRunner 不得拥有领域规则） | `WildsSteadySim.Society.cs:89-198`（直调点 :144-190） |
| A3 | Ledger 七个零调用死科目（旧阶梯世界/上行交易残迹） | 死代码 | `Ledger.cs:51-96`，全库 grep 零调用 |
| A4 | 吸灵钳制逻辑五处近似重复实现（草/来兽/栏/泽/野钓） | 重复实现 | 见 §3.4 |

另有 2 处文案性偏差（GenesisWallet「每区一份」v12 旧文案 vs 一世界一钱包；ecology.yaml
qi 字段为自由文本、机体数值在 C# 常量——附录B 已承认此分工，仅换皮愿景下才需入 yaml）。

---

## 1. 事实基线

- **结构**：`QiCycle/`（Domain 领域规则＋Application 模拟编排）·`QiCycle.SimRunner/`
  （**57 行纯壳**，Program.cs 只解析参数并调 `WildsSteadySim.Run`——不存在业务规则）·
  `QiCycle.Tests/`（一条一测）·`content/`（五 yaml 唯一内容正本，C# 与游戏内百科同读，
  `StageWikiSyncTests` 守卫包不变量）·`game-cs/`（Godot.NET 引用 QiCycle 的试验场）·
  `Godot/`（纯视觉 demo，无业务规则）。
- **守恒基线**：整数缕账（`Qi.cs`——「分毫不差」，误差断言精确 `== 0`）；世界局每息核
  `Audit().IdentityError`（`WildsSteadySim.cs:519-522`）；3000/5000 年长局守恒误差峰值 0
  （DESIGN.md 附录C）。
- **领域事件**：`Domain/Events/WildsEvents.cs` 已有破土/来兽/杀兽/噬人/坐化/袋律/夺田等事件；
  吸灵只记 Ledger 不发事件（现状即如此，非缺陷）。

## 2. 任务书「一、核心设定」八条对照

| 任务书设定 | 状态 | 证据 |
|---|---|---|
| 1 灵草直接吸环境灵气 | ✅ | `SlowIntake`（Ecology.cs:469-480）：逐息自钱包抽、钳品阶容量、钳余额、微余数累加 |
| 2 妖兽直接吸环境灵气 | ✅（建模差异） | 来兽一次性自钱包划入（`BeastArrives` Ecology.cs:405-417，RecordDraw「游兽」）；妖兽**无逐息吐纳**——设计拍板「兽不吐纳，只是荒野里的蕴灵行走者」（WildsRules.cs:109） |
| 3 无食物链（妖兽不吃草不捕食） | ✅ | 全库 grep 无 feed/prey/predat 实现；妖兽攻击目标只在 `_mortals` 里选（Ecology.cs:451-467）；唯一 `Feed` 是兽栏饲料（BeastPen.cs:154，自钱包非灵草） |
| 4 修士不能直接吸天地灵气 | ✗ 一处例外 | 修为增长全部经载体炼化（§4.2）；但 `DrawForWork` 钱包→修士直付（§4.1） |
| 5 修士须经载体获得灵气 | ✅（除 A1） | 摄取入口全在聚合根 `WildsWorld.EatPill/EatRawHerb`（Growth.cs:54-133），损耗归钱包记账 |
| 6-7 境界间供养/支配关系 | ✅（涌现式） | 附庸岁贡/佃五主五/义仓抽成/夺田/劫修——全部按**实力与产权**动态形成，非按境界硬编码（§5.2） |
| 8 社会无固定剧本、逐步涌现 | ✅ | 卷六「不立税、无册无授予」；3000 年长局社会形态随人口/钱包周期盛衰（附录C） |

## 3. 生态侧审计（任务书第二章/第四阶段）

### 3.1 灵气生物模型总表（任务书 §4.2）

| 能力 | 状态 | 现状 |
|---|---|---|
| QiStorage | ◐ 分散 | `WildsCarrier.Stored`（草/兽共用，WildsRules.cs:122）、`PenBeast.Stored`、`WildFish.Stored`、`FishPond.FishStored`、`PlotCrop.SeedStrands`、`ShaftStone.SeedStrands`——6 处各自为政，无统一接口 |
| QiCapacity | ◐ 分散 | 四套上限表（CarrierCaps/RiceCaps/FishCaps GradeRules.cs:20-26、FishPond.QiCap、种苗+改土 FarmPlot.cs:34）——语义同「钳吸灵」按类别分散 |
| QiAbsorption | ◐ 五处重复 | 见 §3.4 |
| Growth | ◐ | 载体侧 Grow＝Stored+=（无阶段）；真正的生长期在田作季长（FarmPlot.cs:43-57） |
| Reproduction | ◐ | 鱼泽繁殖✅（FishPond.cs:87-93，条数翻倍不添缕）；野草＝天降破土非亲本繁殖（Core.cs:264-270）；妖兽不繁殖——种群由来兽节律+兽潮调节 |
| Lifespan | ⬜（载体侧） | 载体无年龄字段；只有修士有寿元。**判定：不需要补**（见 §8 不做清单） |
| Mortality | ◐ | 妖兽仅被猎杀/非死亡移除（遁走蕴灵归天）；植物无死亡路径；无饿死——与「无食物链」自洽 |
| Harvestability | ✅ | GatherHerb/HarvestAll/SlaughterOne/LootBeastDrops 等多入口，皆按设施专用方法 |
| Quality | ✅ | 品阶 grade（70/25/5 掷、改土推升、价格溢价） |

### 3.2 环境竞争（任务书 §4.4）

- **同一有限池**：草/来兽/栏/泽/田增益/矿增益全部取自**同一个** GenesisWallet（Core.cs:112）。
  无 Region 类（grep 零命中）——任务书的「区域 A AmbientQi」在本仓库不存在多池分账，只有
  **地点禀赋**（WildsSiteRules：每地参数化草节律/兽压，WildsRules.cs:69-105），不分账。
- **分配规则（现行）＝先到先得＋底线保护区**：栏/泽在钱包 <2000 缕停止吸灵
  （`WalletFloorForIntake`，BeastPen.cs:28-29、FishPond.cs:17——「兽先饿田后荒」）；草无底线
  照吸；田/矿只在收成时钳余额；应用层采集留 +500~1000 缕余量（Roles.cs:686、729）。
  同一 seed 确定性复现（同段多兽掷数轮出已修过 UtcNow 确定性 bug）。
- **判定**：确定性、可测试、可复现——任务书 §4.4 的验收实质满足；顺序敏感是事实但当前由
  底线与余量保护。**不建比例分配算法**，把现行规则写进 DESIGN 即可（见计划 R5）。

### 3.3 妖兽死亡结算（任务书 §八）

杀兽即分解（Ecology.cs:220-252）：`beast.TakeAll()` 整笔取出 → 按掉落表逐项易主给猎手
（`LootBeastDrops` :427-445，budget 递减、妖丹 20% 掷）→ 余额「杀兽即吞」蕴藏炼化
（层段折扣，折扣部分 `_wallet.Receive` 归天 :238-241）→ 兽舔袋直给毙兽者。**无独立尸体实体、
无重复记账**——材料＋吞入＋散佚＝兽躯蕴灵，一笔 `RecordTransfer("游兽")` 整额对应。
噬人增长钳容量、溢出归天（:356-368）。遁走/迷失/破困＝TakeAll 后全额归天。✅

### 3.4 吸灵实现重复度（→ 重构项 A4）

同一「钳容量＋钳余额（±底线）」模式存在 **5 处独立实现**：
`SlowIntake`（草，Ecology.cs:469）/`BeastArrives`（来兽一次性，Ecology.cs:405）/
`BeastPen.EvolveOneTick`（BeastPen.cs:169-192）/`FishPond.EvolveOneTick`（FishPond.cs:72-94）/
`WildFishery.EvolveOneTick`（WildFishery.cs:99-117）；微余数累加器 `AccumulateIntake`
**两份拷贝**（WildsRules.cs:148、WildFishery.cs:37）。数据容器层面草/兽已共用 `WildsCarrier`。

### 3.5 五设施在灵气流中的角色

| 设施 | 角色 | 备注 |
|---|---|---|
| FarmPlot 灵田 | **容器非载体**（FarmPlot.cs:42「田只是容器」） | 种苗占盘（farmSeed）、年增益自钱包；播种＝农夫自付（Plant :166） |
| StoneMine 矿 | 容器非载体 | 投工人→矿易主＋年增益自钱包；产出灵晶/灵石实物 |
| BeastPen 兽栏 | **载体**（栏中逐息吸灵） | 灵牛＝零蕴灵过手管道（吸 2 转 2 灵粪） |
| FishPond 鱼泽 | 载体 | 季末繁殖；宰 220/尾 |
| WildFishery 野钓泽 | 独立聚合根·**私有钱包** | 不接世界钱包；世界局实际用 FishPond（Roles.cs:629 注释），仅测试使用（StageBeastPenTests:77）——定位需说明 |

### 3.6 ecology.yaml 结构

四段（flora 1/fauna 12/crops 7/livestock 2）；C# 只消费 fauna 带 drops 者（BeastCatalog.cs:32-36）；
qi 字段是**自由文本**（如「蕴灵 ≈800 缕（＝掉落合计）」），机体数值全在 C# 规则常量（附录B
索引承认此分工）。掉落合计由 drops 数值派生（BeastCatalog.QiOf :52-58），兽躯蕴灵守恒由
`StageWikiSyncTests` 断言（200/800/1400）。

## 4. 修士侧审计（任务书第五章）

### 4.1 灵气/修为入账路径穷举（→ 冲突项 A1）

修士账户只有两格：`Qi`（随身）与 `Invested`（修为），setter 全 private（Cultivator.cs:32-47）。
全部入账路径中，**除下表末行外全部经载体**：

| 路径 | 入口 | 灵气来源 |
|---|---|---|
| 采野草 | GatherHerb（Ecology.cs:69-85） | 草载体（草自钱包吸的）·整株易主 |
| 杀兽即吞/分解 | AttackTarget→Absorb/LootBeastDrops | 兽躯蕴灵·折扣归天 |
| 吃丹/吃生药 | WildsWorld.EatPill/EatRawHerb（Growth.cs:54-133） | 丹/药载体·损耗 RecordDeposit 归天 |
| 碎灵晶/灵石 | CrushStones/CrushLingShi | 枚数账换缕账·RecordCrush |
| 炼魂/决斗/宰取/收成 | RefineSoul/Duel/SlaughterOne/HarvestAll | 幡魂/败者/鱼群/田（种苗+增益） |
| **劳动产出直通** | **DrawForWork（Core.cs:174-187）** | **钱包→修士体内，不经任何载体** |

`DrawForWork` 的 6 处生产调用：矿脉副产/符材采集（Roles.cs:692）、高阶定向采药
（Roles.cs:732，筑基采药律）、药田/新田安家种本×3（WildsSteadySim.cs:164/166/434）；
另有测试后门 `EndowForTest`（Core.cs:190）。语义上是「钱包→人→（立刻寄售/下种）」，
人以随身灵气当了过手管道——**终态是合法载体（市场寄售品/田种苗），但中间跳过了载体阶段**，
与铁律 2「修士无一例外只能炼化载体」字面冲突，也是任务书 §5.1 明令禁止的唯一现存路径
（DESIGN 卷二「野药与守护兽 ⬜ 待小步重做」正是同一处欠账）。

### 4.2 摄取与炼化（任务书 §5.2）

统一编排入口在聚合根：`WildsWorld.EatPill/EatRawHerb` 负责「校验段位→调 Cultivator 摄取→
损耗送回钱包并记账」；`Cultivator.Digest.cs` 是账户内部操作集（蕴藏 `_digesting`、按丹名溯源
的 `_pillQi`、Refine/Dissipate、灵晶账、坐化/转世）。**对口径之严超出任务书要求**：
层进灵气须「对口气」且每缕可溯源（DESIGN.md:178-182）——载体合法性是缕级强制的。

### 4.3 炼丹结算（任务书 §八）

合炼守恒：成品蕴灵＝Σ料（ChiefMarket.Craft.cs:112-114）；炉制损耗/学习失败全挂 `_craftWaste`
归天（Craft.cs:226-272、Commerce.cs:189-201）；工费溢价只在灵晶挂价（枚数账）。✅

### 4.4 生存消耗

修士**不会饿死**：无 Hunger/维生机制（「凡人吃饭线不引入」2026-12-28 用户拍板，DESIGN
修炼丹改名批②）。死因四种（寿尽/兽噬/劫杀/决斗）。⊘ 有意排除——任务书 §6.4「扣除自身生存
需求」在本仓库以「对口丹供给＋人口水位律」表达，不建吃饭机制。

## 5. 社会侧审计（任务书第六章）

### 5.1 已存在的社会关系穷举

| 关系 | 机制 | 形成条件 | 终止 | 证据 |
|---|---|---|---|---|
| 占有（田·一） | 下种即占 | 无主田播种 | 身死/被夺 | FarmPlot.cs:153-173 |
| 夺田（田·二/六） | 实力高者胜·夺产不夺命 | 随时挑战/岁首两成线 | — | Society.cs:51-69、343-351 |
| 人死田荒（田·三） | 田归无主池 | 持有者死亡 | — | FarmPlot.cs:211-235 |
| 事实首领（田·四） | 田最多者·只带风险（兽冲） | 涌现 | 田易主 | Society.cs:27-44 |
| 雇佃（田·五） | 收成五五分账·佃约随田 | 在位者雇同地人 | 换佃/田易主 | FarmPlot.cs:192-208；Production.cs:150-167 |
| 决斗 | 实力高者胜·败者尽归胜者 | 任何两人同地 | 一方死 | Society.cs:109-160 |
| 劫修 | 只抢储物袋·理性挑肥 | 主动 Ambush | 一方死 | Society.cs:169-244 |
| 附庸 | 岁贡一成（封顶 1000）＋人祸互保三成 | 自愿投靠·一人一主 | 请辞零残留/主亡自散 | Society.cs:246-336 |
| 坊市 | 纯交易·不持灵晶不抽成 | 立市验资 | 常开 | ChiefMarket.cs:50-61 |
| 聚落互保 | 兽袭时同地最强者出力 | 地点禀赋 | — | Ecology.cs:210-218 |
| 三社义仓 | 会费抽成→悬赏→周济·当年回流 | 成员/身家门槛 | — | **Application 层**（WildsSteadySim.Society.cs:89-198）→ 重构项 A2 |
| 学艺/垫笔欠账 | 匠人记欠·收入优先扣还 | 炼制失败/赊领 | 还清/人殁债清 | ChiefMarket.cs:127-130、559-583 |

任务书 §6.2 的关系类型映射：雇佣≈雇佃（分成制）、保护与供养≈附庸互保、税收⊘（坊市不抽
税拍板）、贡奉≈岁贡、附庸≈附庸、强制征收≈劫修/夺田/夺市、交易≈坊市全套、租赁⊘（佃制即
分成）。`ResourceDependency` 通用关系实体全库零命中——**判定不建**（§8）。

### 5.2 境界 vs 社会身份（任务书 §6.1/6.3）

Domain 层关系**全部按实力（`PowerOf`：灵气+修为+血气+武装）与产权**动态形成，无任何按
RealmIndex 判定的关系规则——比任务书「境界≠身份」的原则更彻底。境界门槛只出现在应用层
代理策略：据点主资格（Society.cs:52-56）、高阶采药（Roles.cs:690-691、720-722）——这正是
DESIGN「金字塔供养律」的落地（金丹材料须筑基采集，练气 6 层+方可采九叶），属代理行为而非
领域规则，「代理不是规则，换打法不改账」。

### 5.3 过度压榨动力学（任务书 §6.4）

- 已有：岁贡免贡线+封顶（WildsRules.cs:219-227，注释自述防「财富单向泵入」）；人口水位律
  （粮仓缓冲控增长）；生态反压（兽潮随人口/矿衰/钱包浓度/势满溢出）；死亡散约全套。
- 缺：供养关系无「索取>产能→破裂/逃亡/反抗」的**关系层**动态回路——`LeaveLiege` 仅测试
  调用、代理从不请辞、无迁徙决策。压榨上限是设计常数而非动态均衡。
- **判定**：系统性负反馈已备（3000 年长局验证盛衰周期），关系层动态列为可选涌现增强
  （计划 R7·代理策略层），非必要重构。

### 5.4 Application 层是否绕过领域（任务书 §9/十三）

- 灵气账：**未绕过**。全 Application 无直接字段赋值；所有灵气转移经 Domain 方法＋Ledger。
  测试后门仅 `QiCycle.Tests` 可见（InternalsVisibleTo）。
- **唯一例外（A2）**：`ProcessFactions` 直调 Cultivator internal 挪灵晶（Society.cs:144-190，
  会费/悬赏/周济），义仓整套规则住在 Application——SimRunner 层拥有了领域规则。
- NPC/代理：决策全在 Application（Roles/Consumption/Society 三 partial），只发意图经领域
  结算（如 Roles.cs:133/353/613）——任务书 §9 的「NPC 只产生意图」架构已成立。

## 6. 守恒与账本（任务书第八章）

- 恒等式：`WildsWorld.AuditRaw()`（Core.cs:466-517）＝ 钱包+草+兽+人（灵气+修为+蕴藏+幡+笔
  +丹+灵晶封灵+灵石封灵）+市（粮仓+丹架+废符）+袋+田株+矿+栏+阵，误差 `==0` 硬判据。
  产业另有独立 Audit（FarmPlot/StoneMine/BeastPen）。
- Ledger 科目生死：活——Draw(8)/Deposit(24)/Crush(2)/Transfer(25)；**死（零调用）——
  Levy/Caravan/Emigrate/Immigrate/WarReturn/Dissipate/Refine**（旧阶梯世界 v18 上行交易残迹，
  卷五已废除）。
- 双币种：灵晶枚数账与灵气缕账严格分离；市钱袋恒 0；交易不创造灵气（StageChiefMarketTests
  钉死）。
- GenesisWallet.cs:6 注释「每区一份」为 v12 旧文案，实际一世界一钱包（Core.cs:112）——文案纠偏项。

## 7. 差异/冲突清单汇总

| 编号 | 内容 | 定性 |
|---|---|---|
| A1 | DrawForWork 钱包→修士直通（6 处生产调用） | ✗ 铁律 2 字面冲突·任务书 §5.1 禁止项——**必要重构** |
| A2 | 三社义仓在 Application 层＋直调 internal | 架构纪律（任务书 §9/十三.3）——**必要重构** |
| A3 | Ledger 7 死科目 | 死代码——**清理** |
| A4 | 吸灵钳制五处重复＋AccumulateIntake 两份 | 重复实现（任务书 §3.1 第 10 问）——**小步去重** |
| A5 | GenesisWallet「每区一份」旧文案 | 文案纠偏 |
| A6 | 妖兽无逐息吸收/寿命/繁殖 | 建模差异非冲突（拍板「兽不吐纳·杀兽即分解」）——不做 |
| A7 | 无多区域灵气池/显式竞争分配 | 口径差异——现行「先到先得+底线」已可测可复现——不做，写进规格 |
| A8 | ecology.yaml qi 自由文本、机体数值在代码 | 附录B 分工已承认；换皮愿景下才需入 yaml——延后 |
| A9 | 供养关系层动态（请辞/迁徙/反抗） | 可选涌现增强（代理层） |
| A10 | WildFishery 私有钱包定位不明 | 文档说明或并入测试口径 |

## 8. 缺失能力（任务书要求但仓库确无）

| 能力 | 任务书条款 | 判定 |
|---|---|---|
| NPC 决策器（按势选路/评估关系/迁徙） | §九 | **既定待办**（DESIGN 附录D·PathPotentials 底座已就绪）；当前代理策略代行且不改账 |
| ResourceDependency 统一关系实体 | §6.2 | **不建**：具体关系+Ledger 易主+领域事件已覆盖同等职能；宗门/师徒按附录D「三社放大版」延展，不立新系统（任务书 §十三.11） |
| 税收/租赁 | §6.2 | ⊘ 用户拍板排除（坊市纯交易·佃制即分成） |
| 修士吃饭/维生消耗 | §6.4 | ⊘ 2026-12-28 拍板「不引入」 |
| 载体侧 Lifespan/衰老 | §4.2 | 不做：种群由来兽节律+兽潮调节，3000 年验证有效；加衰老属无需求改平衡 |
| 游戏侧镜像 | §十四 | 既定待办（附录D 第一条），与本任务书无关 |

## 9. 测试覆盖对照（任务书第十章）

| 任务书要求组 | 现有覆盖 | 缺口 |
|---|---|---|
| 自然生态（吸灵/共享池/不超容量/不饿死/不捕食/独立繁殖） | StageWildsTests（荒一/荒二）、StageFarmTests、StagePenWorldTests、StageBeastPenTests、StageDGroupEcologyTests | 「妖兽不吃草/不饿死」为空真（无实现）——可补 2 条守卫测试钉死设计 |
| 修士（不直吸/合法摄取/损耗记账） | StageCultivationTests、StageAlchemyTests、StageLingShiTests | 「无钱包→修士直通」目前无法测——A1 收口后成为编译期保证 |
| 社会供养（无关系不扣/账目一致/可终止/不自动拥有） | StageVassalTests、StageRobberyTests、StageLandTests、StageChiefMarketTests、StageEmergenceTests | 义仓规则在应用层无一条一测——A2 下沉后补 |
| 守恒（转移/加工/死亡/多 seed/累计） | 全部测试 `Audit().Passed` 收尾＋长局每息核＋附录C 多种子实测 | 无 |

## 10. 审计结论

任务书的「最终验收问题」（不靠剧本、不凭空生资源、不破守恒，世界能否自主演化出修仙社会）
**当前已被 3000/5000 年长局实证**（附录C：破门/金字塔/财富分布/误差峰值 0）。架构升级的
剩余价值不在「建系统」，而在**把最后的口径漏洞焊死**（A1）、**把规则归位到领域层**（A2）、
**清残迹**（A3/A5）、**去重**（A4）。实施计划见
`docs/architecture/ecology-social-model-implementation-plan.md`。
