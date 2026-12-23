using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;

namespace QiCycle.Application.Sim;

/// <summary>
/// 荒野垦殖 · 稳态长局（实验编排，非世界规则——代理行为策略不入 DESIGN）。
/// 三组对照（骨架同 game/tests/steady_sim.gd，搬到新世界 WildsWorld）：
///   A 纯自然（无人）——预期「死水态」：草满自停、兽满驻留、钱包沉底（回零的温和版）；
///   B 一世扰动（开局降生 8 人、无补充）——人死全额归天，扰动后预期回死水；
///   C 人口再生产（人口低于 8 每 12 息降生一人）——循环是否自持：振荡还是死绝。
/// 代理行为极简（见株就采 → 采回即吃生药 50% → 每息试炼一层）——只编排已落地规则，不发明新机制。
/// </summary>
public static class WildsSteadySim
{
    private const long Pool = 300_000;      // 立账之盘（缕）：82 口扩镇 + 在册 1200 石（封灵 12 万缕）后仍留足活气周转
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int FarmPop = 4;          // D 组目标人口（草 3 株位的承载力——小村）
    private const long HerbMatureStrands = 300; // D 组养草线：蓄到 300 缕才采（幼草留着长——浅采留青）
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const double ParityPerStrand = 0.01; // 平价：1 石=100 缕封灵（价目拍板项——实验口径）
    private const int ManualAskStones = 10;      // 孤本上价（世界局经济口径调参：本地年入约 1~3 石，10 石可负担；真价留拍板）
    private const long MoneySupplyTarget = 1200; // 世界局货币供给目标（枚）：82 人口约人均 15 石（扩产/通商后上调）
    private const int RawIngestPercent = 50; // 生食转化率（灵谷/灵草直接服用半损——形态损耗非税；
                                             // 丹药全额——转化率差＝炼丹师行业存在的理由，2026-12-23 拍板）

    public static int Run(ulong seed, long ticks)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"天地灵气总量 {Qi.Of(Pool)} · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        ok &= RunFarmGroup(seed ^ 0x4B5D, ticks);
        Console.WriteLine(ok ? "════════ 全组账平 · 实验通过 ════════" : "════════ FAIL：账漂或判据不达 ════════");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// D 组 · 农耕文明（占有制口径，2026-12-23 拍板「没有村长」）：
    /// 实验假设（均待拍板成规则，先记档跑数）：
    ///   ① **灵石无初值**（2026-12-23 拍板）——石头只从矿里劳动铸出（徒手起挖：百缕灵气为工本）；
    ///   ② 价目——卖货 1 石/缕（同政三测试口径）；**田契已废——下种即占**（田·一）；
    ///   ③ 无拾遗规则——坐化走死则袋律（袋落 12 息倒计时，无人捡则消散归还钱包）。
    /// 代理策略：**养草**（蓄到 300 缕才采——浅采留青，幼草留着长）→ 采回不生吃、全额攒体内
    /// （防身实力＋开田资本）→ 粮有余（150 缕）卖 20 缕换 20 石（市钱袋的石头源头＝矿）→
    /// 下种 100 → 年满收 200（入体吃半——收成是生灵粮）；矿工徒手起挖铸石、石 ≥40 复投（留契本）；
    /// 每息试炼一层。
    /// 审计为扩展口径（含田种苗/矿工石/全部灵石封灵/地面袋——world.Audit 只核荒野侧）。
    /// </summary>
    private static bool RunFarmGroup(ulong seed, long ticks)
    {
        // ============ D · 诸地生态（2026-12-23 世界局：几个带禀赋的地点） ============
        // 先仿真口径：每地自带野草容量/生发、游兽上限/来律/兽压、田肥、矿丰与衰退、
        // 人口承载与聚落互保；药田三味按地分置（一地一业，种什么由地点禀赋定）。
        // 促进环：丹道（凝元/固元/筑基/九转金丹＋丹师工费）、炼器诀、护矿阵、聚落互保、灵农诀；
        // 抑制环：野草限株、游兽上限、人口承载（不增人）、超载兽压、矿脉越采越薄。
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(Pool), new SeededRng(seed));
        var sites = new[]
        {
            new WildsSiteRules("青禾原", "沃土·碧穗参田",
                MaxWildHerbs: 4, HerbSproutEveryTicks: 18, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 150, WanderingBeastQiMin: 15, WanderingBeastQiMax: 30,
                BeastAttackCooldownTicks: 90, OpeningBeastQi: 3, FarmYieldPercent: 125,
                MortalCapacity: 14, SettlementAidPercent: 45, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("垂柳泽", "灵泽·垂柳芝田",
                MaxWildHerbs: 4, HerbSproutEveryTicks: 20, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 160, WanderingBeastQiMin: 15, WanderingBeastQiMax: 30,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 110,
                MortalCapacity: 8, SettlementAidPercent: 45, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("寒泉涧", "寒泉·寒泉莲田",
                MaxWildHerbs: 3, HerbSproutEveryTicks: 24, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 180, WanderingBeastQiMin: 15, WanderingBeastQiMax: 30,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 100,
                MortalCapacity: 9, SettlementAidPercent: 45, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("赤阳坡", "灵坡·赤阳果田",
                MaxWildHerbs: 3, HerbSproutEveryTicks: 28, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 170, WanderingBeastQiMin: 18, WanderingBeastQiMax: 34,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 100,
                MortalCapacity: 8, SettlementAidPercent: 45, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("紫髓谷", "灵谷·紫髓芝田",
                MaxWildHerbs: 3, HerbSproutEveryTicks: 32, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 190, WanderingBeastQiMin: 20, WanderingBeastQiMax: 36,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 100,
                MortalCapacity: 8, SettlementAidPercent: 45, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("玉髓潭", "灵潭·玉髓莲田",
                MaxWildHerbs: 3, HerbSproutEveryTicks: 36, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 210, WanderingBeastQiMin: 20, WanderingBeastQiMax: 38,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 100,
                MortalCapacity: 8, SettlementAidPercent: 50, ExcessBeastPressurePercent: 50),
            new WildsSiteRules("石脊矿岭", "矿脉·灵矿洞",
                MaxWildHerbs: 4, HerbSproutEveryTicks: 30, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 2, BeastArriveEveryTicks: 120, WanderingBeastQiMin: 20, WanderingBeastQiMax: 40,
                BeastAttackCooldownTicks: 80, MineYieldPercent: 150, MineDepletionPerHarvestPercent: 1,
                MortalCapacity: 11, SettlementAidPercent: 50, ExcessBeastPressurePercent: 60),
            new WildsSiteRules("松风猎林", "兽林·野草丰",
                MaxWildHerbs: 4, HerbSproutEveryTicks: 16, WildHerbIntakePerTick: 3,
                MaxWildBeasts: 4, BeastArriveEveryTicks: 80, WanderingBeastQiMin: 25, WanderingBeastQiMax: 55,
                BeastAttackCooldownTicks: 90, FarmYieldPercent: 100,
                MortalCapacity: 8, SettlementAidPercent: 35, ExcessBeastPressurePercent: 60),
            new WildsSiteRules("云集坊", "市肆·丹房",
                MaxWildHerbs: 1, HerbSproutEveryTicks: 48, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 240, WanderingBeastQiMin: 10, WanderingBeastQiMax: 20,
                BeastAttackCooldownTicks: 120, FarmYieldPercent: 100,
                MortalCapacity: 8, SettlementAidPercent: 65, ExcessBeastPressurePercent: 40),
        };
        foreach (var site in sites) world.RegisterSite(site);
        Console.WriteLine("\n── D · 诸地生态（带禀赋地点 · 多处共生 · 稳态长局）──");
        Console.WriteLine("  原料品种：" + string.Join(" ｜ ", GoodCatalog.Raw.GroupBy(u => u.Family)
            .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString())))));
        Console.WriteLine("  成品品种：" + string.Join(" ｜ ", GoodCatalog.Processed.GroupBy(u => u.Family)
            .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString()))))
            + "（买卖按各品种单位计价）");
        foreach (var site in sites) Console.WriteLine("  " + site.Describe());

        var market = world.OpenMarket("云集坊"); // 市常开、空钱袋开张——灵石无初值：第一枚石从矿工劳动铸出，市无石时寄售代卖
        var plotA1 = world.OpenFarm("青禾原·碧穗参田一", "青禾原", "碧穗参");
        var plotA2 = world.OpenFarm("青禾原·碧穗参田二", "青禾原", "碧穗参");
        var plotA3 = world.OpenFarm("青禾原·碧穗参田三", "青禾原", "碧穗参");
        var plotA4 = world.OpenFarm("青禾原·碧穗参田四", "青禾原", "碧穗参");
        var plotA5 = world.OpenFarm("青禾原·碧穗参田五", "青禾原", "碧穗参");
        var plotA6 = world.OpenFarm("青禾原·碧穗参田六", "青禾原", "碧穗参");
        var plotA7 = world.OpenFarm("青禾原·碧穗参田七", "青禾原", "碧穗参");
        var plotA8 = world.OpenFarm("青禾原·碧穗参田八", "青禾原", "碧穗参");
        var plotA9 = world.OpenFarm("青禾原·碧穗参田九", "青禾原", "碧穗参");
        var plotB1 = world.OpenFarm("垂柳泽·垂柳芝田一", "垂柳泽", "垂柳芝");
        var plotB2 = world.OpenFarm("垂柳泽·垂柳芝田二", "垂柳泽", "垂柳芝");
        var plotB3 = world.OpenFarm("垂柳泽·垂柳芝田三", "垂柳泽", "垂柳芝");
        var plotB4 = world.OpenFarm("垂柳泽·垂柳芝田四", "垂柳泽", "垂柳芝");
        var plotB5 = world.OpenFarm("垂柳泽·垂柳芝田五", "垂柳泽", "垂柳芝");
        var plotB6 = world.OpenFarm("垂柳泽·垂柳芝田六", "垂柳泽", "垂柳芝");
        var plotB7 = world.OpenFarm("垂柳泽·垂柳芝田七", "垂柳泽", "垂柳芝");
        var plotC1 = world.OpenFarm("寒泉涧·寒泉莲田一", "寒泉涧", "寒泉莲");
        var plotC2 = world.OpenFarm("寒泉涧·寒泉莲田二", "寒泉涧", "寒泉莲");
        var plotC3 = world.OpenFarm("寒泉涧·寒泉莲田三", "寒泉涧", "寒泉莲");
        var plotC4 = world.OpenFarm("寒泉涧·寒泉莲田四", "寒泉涧", "寒泉莲");
        var plotC5 = world.OpenFarm("寒泉涧·寒泉莲田五", "寒泉涧", "寒泉莲");
        var plotC6 = world.OpenFarm("寒泉涧·寒泉莲田六", "寒泉涧", "寒泉莲");
        var plotC7 = world.OpenFarm("寒泉涧·寒泉莲田七", "寒泉涧", "寒泉莲");
        var plotD1 = world.OpenFarm("赤阳坡·赤阳果田一", "赤阳坡", "赤阳果");
        var plotD2 = world.OpenFarm("赤阳坡·赤阳果田二", "赤阳坡", "赤阳果");
        var plotE1 = world.OpenFarm("紫髓谷·紫髓芝田一", "紫髓谷", "紫髓芝");
        var plotE2 = world.OpenFarm("紫髓谷·紫髓芝田二", "紫髓谷", "紫髓芝");
        var plotF1 = world.OpenFarm("玉髓潭·玉髓莲田一", "玉髓潭", "玉髓莲");
        var plotF2 = world.OpenFarm("玉髓潭·玉髓莲田二", "玉髓潭", "玉髓莲");
        var plots = new[]
        {
            plotA1, plotA2, plotA3, plotA4, plotA5, plotA6, plotA7, plotA8, plotA9,
            plotB1, plotB2, plotB3, plotB4, plotB5, plotB6, plotB7,
            plotC1, plotC2, plotC3, plotC4, plotC5, plotC6, plotC7,
            plotD1, plotD2, plotE1, plotE2, plotF1, plotF2,
        };
        var mine1 = world.OpenMine("石脊矿岭·一号洞", "石脊矿岭");
        var mine2 = world.OpenMine("石脊矿岭·二号洞", "石脊矿岭");
        var mine3 = world.OpenMine("石脊矿岭·三号洞", "石脊矿岭");
        var mine4 = world.OpenMine("石脊矿岭·四号洞", "石脊矿岭");
        var mine5 = world.OpenMine("石脊矿岭·五号洞", "石脊矿岭");
        var mine6 = world.OpenMine("石脊矿岭·六号洞", "石脊矿岭");
        var mines = new[] { mine1, mine2, mine3, mine4, mine5, mine6 };

        var slots = new List<RoleSlot>();
        foreach (var mi in mines) slots.Add(new RoleSlot("石脊矿岭", Endeavor.Miner, mine: mi));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot("松风猎林", Endeavor.Hunter));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot("云集坊", Endeavor.Alchemist));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot("石脊矿岭", Endeavor.Artisan));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot("松风猎林", Endeavor.Artisan));
        foreach (var p in plots)
            slots.Add(new RoleSlot(p.Location, Endeavor.Farmer, plot: p));
        foreach (var site in sites)
            while (slots.Count(x => x.Site == site.Name) < site.MortalCapacity)
                slots.Add(new RoleSlot(site.Name, Endeavor.Forager));

        var birthSeq = 0;
        foreach (var slot in slots.Where(x => x.Role != Endeavor.Forager))
            slot.Holder = world.BirthMortal($"{slot.Site}·{RoleName(slot.Role)}{++birthSeq}", slot.Site);

        long errMax = 0, layerTotal = 0, gateBroken = 0;
        long orderMatches = 0, firstOrderYear = 0;
        var emerged = new List<string>();
        var trades = new List<string>();
        long popMin = long.MaxValue, popMax = 0;
        var peakLayer = 0;
        var rawSold = new Dictionary<string, long>();     // 原料产出计数（矿石/符材/兽材）
        var craftedGoods = new Dictionary<string, long>(); // 百工成品产出计数
        var factions = new List<Faction>
        {
            new("青禾农社", "农桑互助·义仓周转", "农社"),
            new("百工行会", "矿猎丹器·百工同利", "百工"),
        };
        long luxuryBought = 0;

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 死则袋律·拾遗：同地最穷者先拾袋（富者殁后遗产散入寒门，钱不世袭囤于一位——
            // 拾遗是灵石回流的另一总闸；先到先得仍是一人一袋，不增不减）
            foreach (var bag in world.GroundBags.ToList())
            {
                var picker = slots.Select(x => x.Holder)
                    .Where(x => x != null && world.Cultivators.Contains(x)
                        && world.LocationOf(x) == bag.Location)
                    .Distinct()
                    .OrderBy(x => x!.Stones).ThenBy(x => x!.Id.Serial)
                    .FirstOrDefault();
                if (picker != null) world.TakeBag(bag, picker);
            }

            // 市用总闸：库存超过周转线（150 石）时，把超出 100 石的部分以「市惠」均分给在册居民（每人至多 4 石/年）
            // ——殁后回收/沉淀的灵石回流人手，百业才有钱买丹买诀
            if (t % 12 == 0 && market.StoneStock > 150)
                market.DistributeSurplus(world.Cultivators.ToList(), keepReserve: 100, perPersonCap: 4);

            foreach (var slot in slots)
                if (slot.Holder != null && !world.Cultivators.Contains(slot.Holder)) slot.Holder = null;

            // 在架者看盘降价（求购在先的卖家面）：有人出得起的最高价低于挂价就撤架重挂
            foreach (var book in market.Shelf.ToList())
            {
                if (book.Stocker == null || !world.Cultivators.Contains(book.Stocker)) continue;
                var best = BestAffordableBid(market, world, book.Name);
                if (best != null && best.Value < book.StonePrice)
                {
                    market.WithdrawManual(book.Stocker, book.Name);
                    world.ListManualForSale(market, book.Stocker, book.Name, best.Value);
                }
            }

            // 势力：两种生产群落各自成社——条件成熟即涌现；此后每年行「义仓」：富余者纳会费、寒门者得周济（点对点移石、不设账外库）
            ProcessFactions(factions, slots, world, t);

            foreach (var slot in slots.ToList())
            {
                var m = slot.Holder;
                if (m == null || !world.Cultivators.Contains(m)) continue;

                PlaceManualOrders(world, market, m, slot.Role);
                switch (slot.Role)
                {
                    case Endeavor.Farmer: ActFarmer(world, market, m, slot); break;
                    case Endeavor.Miner: ActMiner(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Hunter: ActHunter(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Alchemist: ActAlchemist(world, market, m, slot); break;
                    case Endeavor.Artisan: ActArtisan(world, market, m, slot, t, craftedGoods); break;
                    default: ActForager(world, market, m, slot, t, rawSold); break;
                }
                if (!world.Cultivators.Contains(m)) continue;

                // 出手得石之后当场再看一遍要诀：本息挣到的头一份石先买方（架上有书就一口价成交），
                // 免得「挣一石→当息买生药吃了」永远攒不到买诀钱（种田人不能一辈子无诀空攒气）
                PlaceManualOrders(world, market, m, slot.Role);
                world.Cultivate(m);
                TryGate(world, market, m);
                if (!world.Cultivators.Contains(m)) continue;
                var savingForManual = SavingForManual(world, market, m, slot.Role);
                ConsumePills(world, market, m, savingForManual, ref luxuryBought, slot.Role);
                if (!world.Cultivators.Contains(m)) continue;
                peakLayer = Math.Max(peakLayer, m.RealmIndex * 100 + m.Layer);
            }

            // 人口再生产：核心栏位（田/矿/猎/丹）年内补缺；散修栏位在开荒 20 年后
            // 每 5 年补一个（由地点承载封顶——多了不生，这是人口侧抑制）。
            if (t % 12 == 0)
            {
                foreach (var site in sites)
                {
                    var pick = slots.FirstOrDefault(x => x.Site == site.Name
                        && x.Role != Endeavor.Forager && x.Holder == null);
                    if (pick == null && t >= 240 && t % 60 == 0)
                        pick = slots.FirstOrDefault(x => x.Site == site.Name
                            && x.Role == Endeavor.Forager && x.Holder == null);
                    if (pick == null) continue;
                    pick.Holder = world.BirthMortal($"{site.Name}·{RoleName(pick.Role)}{++birthSeq}", site.Name);
                }
            }

            for (var guard = 0; guard < 500; guard++)
            {
                var batch = world.DequeueEvents();
                if (batch.Count == 0) break;
                foreach (var e in batch)
                {
                if (e is RealmLayerCultivated) layerTotal++;
                else if (e is RealmGateBroken) gateBroken++;
                else if (e is KnowledgeEmerged k)
                {
                    emerged.Add($"{k.ManualName}（{k.Tick / 12}年·{k.Pain}）");
                    var stocker = world.Cultivators.FirstOrDefault(x => x.Id == k.Id);
                    if (stocker != null)
                        world.ListManualForSale(market, stocker, k.ManualName,
                            BestAffordableBid(market, world, k.ManualName) ?? ManualAskStones);
                }
                else if (e is OrderMatched om)
                {
                    orderMatches++;
                    if (firstOrderYear == 0) firstOrderYear = om.Tick / 12;
                }
                else if (e is ManualTraded mt)
                {
                    trades.Add($"{mt.Tick / 12}年·{mt.ManualName} {mt.Stones} 石{(mt.Seller == null ? "·回收" : "")}");
                    var holder = world.Cultivators.FirstOrDefault(x => x.Id == mt.Buyer);
                    if (holder != null && !market.Shelf.Any(b => b.Name == mt.ManualName))
                        world.ListManualForSale(market, holder, mt.ManualName,
                            BestAffordableBid(market, world, mt.ManualName) ?? ManualAskStones);
                }
                }
            }

            var fullError = world.Audit().IdentityError;
            errMax = Math.Max(errMax, Math.Abs(fullError));
            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                var stonesLive = StonesLive(world, market);
                var realm1 = world.Cultivators.Count(m => m.RealmIndex >= 1);
                var realm2 = world.Cultivators.Count(m => m.RealmIndex >= 2);
                var sitePop = string.Join(" ", sites.Select(s => $"{s.Name}{world.Cultivators.Count(m => world.LocationOf(m) == s.Name)}"));
                Console.WriteLine($"  窗{w}: 人口 {pop}（{sitePop}）· 钱包 {world.WalletBalance.Strands}"
                    + $" · 市钱袋 {market.StoneStock} 石 · 粮仓含灵气 {market.Granary.Strands} · 石在册 {stonesLive} 枚 · 丹 {market.PillsCraftedTotal} 粒");
                var shelfCounts = string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"));
                Console.WriteLine($"        层进 {layerTotal} · 破门 {gateBroken} · 在境 筑基{realm1}/金丹{realm2}"
                    + $" · 人均寿 {PopStat(world)} · 噬人 {world.DevouredTotal} · 坐化 {world.PassedAwayTotal} · 恒等误差 {fullError}");
                var manuals = string.Join("/", new[] { ChiefManual.BreathingName, EmergenceCatalog.FarmingManual, EmergenceCatalog.MineGuardArray, EmergenceCatalog.SmithingManual, EmergenceCatalog.Tier1PillRecipe, EmergenceCatalog.CorePillRecipe }
                    .Select(n => $"{n[..2]}{world.Cultivators.Count(m => m.Manuals.Contains(n))}"));
                Console.WriteLine($"        诀 {manuals} · 丹架[{shelfCounts}] · 粮仓 "
                    + string.Join("/", GoodCatalog.Edible.Select(u => FormatStack(market, u.Crop))));
            }
        }

        Console.WriteLine($"  技艺涌现：{(emerged.Count == 0 ? "无——知识前夜" : string.Join(" · ", emerged))}");
        Console.WriteLine($"  孤本换手：{(trades.Count == 0 ? "无" : $"{trades.Count} 笔——{string.Join(" · ", trades.Take(8))}{(trades.Count > 8 ? " …" : "")}")}");
        foreach (var site in sites)
        {
            var here = world.Cultivators.Where(m => world.LocationOf(m) == site.Name).ToList();
            var farms = plots.Where(p => p.Location == site.Name).ToList();
            var herbc = world.HerbsAt(site.Name);
            var beastc = world.BeastsAt(site.Name);
            var mineHere = mines.Where(mi => mi.Location == site.Name).ToList();
            Console.WriteLine($"  [{site.Name}] 人{here.Count} · 田 {(farms.Count > 0 ? $"{farms.Count(p => p.Holder != null)}/{farms.Count}（株{farms.Sum(p => p.Crops.Count)}·肥{farms[0].YieldPercent}%）" : "—")}"
                + $" · 矿 {(mineHere.Count > 0 ? $"{mineHere.Sum(mi => mi.Shaft.Count)}工石·丰{string.Join("/", mineHere.Select(mi => mi.YieldPercent + "%"))}" : "—")}"
                + $" · 野草 {herbc.Count}株（含灵气 {herbc.Sum(h => h.Stored.Strands)}） · 兽 {beastc.Count}头（含灵气 {beastc.Sum(b => b.Stored.Strands)}）");
        }
        var breathingAlive = world.Cultivators.Any(m => m.Manuals.Contains(ChiefManual.BreathingName))
            || market.Shelf.Any(b => b.Name == ChiefManual.BreathingName);
        var finalRealm = world.Cultivators.Count == 0 ? "文明熄灭（无人）"
            : gateBroken > 0
                ? $"文明跃迁完成（破门 {gateBroken} 人 · 层进 {layerTotal} · 孤本传 {market.ManualsSoldTotal} 手）"
                : breathingAlive
                    ? $"文明延续（层进 {layerTotal} · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层 · 孤本传 {market.ManualsSoldTotal} 手）"
                    : $"知识前夜（层进 {layerTotal}）";
        if (orderMatches > 0) Console.WriteLine($"  坊市挂单：粮单撮合 {orderMatches} 笔（最早 {firstOrderYear} 年，矿工买粮/农户卖粮点对点）");
        Console.WriteLine($"  终态：{finalRealm} · 人口 {popMin}~{popMax} · 误差峰值 {errMax}");
        Console.WriteLine($"  终局修士：{world.Cultivators.Count} 人 · 修为分布：{RealmBreakdown(world)}");
        var roleStones = string.Join(" ｜ ", slots
            .Where(x => x.Holder != null && world.Cultivators.Contains(x.Holder))
            .GroupBy(x => x.Role)
            .Select(g => $"{RoleLabel(g.Key)} {g.Sum(x => (long)x.Holder!.Stones)} 石/{g.Select(x => x.Holder).Distinct().Count()} 人"));
        var maxHolder = world.Cultivators.OrderByDescending(m => m.Stones).FirstOrDefault();
        var liveStones = StonesLive(world, market);
        Console.WriteLine($"  灵石分布：{roleStones} ｜ 市钱袋 {market.StoneStock} 石 · 在册 {liveStones} 枚"
            + $" · 最多一人 {(maxHolder?.Stones ?? 0)} 石（{(liveStones > 0 ? (maxHolder?.Stones ?? 0) * 100.0 / liveStones : 0):0.0}%）");
        Console.WriteLine($"  灵石消费：百工成品祭炼 {luxuryBought} 件 · 在册上限 {MoneySupplyTarget} 枚 · 两社义仓周转 {factions.Sum(f => f.AidOut)} 石");
        foreach (var f in factions)
        {
            var state = f.FoundedYear == 0 ? "未立" : $"第 {f.FoundedYear} 年立社";
            Console.WriteLine($"  势力：{f.Name}（{state} · {f.Creed} · 现有成员 {f.LiveMembers}）"
                + $" · 义仓岁入累计 {f.DuesIn} 石 · 周济累计 {f.AidOut} 石/{f.AidCount} 人次");
        }
        Console.WriteLine("  百工产出：" + string.Join(" · ", CraftCatalog.All.Select(r =>
            $"{r.Product}{(craftedGoods.TryGetValue(r.Product, out var c) ? c : 0)}")));
        Console.WriteLine("  原料产出：" + string.Join(" · ", GoodCatalog.Raw
            .Where(u => u.Family is "矿石" or "符材" or "兽材")
            .Select(u => $"{u.Crop}{(rawSold.TryGetValue(u.Crop, out var c) ? c : 0)}")));
        Console.WriteLine("  生态自检：封闭账平（零输入/零泄漏）· 生产者（田/野草/矿脉/兽材/符材）→ 消费者（修士/丹师/猎户/器师）→ 分解者（坐化/溃散/袋消散归钱包）"
            + $" · 抑制：限株/兽上限/人口承载/超载兽压/矿衰/灵石在册上限{MoneySupplyTarget}/野草杂料抛售抑制"
            + " · 促进：丹药/六诀实效/聚落互保/同地寒门拾遗/市惠均分/百工祭炼/两社义仓");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 扩展账漂移");
        return ok;
    }

    private enum Endeavor { Farmer, Miner, Hunter, Alchemist, Artisan, Forager }

    private sealed class Faction
    {
        public string Name { get; }
        public string Creed { get; }
        public string Key { get; }
        public int FoundedYear { get; set; }
        public int LiveMembers { get; set; }
        public long DuesIn { get; set; }
        public long AidOut { get; set; }
        public long AidCount { get; set; }
        public Faction(string name, string creed, string key) { Name = name; Creed = creed; Key = key; }
    }

    private static bool IsFarmSite(string site) => site is "青禾原" or "垂柳泽" or "寒泉涧"
        or "赤阳坡" or "紫髓谷" or "玉髓潭";

    private static bool BelongsTo(string key, RoleSlot slot)
        => key == "农社"
            ? slot.Role == Endeavor.Farmer || (slot.Role == Endeavor.Forager && IsFarmSite(slot.Site))
            : slot.Role is Endeavor.Miner or Endeavor.Hunter or Endeavor.Alchemist or Endeavor.Artisan
                || (slot.Role == Endeavor.Forager && !IsFarmSite(slot.Site));

    /// <summary>
    /// 势力自治：两大生产群落（青禾农社＝灵农＋农地散修；百工行会＝矿/猎/丹/器＋工坊散修）
    /// 条件成熟即立社；每年义仓周转——富余者按身家纳会费（留 8 石底子，最多 12 石/年），
    /// 先补寒门买诀（差多少补多少、每人至多 3 石），余石按贫富次序逐石周济（点对点移石，无账外库、不增不减）。
    /// </summary>
    private static void ProcessFactions(List<Faction> factions, List<RoleSlot> slots, WildsWorld world, long tick)
    {
        foreach (var f in factions)
        {
            var memberSlots = slots.Where(s => BelongsTo(f.Key, s)).ToList();
            var members = memberSlots.Select(s => s.Holder)
                .Where(h => h != null && world.Cultivators.Contains(h!))
                .Cast<Cultivator>().Distinct().ToList();
            f.LiveMembers = members.Count;
            if (f.FoundedYear == 0)
            {
                if (members.Count >= 6
                    && members.Any(m => m.Manuals.Count > 0)
                    && members.Sum(m => m.Stones) >= 8)
                {
                    f.FoundedYear = (int)(tick / 12);
                    Console.WriteLine($"  势力涌现：{f.Name}（第 {f.FoundedYear} 年 · {f.Creed} · 成员 {members.Count}）");
                }
                continue;
            }
            if (tick % 12 != 0 || members.Count == 0) continue;

            // 会费：只向殷实者（≥30 石）征收 1＋(身家−30)/5，封顶 10；留 30 石底子——
            // 既不让人囤石成山，也不夺寒门买诀本钱与高阶修士攒九转丹的指望
            long pot = 0;
            foreach (var m in members)
            {
                if (m.Stones < 30) continue;
                var due = (int)Math.Min(10, 1 + (m.Stones - 30) / 5);
                due = Math.Min(due, m.Stones - 30);
                if (due <= 0) continue;
                m.SpendStones(due);
                pot += due;
                f.DuesIn += due;
            }
            if (pot <= 0) continue;

            // 周济一：先补买诀缺口（世上已有此诀而自己还缺、石不足 10——差多少补多少，每人至多 3 石）
            var roleOf = new Dictionary<Cultivator, Endeavor>();
            foreach (var s in memberSlots)
                if (s.Holder != null && world.Cultivators.Contains(s.Holder)) roleOf[s.Holder] = s.Role;
            foreach (var m in members.OrderBy(x => x.Stones).ThenBy(x => x.Id.Serial))
            {
                if (pot <= 0) break;
                if (m.Stones >= ManualAskStones) continue;
                var role = roleOf.GetValueOrDefault(m, Endeavor.Forager);
                var lacks = NeededManuals(role).Any(n => !m.Manuals.Contains(n)
                    && world.Cultivators.Any(x => x.Manuals.Contains(n)));
                if (!lacks) continue;
                var give = (int)Math.Min(Math.Min(pot, ManualAskStones - m.Stones), 3);
                if (give <= 0) continue;
                m.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
                f.AidCount++;
            }

            // 周济二：余石逐石给最寒者（先补到 10 石；都过线后仍按最贫次序轮济——钱必须流起来）
            var guard = 0;
            while (pot > 0 && members.Count > 0 && guard++ < 2000)
            {
                var recipient = members
                    .OrderBy(x => x.Stones).ThenBy(x => x.Id.Serial)
                    .First();
                recipient.ReceiveStones(1);
                pot--;
                f.AidOut++;
                f.AidCount++;
            }
            if (pot > 0) // 极端兜底：仍守恒（全额给最贫者）
            {
                var recipient = members.OrderBy(x => x.Stones).First();
                recipient.ReceiveStones((int)pot);
                f.AidOut += pot;
                f.AidCount++;
            }
        }
    }

    private sealed class RoleSlot
    {
        public string Site { get; }
        public Endeavor Role { get; }
        public FarmPlot? Plot { get; }
        public StoneMine? Mine { get; }
        public Cultivator? Holder { get; set; }

        public RoleSlot(string site, Endeavor role, FarmPlot? plot = null, StoneMine? mine = null)
        {
            Site = site;
            Role = role;
            Plot = plot;
            Mine = mine;
        }
    }

    private static string RoleLabel(Endeavor role) => role switch
    {
        Endeavor.Farmer => "灵农",
        Endeavor.Miner => "矿工",
        Endeavor.Hunter => "猎户",
        Endeavor.Alchemist => "丹师",
        Endeavor.Artisan => "器师",
        _ => "散修",
    };

    private static string RoleName(Endeavor role) => role switch
    {
        Endeavor.Farmer => "农",
        Endeavor.Miner => "矿",
        Endeavor.Hunter => "猎",
        Endeavor.Alchemist => "丹",
        Endeavor.Artisan => "器",
        _ => "散",
    };

    /// <summary>野草（杂料）兜售抑制：仓里杂料已积压（≥3000 缕）且自己买诀本钱已够（≥10 石）就停止抛售——
    /// 野草留在体内/地里仍是活气，不再把坊市有限灵石抽干换成卖不掉的死库存。</summary>
    private static bool ShouldSellWildMisc(WildsWorld world, ChiefMarket market, Cultivator m)
        => market.GranaryUnitsOf(ChiefMarket.MiscCrop) < 30 || m.Stones < ManualAskStones; // 30 份×含灵气100＝3000

    /// <summary>按品种单位显示仓货：「碧穗参 3 株（含灵气 300）」（单位含灵气查 GoodCatalog）。</summary>
    private static string FormatStack(ChiefMarket market, string crop)
    {
        var u = GoodCatalog.Of(crop);
        return $"{crop} {market.GranaryUnitsOf(crop)} {u.Unit}（含灵气 {market.GranaryOf(crop).Strands}）";
    }

    private static void PlaceManualOrders(WildsWorld world, ChiefMarket market, Cultivator m, Endeavor role)
    {
        if (m.Stones <= 0) return;
        var bid = Math.Min(ManualAskStones, m.Stones);
        if (!m.Manuals.Contains(ChiefManual.BreathingName))
            world.PlaceManualBuyOrder(market, m, ChiefManual.BreathingName, bid);
        switch (role)
        {
            case Endeavor.Farmer:
                if (!m.Manuals.Contains(EmergenceCatalog.FarmingManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.FarmingManual, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Miner:
                if (!m.Manuals.Contains(EmergenceCatalog.MineGuardArray))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.MineGuardArray, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Hunter:
                if (!m.Manuals.Contains(EmergenceCatalog.SmithingManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.SmithingManual, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Alchemist:
                if (!m.Manuals.Contains(EmergenceCatalog.Tier1PillRecipe))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.Tier1PillRecipe, Math.Min(ManualAskStones, m.Stones));
                if (!m.Manuals.Contains(EmergenceCatalog.CorePillRecipe))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.CorePillRecipe, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Artisan:
                if (!m.Manuals.Contains(EmergenceCatalog.SmithingManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.SmithingManual, Math.Min(ManualAskStones, m.Stones));
                break;
        }
    }

    private static void GatherIfMature(WildsWorld world, Cultivator m, string site, long minStrands)
    {
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= minStrands);
        if (herb != null) world.GatherHerb(herb, m);
    }

    private static long StonesLive(WildsWorld world, ChiefMarket market)
        => market.StoneStock
           + world.Cultivators.Sum(m => (long)m.Stones)
           + world.GroundBags.Sum(b => (long)b.Stones)
           + world.Beasts.Sum(b => (long)(b.CarriedBag?.Stones ?? 0));

    private static long BeastPowerOf(Cultivator m)
    {
        var p = m.Qi.Strands + m.Invested.Strands + 5;
        if (m.Manuals.Contains(EmergenceCatalog.SmithingManual)) p += Math.Max(30, p * 25 / 100);
        return p;
    }

    private static void ActFarmer(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, 80);
        var plot = slot.Plot!;
        if ((plot.Holder == null || plot.Holder == m.Id) && m.Qi.Strands >= 100)
        {
            for (var i = 0; i < 3 && plot.Crops.Count < 3 && m.Qi.Strands >= 100; i++)
                if (plot.Plant(m, Qi.Of(100)).Strands <= 0) break;
        }
        plot.HarvestAll(m);
        // 农夫留足下季种本（300 缕=三株），余粮全卖——生药在丹师手里才有全效；
        // 中期以后靠卖药换石买对口丹（不再把生药烂在仓里半损自食）
        const long reserve = 300;
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / GoodCatalog.Of(plot.Crop).QiPerUnit;
            if (sellUnits > 0)
            {
                // 早市挂单：农户先在挂单簿挂一口卖单（2 株），矿工等有石买粮者来对扫——
                // 粮石按品种单位点对点成交，不靠市库垫石；未撮合的余粮仍寄售入仓（供丹师炼药）
                var hasOrder = market.SellOrdersOf(plot.Crop).Any(o => o.Seller == m && o.Units > 0);
                var directUnits = hasOrder ? 0 : Math.Min(sellUnits, 2);
                if (directUnits > 0) world.PlaceSellOrderInUnits(market, m, directUnits, plot.Crop);
                var restUnits = sellUnits - directUnits;
                if (restUnits > 0) market.SellGoodsOrConsignInUnits(m, restUnits, plot.Crop);
            }
        }
    }

    private static void ActMiner(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 180) GatherIfMature(world, m, slot.Site, 80);
        var mine = slot.Mine!;
        // 年满采石：谁采归谁（本洞矿工）；在册石超上限仍收熟石（已熟的不能烂在洞），只是不再投新工
        mine.HarvestAll(m);
        if (StonesLive(world, market) < MoneySupplyTarget && m.Stones < 24 && mine.Shaft.Count < 2)
        {
            for (var i = 0; i < 2 && mine.Shaft.Count < 2; i++)
            {
                if (m.Qi.Strands >= 140)
                {
                    if (mine.InvestLabour(m) <= 0) break;
                }
                else if (m.Stones >= 2)
                {
                    if (mine.InvestStone(m) <= 0) break;
                }
                else break;
            }
        }
        // 矿脉副产：矿石（矿工劳动自钱包抽灵，按品种单位入市——供器师铸剑炼器；五矿轮出，钱包不足则取出得起的）
        if (tick % 12 == 0)
            ProduceRawAnnual(world, market, m, GoodCatalog.Ores, tick, rawSold, "矿脉副产");
    }

    private static void ActHunter(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, 80);
        var power = BeastPowerOf(m);
        var target = world.BeastsAt(slot.Site)
            .Where(b => b.Stored.Strands <= power)
            .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
        var killed = target != null && world.HuntBeast(target, m);
        if (!world.Cultivators.Contains(m)) return;
        // 猎获兽材：毙兽后剥皮取骨（皮/骨/血/筋/狐皮/蛟皮/妖丹轮出——供器师画符炼器；自钱包抽灵入市）
        if (killed && tick % 12 == 0)
            ProduceRawAnnual(world, market, m, GoodCatalog.BeastMaterials, tick, rawSold, "猎获兽材");
        // 余气仍折兽料卖市换石（买诀、买丹、买护具）
        const long reserve = 200;
        if (m.Qi.Strands > reserve && ShouldSellWildMisc(world, market, m))
        {
            var sellUnits = (m.Qi.Strands - reserve) / 120;
            if (sellUnits > 0)
            {
                var (u, _) = market.SellGoodsInUnits(m, sellUnits, "兽骨");
                if (u > 0) Increment(rawSold, "兽骨", u);
            }
        }
    }

    private static void ActAlchemist(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        // 丹师也赶集：把野草卖市换石（起步资本与买丹方的钱）
        if (m.Qi.Strands > 200 && ShouldSellWildMisc(world, market, m))
        {
            var sellUnits = (m.Qi.Strands - 100) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
        // 合炼（无方不炼：凝元丹方/九转金丹方须在手；筑基/固元按已落丹方）。
        // 丹阶与用料对应（GoodCatalog 六味分品）：九转（四阶：赤阳果＋紫髓芝＋玉髓莲）→
        // 筑基（三阶：寒泉莲＋垂柳芝＋碧穗参）→ 固元（二阶：垂柳芝＋碧穗参）→ 凝元（一阶：碧穗参）。
        // 各丹方用料互不相同——高阶好药只入高阶丹，低阶药也不浪费。
        if (m.Manuals.Contains(EmergenceCatalog.CorePillRecipe)
            && market.HasIngredientsFor("九转金丹")
            && market.PillShelf.Count(p => p.Name == "九转金丹") < 1
            && world.Tick % 24 == 0) // 四阶门丹非轻易可成：两年一炉
            market.CraftPill(m, "九转金丹");
        if (market.HasIngredientsFor("筑基丹")
            && market.PillShelf.Count(p => p.Name == "筑基丹") < 2)
            market.CraftPill(m, "筑基丹");
        if (market.HasIngredientsFor("固元丹")
            && market.PillShelf.Count(p => p.Name == "固元丹") < 2)
            market.CraftPill(m, "固元丹");
        if (m.Manuals.Contains(EmergenceCatalog.Tier1PillRecipe)
            && market.HasIngredientsFor("凝元丹")
            && market.PillShelf.Count(p => p.Name == "凝元丹") < 2)
            market.CraftPill(m, "凝元丹");
    }

    private static void ActArtisan(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> crafted)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        if (tick % 12 != 0) return;
        var recipes = CraftCatalog.All;
        var start = (int)((tick / 12 + (long)m.Id.Serial) % recipes.Count);
        for (var k = 0; k < recipes.Count; k++)
        {
            var recipe = recipes[(start + k) % recipes.Count];
            if (market.PillShelf.Count(p => p.Name == recipe.Product) >= 1) continue; // 器架一件在售即不重造
            if (!market.HasCraftIngredientsFor(recipe.Product)) continue;
            var made = market.CraftGood(m, recipe.Product);
            if (made != null) { Increment(crafted, recipe.Product, 1); break; }
        }
    }

    private static void ActForager(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        GatherIfMature(world, m, slot.Site, 80);
        // 符材/矿材采集：按地所产、轮年而出（自钱包抽灵入市；一处林地/河泽养一方材料）
        if (tick % 12 == 0)
        {
            var list = ForagerGoods(slot.Site);
            if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold, "采集");
        }
        // 余气折杂货卖市（留 150 缕自用）
        const long reserve = 150;
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
    }

    private static IReadOnlyList<GoodUnit>? ForagerGoods(string site) => site switch
    {
        "青禾原" => new[] { GoodCatalog.TalismanPaper },
        "垂柳泽" => new[] { GoodCatalog.SpiritBamboo },
        "寒泉涧" => new[] { GoodCatalog.SpiritInk },
        "赤阳坡" => new[] { GoodCatalog.Cinnabar },
        "紫髓谷" => new[] { GoodCatalog.TalismanPaper, GoodCatalog.SpiritInk },
        "玉髓潭" => new[] { GoodCatalog.SpiritBamboo, GoodCatalog.Cinnabar },
        "石脊矿岭" => GoodCatalog.Ores,
        "松风猎林" => GoodCatalog.BeastMaterials,
        "云集坊" => new[] { GoodCatalog.TalismanPaper, GoodCatalog.SpiritInk },
        _ => null,
    };

    /// <summary>每年轮产一单位原料（自钱包抽灵归劳动者，再按品种单位寄售入市；钱包付不起就轮取付得起的）。</summary>
    private static void ProduceRawAnnual(WildsWorld world, ChiefMarket market, Cultivator m,
        IReadOnlyList<GoodUnit> cycle, long tick, Dictionary<string, long> rawSold, string source)
    {
        if (cycle.Count == 0) return;
        var year = tick / 12;
        var start = (int)((year + (long)m.Id.Serial) % cycle.Count);
        for (var k = 0; k < cycle.Count; k++)
        {
            var unit = cycle[(start + k) % cycle.Count];
            // 只取钱包余量（留足 3000 缕给灵田抽穗/野草生长/矿脉增益，不把天地活气抽干换原料）
            if (world.WalletBalance.Strands < unit.QiPerUnit + 3000) continue;
            var drawn = world.DrawForWork(m, unit.QiPerUnit, source);
            if (drawn.Strands < unit.QiPerUnit) return; // 钱包不够（按实折也凑不出一单位）——留在体内
            // 原料现结不寄售：市有石才收（免得矿石/兽材占满寄售仓帽，把农户药草的寄售路堵死）
            var (sold, _) = market.SellGoodsInUnits(m, 1, unit.Crop);
            if (sold > 0) Increment(rawSold, unit.Crop, sold);
            return;
        }
    }

    private static void Increment(Dictionary<string, long> counter, string key, long by = 1)
        => counter[key] = counter.GetValueOrDefault(key) + by;

    /// <summary>角色要诀：吐纳诀人人要（无诀不炼），再各有本业诀（农夫灵农、矿工护矿、猎户炼器、丹师丹方）。</summary>
    private static string[] NeededManuals(Endeavor role)
    {
        var list = new List<string> { ChiefManual.BreathingName };
        switch (role)
        {
            case Endeavor.Farmer: list.Add(EmergenceCatalog.FarmingManual); break;
            case Endeavor.Miner: list.Add(EmergenceCatalog.MineGuardArray); break;
            case Endeavor.Hunter: list.Add(EmergenceCatalog.SmithingManual); break;
            case Endeavor.Alchemist:
                list.Add(EmergenceCatalog.Tier1PillRecipe);
                list.Add(EmergenceCatalog.CorePillRecipe);
                break;
            case Endeavor.Artisan:
                list.Add(EmergenceCatalog.SmithingManual);
                break;
        }
        return list.ToArray();
    }

    /// <summary>世上已有、自己还缺的要诀——先攒石买方（孤本在架/有人会即算已有），暂不拿石买散丹。</summary>
    private static bool SavingForManual(WildsWorld world, ChiefMarket market, Cultivator m, Endeavor role)
    {
        foreach (var name in NeededManuals(role))
        {
            if (m.Manuals.Contains(name)) continue;
            var book = market.Shelf.FirstOrDefault(b => b.Name == name);
            var exists = book != null || world.Cultivators.Any(x => x.Manuals.Contains(name));
            if (!exists) continue; // 还没涌现/还不在世——不必等
            var target = book?.StonePrice ?? ManualAskStones;
            if (m.Stones < target) return true;
        }
        return false;
    }

    private static void ConsumePills(WildsWorld world, ChiefMarket market, Cultivator m, bool savingForManual,
        ref long luxuryBought, Endeavor role)
    {
        if (savingForManual) return; // 攒石买诀优先（无诀不炼——一诀在手胜过几枚散丹）
        var need = world.RootNeedOf(m);
        if (m.Pills.Count != 0) return;
        // 富而气满者：买百工成品（灵符/仙剑/法器）祭炼护身——钱要有去处，不能只进不出；
        // 留 8 石底子，按阶溢价买架上有货者（高阶器符价高——灵石回流器师与原料卖家）
        if (m.Qi.Strands + m.Digesting.Strands >= need)
        {
            if (TryBuyCrafted(world, market, m, minReserve: 8)) luxuryBought++;
            return;
        }
        // 本层气未足：按手头灵石吃口粮丹（量入为出；留 2 倍丹价余石才当饭：固元 4→8、凝元 2→4）
        // 口粮丹按「每石得气」择优（固元 250/4＝62.5 > 凝元 100/2＝50 > 生食 50/1）。
        // 筑基丹与九转金丹是门丹：只由 TryGate 在末层气满时临门购买，不拿来当饭——
        // 否则六~八层修士把架上的门丹吃空，真爬到九层的寒门反而无丹可叩。
        if (m.Stones >= 8 && market.PillShelf.Any(p => p.Name == "固元丹"))
        {
            var p = market.BuyPill(m, "固元丹");
            if (p != null) world.EatPill(m, p);
        }
        else if (m.Stones >= 4 && market.PillShelf.Any(p => p.Name == "凝元丹"))
        {
            var p = market.BuyPill(m, "凝元丹");
            if (p != null) world.EatPill(m, p);
        }
        else if (TryBuyCrafted(world, market, m, minReserve: 15))
        {
            luxuryBought++;
        }
        else if (m.Stones >= 1 && (m.Stones < 4 || (role == Endeavor.Farmer && m.Qi.Strands < 100)))
        {
            // 寒门（石<4 买不起丹）才生食半损活路；有石者攒着买丹/买诀——生药留给丹师炼成全效丹
            // 先看挂单簿：有农户挂卖单就直接对扫（粮石点对点易主，市库无石也能成交）
            var bookCrop = GoodCatalog.Edible.Select(u => u.Crop)
                .FirstOrDefault(c => market.SellOrdersOf(c).Any(o => o.Units > 0
                    && o.PricePerUnit <= GoodCatalog.ParityStonesPerUnit(c) + 1e-9));
            if (bookCrop != null)
            {
                if (!market.BuyOrdersOf(bookCrop).Any(o => o.Buyer == m && o.Units > 0))
                {
                    var (fromBookUnits, _) = world.PlaceBuyOrderInUnits(market, m, 1, bookCrop); // 买 1 个单位
                    if (fromBookUnits > 0)
                        world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(bookCrop, fromBookUnits)), RawIngestPercent);
                }
                return;
            }
            // 初期生食：从市里买 1 个品种单位（有啥买啥）——半损活路
            var crop = GoodCatalog.Edible.Select(u => u.Crop)
                .OrderByDescending(c => market.GranaryUnitsOf(c)).First();
            if (market.GranaryUnitsOf(crop) <= 0)
            {
                // 荒年断炊（市无粮无丹）：灵石留着（不自动捏碎——旧口径年年碎石上万枚，货币供给永远起不来）
                return;
            }
            var (boughtUnits, _) = market.BuyGoodsInUnits(m, 1, crop);
            if (boughtUnits > 0)
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, boughtUnits)), RawIngestPercent);
        }
    }

    /// <summary>买一件百工成品祭炼（架上有货、付得起且留足底石；挑最贵的买——高阶器符先消化，灵石回流器师）。</summary>
    private static bool TryBuyCrafted(WildsWorld world, ChiefMarket market, Cultivator m, int minReserve)
    {
        var pick = market.PillShelf
            .Where(p => CraftCatalog.Of(p.Name) != null)
            .Select(p => (p, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, p)))
            .Where(x => x.price > 0 && m.Stones >= x.price + minReserve)
            .OrderByDescending(x => x.price).FirstOrDefault();
        if (pick.p == null) return false;
        var bought = market.BuyPill(m, pick.p.Name);
        if (bought == null) return false;
        world.EatPill(m, bought);
        return true;
    }

    private static void TryGate(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        if (m.IsCapped || world.Ladder.IsCap(m.RealmIndex)) return; // 至境无门（金丹圆满）
        if (!world.Ladder.IsLastLayer(m.RealmIndex, m.Layer)) return;
        // 未到黄金窗口不掷（门外早掷成数只有一成——白费门丹与一生限次，攒着等窗口才是正路）
        if (m.AgeInTicks < RealmGate.Standard[m.RealmIndex].WindowMinTicks) return;
        var pillName = m.RealmIndex == 0 ? "筑基丹" : "九转金丹";
        var result = world.Breakthrough(m);
        if (result == BreakthroughResult.NoPill)
        {
            var bought = market.BuyPill(m, pillName);
            if (bought != null) world.Breakthrough(m);
        }
    }

    private static string PopStat(WildsWorld world)
    {
        if (world.Cultivators.Count == 0) return "—";
        long sum = 0;
        foreach (var m in world.Cultivators) sum += m.AgeInTicks;
        return $"{sum / world.Cultivators.Count / 12} 岁";
    }

    private static bool RunGroup(char tag, string label, ulong seed, long ticks, int initialPop, bool reproduce)
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(Pool), new SeededRng(seed));
        var birthSeq = 0;
        for (var i = 0; i < initialPop; i++)
            world.BirthMortal($"初代{i + 1}");

        Console.WriteLine($"\n── {tag} · {label} ──");
        var errMax = 0L;
        long g0 = 0, s0 = 0, d0 = 0, p0 = 0;         // 组内窗口计数基线（采/杀/噬人/坐化）
        long layerTotal = 0, gateBroken = 0;           // 累计层进/破门（事件流统计）
        long popMin = long.MaxValue, popMax = 0;
        var windows = (int)(ticks / WindowTicks);

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 代理行为（快照遍历——兽袭/寿尽会在世界心跳里移人）。
            foreach (var m in world.Cultivators.ToList())
            {
                if (world.Herbs.Count > 0)
                {
                    var gained = world.GatherHerb(world.Herbs[0], m);
                    if (gained.IsPositive)
                        world.EatRawHerb(m, gained, RawIngestPercent);
                }
                world.Cultivate(m);
            }
            if (reproduce && world.Cultivators.Count < TargetPop && t % 12 == 0)
                world.BirthMortal($"第{++birthSeq}生");

            var err = world.Audit().IdentityError;
            errMax = Math.Max(errMax, Math.Abs(err));
            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                foreach (var e in world.DequeueEvents())
                {
                    if (e is RealmLayerCultivated) layerTotal++;
                    else if (e is RealmGateBroken) gateBroken++;
                }
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 草 {world.Herbs.Count} 株（含灵气 {HerbQi(world)}） · 兽 {world.Beasts.Count} 头（含灵气 {BeastQi(world)}）"
                    + $" · 窗计 采 {world.HerbGatheredTotal - g0} · 杀 {world.BeastsSlainTotal - s0}"
                    + $" · 噬人 {world.DevouredTotal - d0} · 坐化 {world.PassedAwayTotal - p0}");
                Console.WriteLine($"        累计层进 {layerTotal} · 破门 {gateBroken} · 恒等误差 {err}");
                g0 = world.HerbGatheredTotal; s0 = world.BeastsSlainTotal;
                d0 = world.DevouredTotal; p0 = world.PassedAwayTotal;
            }
        }

        // 终判：账平是硬门槛；各组形态分类（生态学口径）
        var lastPop = world.Cultivators.Count;
        var flowing = world.HerbGatheredTotal - g0 + world.BeastsSlainTotal - s0
                    + world.DevouredTotal - d0 + world.PassedAwayTotal - p0 > 0;
        var form = tag switch
        {
            'A' when !flowing => "死水态（草满自停 · 兽满驻留 · 钱包沉底）",
            'B' when lastPop == 0 => "一世终局（归天完毕 · 回死水）",
            'C' when lastPop > 0 && flowing => $"活循环（人口 {popMin}~{popMax} 振荡）",
            _ => "未分类（见末窗数据）",
        };
        Console.WriteLine($"  终态：{form} · 末窗人口 {lastPop} · 误差峰值 {errMax}");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 账本漂移");
        return ok;
    }

    /// <summary>终局修为分布：按天梯逐境逐层计数（含零人层，便于看头尾）。</summary>
    private static string RealmBreakdown(WildsWorld world)
    {
        var ladder = world.Ladder;
        var parts = new List<string>();
        for (var r = 0; r < ladder.Realms.Count; r++)
        {
            var layers = ladder.LayerCount(r);
            var cells = new List<string>();
            for (var l = 0; l < layers; l++)
            {
                var n = world.Cultivators.Count(m => m.RealmIndex == r && m.Layer == l);
                cells.Add($"{ladder.Realms[r].LayerNames[l]} {n}");
            }
            var realmTotal = world.Cultivators.Count(m => m.RealmIndex == r);
            parts.Add($"{ladder.Realms[r].Name} {realmTotal} 人（{string.Join(" · ", cells)}）");
        }
        var outside = world.Cultivators.Count(m => m.RealmIndex < 0 || m.RealmIndex >= ladder.Realms.Count);
        if (outside > 0) parts.Add($"天梯外 {outside} 人");
        return string.Join(" ｜ ", parts);
    }

    private static long HerbQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var h in world.Herbs) sum += h.Stored.Strands;
        return sum;
    }

    /// <summary>盘口最好价：最高「付得起」的求购价（喊价随身家——身家不够的喊价不算盘口）；
    /// 无人付得起返回 null（挂锚价等富客）。</summary>
    private static int? BestAffordableBid(ChiefMarket market, WildsWorld world, string manualName)
    {
        var best = market.ManualBuyOrdersOf(manualName)
            .Where(o => world.Cultivators.Contains(o.Buyer) && o.Buyer.Stones >= o.BidStones)
            .Select(o => (int?)o.BidStones).DefaultIfEmpty(null).Max();
        return best;
    }

    private static long BeastQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var b in world.Beasts) sum += b.Stored.Strands;
        return sum;
    }
}
