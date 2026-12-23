using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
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
    private const long Pool = 100_000;      // 立账之盘（缕）
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int FarmPop = 4;          // D 组目标人口（草 3 株位的承载力——小村）
    private const long HerbMatureStrands = 300; // D 组养草线：蓄到 300 缕才采（幼草留着长——浅采留青）
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const double ParityPerStrand = 0.01; // 平价：1 石=100 缕封灵（价目拍板项——实验口径）
    private const int ManualAskStones = 30;   // 孤本上价（悟者要价——锚原价目「吐纳诀 30 石」；真价留拍板）
    private const int RawIngestPercent = 50; // 生食转化率（灵谷/灵草直接服用半损——形态损耗非税；
                                             // 丹药全额——转化率差＝炼丹师行业存在的理由，2026-12-23 拍板）

    public static int Run(ulong seed, long ticks)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"盘 {Qi.Of(Pool)} 缕 · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        ok &= RunFarmGroup(seed ^ 0x4B5D, ticks);
        Console.WriteLine(ok ? "════════ 全组账平 · 实验通过 ════════" : "════════ FAIL：账漂或判据不达 ════════");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// D 组 · 农耕文明（拍板 1）：文明能不能打破 C 组的磨盘？
    /// 实验假设（均待拍板成规则，先记档跑数）：
    ///   ① **灵石无初值**（2026-12-23 拍板）——石头只从矿里劳动铸出（徒手起挖：百缕灵气为工本）；
    ///   ② 价目——卖货 1 石/缕（同政三测试口径）、田契 20 石；
    ///   ③ 无拾遗规则——人死灵石遗落原地（地上散石，封灵仍占盘）、田契悬空、矿与田不灭（公器）。
    /// 代理策略：**养草**（蓄到 300 缕才采——浅采留青，幼草留着长）→ 采回不生吃、全额攒体内
    /// （防身实力＋开田资本）→ 粮有余（150 缕）卖 20 缕换 20 石买契（市钱袋的石头源头＝矿）→
    /// 下种 100 → 年满收 200（入体吃半——收成是生灵粮）；矿工徒手起挖铸石、石 ≥40 复投（留契本）；
    /// 每息试炼一层。
    /// 审计为扩展口径（含田种苗/矿工石/全部灵石封灵/遗落散石——world.Audit 只核荒野侧）。
    /// </summary>
    private static bool RunFarmGroup(ulong seed, long ticks)
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(Pool), new SeededRng(seed));
        var birthSeq = 0;
        var minerIds = new HashSet<long>(); // 职业分工：偶数生为农夫、奇数生为矿工（2 农 2 矿的小村）
        for (var i = 0; i < FarmPop; i++)
        {
            var m = world.BirthMortal($"初代{i + 1}");
            if (i % 2 == 1) minerIds.Add(m.Id.Serial);
        }

        var chief = world.Cultivators[0];
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        var plot = world.OpenFarm("青禾村灵田", "灵谷", market); // 田契接线：无契不种（作物＝灵谷）
        var mine = world.OpenMine("青禾村矿洞");
        var auditPool = Pool;                                    // 无初值——盘就是天地的 10 万缕
        long groundedStones = 0;                                 // 遗落原地待拾遗的散石（枚）

        Console.WriteLine("\n── D · 农耕文明（村长立市 · 灵石无初值 · 徒手起挖铸石 · 买契开田）──");
        var errMax = 0L;
        long layerTotal = 0, gateBroken = 0, deedsIssued0 = 0;
        var emerged = new List<string>(); // 涌·一：痛点生技艺的涌现时序（技艺@年）
        var trades = new List<string>();  // 市·六：孤本换手时序（年·诀 石数——点对点给悟者/殁后回收）
        long popMin = long.MaxValue, popMax = 0;
        long? firstLabour = null, firstHarvest = null, firstStone = null; // 探针：矿启动时刻
        var peakLayer = 0;

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            foreach (var m in world.Cultivators.ToList())
            {
                // ① 野采·养草（蓄满 300 缕才采——浅采留青；采回即吃：生食半损——形态损耗）
                var mature = world.Herbs.FirstOrDefault(h => h.Stored.Strands >= HerbMatureStrands);
                if (mature != null)
                {
                    var gained = world.GatherHerb(mature, m);
                    if (gained.IsPositive)
                        world.EatRawHerb(m, gained, RawIngestPercent);
                }

                // ①½ 求购吐纳诀（拍板「没悟出来前，就一直有人求购」）：无诀者恒挂求购单——
                // 喊价随身家（出得起的价：身家不足锚价就喊全部身家）；重挂即换价，
                // 挂出即对扫架上孤本（付得起当场成交）。转手接力在换手事件里（见 ManualTraded）
                if (!m.Manuals.Contains(ChiefManual.BreathingName))
                {
                    var bid = Math.Min(ManualAskStones, m.Stones);
                    world.PlaceManualBuyOrder(market, m, ChiefManual.BreathingName, bid);
                }

                // ①¾ 在架者看盘降价（求购在先的卖家面）：孤本压在架上等富客，可穷世的富客
                // 不来而悟者寿有限——最高付得起的求购价是多少就改多少（撤架再上，改完当场
                // 对扫）。穷世贱卖：知识换现钱，现钱换饭
                var myBook = market.Shelf.FirstOrDefault(b => ReferenceEquals(b.Stocker, m));
                if (myBook != null)
                {
                    var best = BestAffordableBid(market, world, myBook.Name);
                    if (best != null && best < myBook.StonePrice)
                    {
                        market.WithdrawManual(m, myBook.Name);
                        world.ListManualForSale(market, m, myBook.Name, best.Value);
                    }
                }

                if (minerIds.Contains(m.Id.Serial))
                {
                    // ② 矿工（铸石者）：qi 防身线（160=第一层需求）之上才投井——修炼先于产业
                    //    （探针实证：下井线降到 200 对首投工时刻零影响——启动卡在灵草代谢与
                    //    人口磨盘，不在矿侧，保持原味）；
                    //    没粮修炼就买粮（市平价——挖矿人需要灵稻；实证：吃到下井线反而把口袋
                    //    吃进市钱袋——30 石整价成交变少，故守住防身线不贪吃）；石 ≥3 复投复利；
                    //    石 ≥22 资助无田农夫开第一块田（矿业资本×农业生产力）
                    if (m.Qi.Strands >= 260 && mine.Shaft.Count < 2)
                        if (mine.InvestLabour(m) > 0) firstLabour ??= t;
                    if (m.Qi.Strands < 160 && m.Stones >= 2)
                    {
                        var (bought, _) = market.BuyGoods(m, Qi.Of(200), ParityPerStrand);
                        if (bought.IsPositive)
                            world.EatRawHerb(m, bought, RawIngestPercent); // 买的灵谷也是生食——过消化
                    }
                    if (m.Stones >= 3 && mine.Shaft.Count < 2)
                        mine.InvestStone(m);
                    var landless = world.Cultivators.FirstOrDefault(x =>
                        !minerIds.Contains(x.Id.Serial) && market.DeedCount(x) == 0);
                    // 求诀预留：未得吐纳诀者先攒 30 石求购（求购在先——层进之门的入场券），
                    // 资助在其后（攒够入场券，余钱才散给无田人）
                    var reserve = m.Manuals.Contains(ChiefManual.BreathingName) ? 0 : ManualAskStones;
                    if (m.Stones >= 22 + reserve && landless != null)
                    {
                        m.SpendStones(20);
                        landless.ReceiveStones(20);
                    }
                }
                else
                {
                    // ③ 农夫（种田人）：饿荒季也买粮（农夫互保——对流救命活到开田）；
                    //    石 ≥20 买契（矿工资助或卖粮所得）；防身线之上才下种（种 100 年收 200，
                    //    收成入体过消化——生食半损：无丹文明的天花板由此显形）；余粮上市换石（矿工买粮的对流端）；
                    //    求购灵农诀（求购在先——季长 12→8 的实效，种田人值得攒钱求）
                    if (!m.Manuals.Contains(EmergenceCatalog.FarmingManual))
                        world.PlaceManualBuyOrder(market, m, EmergenceCatalog.FarmingManual,
                            Math.Min(ManualAskStones, m.Stones));
                    if (m.Qi.Strands < 160 && m.Stones >= 2)
                    {
                        var (bought, _) = market.BuyGoods(m, Qi.Of(200), ParityPerStrand);
                        if (bought.IsPositive)
                            world.EatRawHerb(m, bought, RawIngestPercent); // 农夫互保买的粮同样生食
                    }
                    if (m.Stones >= 20 && market.DeedCount(m) == 0)
                        market.BuyLandDeed(m, world.Tick);
                    if (market.DeedCount(m) > 0)
                    {
                        if (m.Qi.Strands >= 260 && plot.Crops.Count < 3)
                            plot.Plant(m, Qi.Of(100));
                        var harvest = plot.HarvestAll(m);
                        if (harvest.IsPositive)
                            world.EatRawHerb(m, harvest, RawIngestPercent); // 灵谷生食半损——丹药全额（炼丹师的饭）
                    }
                    if (m.Qi.Strands >= 300)
                        market.SellGoods(m, Qi.Of(100), ParityPerStrand);
                }
                world.Cultivate(m);
                peakLayer = Math.Max(peakLayer, m.RealmIndex * 100 + m.Layer);
            }
            // ④ 矿（年满采石：石最多的矿工下镐——谁采归谁）
            var miner = world.Cultivators.Where(x => minerIds.Contains(x.Id.Serial))
                .OrderByDescending(x => x.Stones).FirstOrDefault();
            if (miner != null)
                if (mine.HarvestAll(miner) > 0) firstHarvest ??= t;
            if (firstStone == null && world.Cultivators.Any(x => x.Stones >= 30)) firstStone = t;
            if (world.Cultivators.Count < FarmPop && t % 12 == 0)
            {
                var baby = world.BirthMortal($"第{++birthSeq}生");
                if (birthSeq % 2 == 0) minerIds.Add(baby.Id.Serial);
            }

            // 事件流：遗落散石（坐化+兽噬）与层进/破门（每息收防漏）
            foreach (var e in world.DequeueEvents())
            {
                if (e is WildsMortalPassedAway p) groundedStones += p.StonesLeft;
                else if (e is WildsCultivatorDevoured d) groundedStones += d.StonesLeft;
                else if (e is RealmLayerCultivated) layerTotal++;
                else if (e is RealmGateBroken) gateBroken++;
                else if (e is KnowledgeEmerged k)
                {
                    emerged.Add($"{k.ManualName}（{k.Tick / 12}年·{k.Pain}）");
                    // 悟出即上架即对扫（拍板「悟出来，就立马卖出呀」＋求购在先）：悟者当场把孤本
                    // 摆上书架——挂价看盘（当场按最高付得起的求购价卖：市场穷就先贱卖拿现钱，
                    // 无人出价就挂锚价等富客——孤本在架上不随人灭）
                    var stocker = world.Cultivators.FirstOrDefault(x => x.Id == k.Id);
                    if (stocker != null)
                        world.ListManualForSale(market, stocker, k.ManualName,
                            BestAffordableBid(market, world, k.ManualName) ?? ManualAskStones);
                }
                else if (e is ManualTraded mt)
                {
                    trades.Add($"{mt.Tick / 12}年·{mt.ManualName} {mt.Stones} 石{(mt.Seller == null ? "·回收" : "")}"); // 殁后成交——对价归回收线
                    // 转手即上架（孤本流转——学会的人数＝交易次数）：买家当场把自己的那份挂回架上，
                    // 挂价看盘——盘口有人就再卖一手，没人就挂锚价等富客
                    var holder = world.Cultivators.FirstOrDefault(x => x.Id == mt.Buyer);
                    if (holder != null && !market.Shelf.Any(b => b.Name == mt.ManualName))
                        world.ListManualForSale(market, holder, mt.ManualName,
                            BestAffordableBid(market, world, mt.ManualName) ?? ManualAskStones);
                }
            }

            // 扩展审计：真恒等式 auditPool == 钱包 + 荒野持有 + 田种苗 + 矿工石 + 石总枚×100
            // （world.Audit 只核荒野侧——田/矿/石为产业侧，此处并账）
            long farmSeed = 0, mineShaft = 0, stonesAll = groundedStones + market.StoneStock;
            foreach (var f in world.Farms) farmSeed += f.SeedHoldings;
            foreach (var g in world.Mines) mineShaft += g.ShaftHoldings;
            foreach (var m in world.Cultivators) stonesAll += m.Stones;
            var fullError = world.Audit().IdentityError - farmSeed - mineShaft - stonesAll * 100
                          + (auditPool - Pool);
            errMax = Math.Max(errMax, Math.Abs(fullError));

            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                var aliveDeeds = 0;
                foreach (var m in world.Cultivators) aliveDeeds += market.DeedCount(m);
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 田 {plot.Crops.Count} 株/{plot.SeedHoldings} 缕 · 矿 {mine.Shaft.Count} 工石"
                    + $" · 市钱袋 {market.StoneStock} 石 · 粮仓 {market.Granary.Strands} 缕"
                    + $" · 石在册 {stonesAll - groundedStones} + 遗落 {groundedStones} 枚"
                    + $" · 活契 {aliveDeeds}/{market.DeedsIssuedTotal - deedsIssued0}");
                Console.WriteLine($"        累计层进 {layerTotal} · 破门 {gateBroken} · 人均寿 {PopStat(world)}"
                    + $" · 噬人 {world.DevouredTotal} · 坐化 {world.PassedAwayTotal} · 恒等误差 {fullError}");
            }
        }

        Console.WriteLine($"  技艺涌现：{(emerged.Count == 0 ? "无——知识前夜（无痛点或无人可悟）" : string.Join(" · ", emerged))}");
        Console.WriteLine($"  孤本换手：{(trades.Count == 0 ? "无——求购在先，无人付得起（书留架上等人）" : $"{trades.Count} 笔——{string.Join(" · ", trades.Take(8))}{(trades.Count > 8 ? " …" : "")}")}");
        // 知识在世＝有人习得，或架上有孤本（挂上了就挂上了——知识永远不会灭）
        var breathingAlive = world.Cultivators.Any(m => m.Manuals.Contains(ChiefManual.BreathingName))
            || market.Shelf.Any(b => b.Name == ChiefManual.BreathingName);
        var form = layerTotal == 0
            ? "知识前夜（层进为零——世上无人有吐纳诀：修炼封死，物质循环在转、境界文明为零）"
            : gateBroken > 0
                ? $"文明跃迁完成（破门 {gateBroken} 人 · 层进 {layerTotal} · 孤本传 {market.ManualsSoldTotal} 手）"
                : breathingAlive
                    ? $"文明延续（层进 {layerTotal} · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层 · 孤本传 {market.ManualsSoldTotal} 手——知识在市不在人）"
                    : $"文明断层（层进 {layerTotal} · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层——诀随人灭且架上无书：真灭绝）";
        Console.WriteLine($"  [探针] 首投工 {firstLabour / 12} 年 · 首采石 {firstHarvest / 12} 年 · 首 30 石身家 {firstStone / 12} 年");
        Console.WriteLine($"  终态：{form} · 人口 {popMin}~{popMax} · 误差峰值 {errMax}");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 扩展账漂移");
        return ok;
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
        long? firstLabour = null, firstHarvest = null, firstStone = null; // 探针：矿启动时刻
        var windows = (int)(ticks / WindowTicks);

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 代理行为（快照遍历——兽袭/寿尽会在世界心跳里移人）。
            // 采回即吃：生食转化率 50%（形态损耗——不是税；单村无丹可买，无丹文明的天花板由此显形）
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
                // 事件流：层进/破门计数（顺手清空队列防涨）
                foreach (var e in world.DequeueEvents())
                {
                    if (e is RealmLayerCultivated) layerTotal++;
                    else if (e is RealmGateBroken) gateBroken++;
                }
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 草 {world.Herbs.Count} 株/{HerbQi(world)} 缕 · 兽 {world.Beasts.Count} 头/{BeastQi(world)} 缕"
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
