# 修仙录 · 世界百科（wiki/）

《修仙录》的静态内容目录网站——VitePress 构建。

## 本地跑

```bash
cd wiki
npm install        # 首次
npm run dev        # 开发热更（浏览器打开提示的地址）
npm run build      # 产出静态站（.vitepress/dist/）
npm run preview    # 本机预览构建产物
```

## 结构

```
wiki/
  index.md                    首页（灵气循环图 + 系统架构图）
  laws.md  qi-cycle.md        总纲
  ecosystem/                  一 · 自然生态（geography/flora/fauna）
  production/                 二 · 资源生产（plant/beast/mine）
  crafting/                   三 · 专业加工（alchemy/artifact/talisman/formation）
  growth/                     四 · 生存与成长（四子页）
  economy/                    五 · 流通与经济（market/orders/knowledge）
  society/                    六 · 社会组织（possession/vassal/duel/guilds）
  catalog/                    世界目录：货品（1→3 闭环，含配方）/功法/境界/地点/参数
  .vitepress/config.ts        导航、侧栏、本地搜索
  .vitepress/theme/custom.css 日/夜双主题（宣纸 × 墨玉）
  .vitepress/theme/data/      ★ 站内唯一数据源（镜像 DESIGN.md 附录A/B）
  .vitepress/theme/components/ 交互组件（表格/图表都从 data/ 读数）
```

## 维护纪律（数据不双轨）

- 站内所有表格与图表共用 `theme/data/` 一份数据模块——**不另抄一份**。
- 数据模块镜像 `DESIGN.md` 附录A/B 与 `QiCycle/`（C# 目录是计算真源）：
  **改规则先改 DESIGN.md 与 C#，再同步本站数据模块**，然后 `npm run build` 复核。
- 页面正文是百科口径的摘要（「是什么」）；规则正文的「为什么」与判例日志
  仍以 `DESIGN.md` 为唯一规格源，本站只链接不复制。
- **自动守卫**：`QiCycle.Tests/tests/StageWikiSyncTests.cs`（`dotnet test` 随全库跑）把
  `theme/data/{goods,recipes,manuals}.ts` 与 C# 真源（`GoodCatalog` / `AlchemyRules` /
  `CraftCatalog` / `EmergenceCatalog`）逐项对照——只改一边（品种/单位/含灵气/品阶/用料/方名/
  功法名）测试当场变红，逼着两边同改。

## 代码 ↔ Wiki 对照（组织原则）

**不必让代码目录照抄 wiki 的章节树**：wiki 是给人读的世界百科（按世界本体编排：生态给料→生产出料→
炼制变器→修炼成长→流通→社会）；代码按「改动内聚、依赖方向」组织，还要装下 wiki 不写的模拟代理与
守恒账本。要同构的是**领域边界、术语与数据**——「一章 wiki ↔ 一组规则/数据模块 ↔ 一组测试」，
让「改哪一章 → 动哪些文件 → 对哪份数据」可查、可校验：

| wiki 章 | 代码真源（规则/数据） | 守卫测试 |
| --- | --- | --- |
| 总纲 · 灵气循环 | `Domain/Common/Qi.cs` · `Domain/Accounting/Ledger.cs` · `Domain/Wallet/GenesisWallet.cs` · `Domain/Audit/AuditResult.cs` | `QiValueTests` · `Stage1~5SimulationTests` · `StageDGroupEcologyTests`（Audit 恒等式） |
| 一 · 自然生态 | `Domain/Wilds/WildsRules.cs`（草/兽/荒/地域规则）· `Domain/Flora/*` · `Domain/Mountains/Wilderness.cs` · `WildsWorld.cs`（野草/游兽/采药） | `StageWildsTests` · `StageDGroupEcologyTests` |
| 二 · 资源生产 | `Domain/Wilds/FarmPlot.cs` · `Domain/Farming/*`（FishRiceField/HerbGarden/WildFishery/BeastPen）· `Domain/Wilds/StoneMine.cs` · `Domain/Industry/*` | `StageFarmTests` · `StageFishRiceTests` · `StageBeastPenTests` · `StageMineTests` · `StagePenWorldTests` |
| 三 · 专业加工 | `WildsRules.cs`（`AlchemyRules`）· `CraftCatalog.cs`（炼器＋`TalismanRules` 绘符）· `Domain/Commerce/Market.cs`（CraftPill/CraftGood/CraftTalisman） | `StageAlchemyTests` · `StageSoulBannerTests` · `StageChiefMarketTests` |
| 四 · 生存与成长 | `Domain/Mortals/Cultivator.cs` · `Domain/Rules/`（CultivationRules/RealmGate/RealmLadder/Codex/SpiritRoot）· `Domain/Emergence/*` · `WildsWorld.cs`（Duel/Ambush/PassAway/Rebirth/RefineSoul） | `StageCultivationTests` · `StageEmergenceTests` · `StageRobberyTests` · `StageSoulBannerTests` |
| 五 · 流通与经济 | `Domain/Commerce/Market.cs` · `Domain/Rules/MarketRules.cs` · `Domain/Knowledge/Heritage.cs` · `Domain/Emergence/EmergentEconomy.cs` | `StageChiefMarketTests` · `StageBagTests` · `StageEmergenceTests` |
| 六 · 社会组织 | `WildsWorld.cs`（附庸/三社/岁首夺田）· `Domain/Wilds/FarmPlot.cs`（占有/佃约）· `Domain/Labor/LaborCrew.cs` · `Domain/Mountains/Settlement.cs` | `StageVassalTests` · `StageLandTests` · `StageDGroupEcologyTests` |
| 世界目录（catalog） | `GoodsCatalog.cs` · `CraftCatalog.cs` · `AlchemyRules` · `EmergenceCatalog`（`WildsRules.cs`）· `Domain/Rules/Codex.cs` | `StageWikiSyncTests` · `StageDGroupEcologyTests` · `StageAlchemyTests` |
| （wiki 不写）模拟/实验室 | `Application/Sim/*` · `QiCycle.SimRunner` · `QiCycle.Tests` | 各 `Stage*` 测试 · `dotnet run --project QiCycle.SimRunner -- --stage wilds` |

**变更流程（四步）**：① 在 `DESIGN.md` 拍板并落 C# 真源 → ② 同步 `theme/data/` 与对应 wiki 页正文
→ ③ `dotnet test`（`StageWikiSyncTests` 守住目录/配方/功法数据一致）→ ④ `cd wiki && npm run build`。
旧模拟目录（`Domain/Wilds` 混装世界与目录、`Domain/Mortals`/`Flora`/`Mountains`/`Industry` 为阶梯期命名）
**不搞一次性大搬迁**；新规则按上表归章新立，旧文件顺手再收，避免「为对齐目录而动命名空间」制造大面积空改。
