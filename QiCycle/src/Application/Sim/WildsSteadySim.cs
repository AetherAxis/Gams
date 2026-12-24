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
    private const double ParityPerStrand = 1.0;  // 平价：1 石=1 缕灵气（2026-12-24 改币值——整枚结算更细）
    private const int ManualAskStones = 1000;    // 孤本上价（新币值：1000 石＝旧 10 石；按年入约 100~300 石可负担）
    private const int TuitionStones = 500;       // 传授学费＝锚价之半（书市买不起时的受业来路；学生留 300 石活命本）
    private const long MoneySupplyTarget = 120_000; // 世界局货币供给目标（枚）：1 石=1 灵气，82 人口人均约 1460 石
    private const double RobberyChancePerTick = 0.005; // 每名在册劫修每息对买卖人下手的概率（仅当本息有成交可劫）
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
        var robberyRng = new SeededRng(seed ^ 0x52_4F_42_42_59UL); // 劫修事件骰（与天机骰分开，可复现）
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
        var pen = world.OpenBeastPen("松风兽栏", "松风猎林"); // 兽栏（三章·兽栏）：猎户就地捕获入栏——栏中吸灵/灵肥/改土入世界局

        var slots = new List<RoleSlot>();
        foreach (var mi in mines) slots.Add(new RoleSlot("石脊矿岭", Endeavor.Miner, mine: mi));
        // 鬼修位次在猎户前：兽来幡主先迎（以身饲幡、乡邻为援）——输则兽饱猎户得残局，赢则摄魂入幡
        slots.Add(new RoleSlot("松风猎林", Endeavor.Ghost));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot("松风猎林", Endeavor.Hunter));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot("云集坊", Endeavor.Alchemist));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot("石脊矿岭", Endeavor.Artisan));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot("松风猎林", Endeavor.Artisan));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot("云集坊", Endeavor.Robber)); // 劫修：买卖场上拦路劫袋
        foreach (var p in plots)
            slots.Add(new RoleSlot(p.Location, Endeavor.Farmer, plot: p));
        foreach (var site in sites)
            while (slots.Count(x => x.Site == site.Name) < site.MortalCapacity)
                slots.Add(new RoleSlot(site.Name, Endeavor.Forager));

        var birthSeq = 0;
        foreach (var slot in slots.Where(x => x.Role != Endeavor.Forager))
        {
            var born = world.BirthMortal($"{slot.Site}·{RoleName(slot.Role)}{++birthSeq}", slot.Site);
            if (slot.Role == Endeavor.Ghost) world.GiveSoulBanner(born); // 鬼修一脉传承的万魂幡（摄魂载体）
            slot.Holder = born;
        }

        long errMax = 0, layerTotal = 0, gateBroken = 0;
        long orderMatches = 0, firstOrderYear = 0;
        var emerged = new List<string>();
        var trades = new List<string>();
        long popMin = long.MaxValue, popMax = 0;
        var peakLayer = 0;
        var rawSold = new Dictionary<string, long>();     // 原料产出计数（矿石/符材/兽材）
        var craftedGoods = new Dictionary<string, long>(); // 百工成品产出计数（仙剑/法器/符笔）
        var talismansDrawn = new Dictionary<string, long>(); // 绘符产出计数（引灵封存）
        var factions = new List<Faction>
        {
            new("青禾农社", "农桑互助·义仓周转", "农社"),
            new("百工行会", "矿丹器匠·百工同利", "百工"),
            new("猎妖队", "猎妖除患·悬赏共分", "猎队", minMembers: 4),
        };
        var huntKills = new Dictionary<Cultivator, long>(); // 本年各猎户毙兽数（猎妖队悬赏清算用）
        long luxuryBought = 0;
        long talismanBought = 0, talismanUsed = 0;
        long robberyTotal = 0, robberyWon = 0, robbersSlain = 0, robberyStones = 0, robberyPills = 0, robberyWarded = 0;
        long soulsCaptured = 0, soulsRefined = 0, soulQiRefined = 0;
        long hunterKillsCredited = 0;
        long landSeized = 0;
        long vassalsSworn = 0, vassalTributeStones = 0, tuitionTaught = 0;
        long penCaptured = 0;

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

            // 市用总闸：库存超过周转线（15000 石）时，把超出 10000 石的部分以「市惠」均分给在册居民（每人至多 400 石/年）
            // ——殁后回收/沉淀的灵石回流人手，百业才有钱买丹买诀
            if (t % 12 == 0 && market.StoneStock > 15_000)
                market.DistributeSurplus(world.Cultivators.ToList(), keepReserve: 10_000, perPersonCap: 400);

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

            // 田·六 岁首夺田：每年岁首，力强者（同地散修，实力高旧主两成）可夺弱主之田——
            // 名分与席位对调（强者入农席得田、连株带苗随田走；旧主转散修仍可采集谋生），不动灵气账
            if (t % 12 == 0) landSeized += TrySeizePlots(world, slots);

            // 社·附庸（岁首）：寒门散修自愿投同地最强产业主（一人一主——岁贡一成换人祸互保）；
            // 岁贡随即收（身家一成点对点移石，不足 10 石免贡）
            if (t % 12 == 0)
            {
                vassalsSworn += TrySwearVassals(world, slots);
                vassalTributeStones += world.CollectVassalTributes();
            }

            // 兽栏·岁施改土（三章·兽栏）：肥池年年施入头一块未至上品的药田（固定序——先开的田先得肥，
            // 中/上品梯度逐世纪铺开）；肥是转移不是产出，恒等式不动
            if (t % 12 == 0 && world.Pen != null)
            {
                foreach (var plot in plots)
                    if (world.ImproveSoilWithPen(plot)) break;
            }

            // 市·六 传授（受业）：首诀（吐纳诀）先开受业——书市买得起的先走书市（求购在先照旧），
            // 书市无望（无书/买不起）而同地有自悟老师在世，学费＝锚价之半（留 300 石活命本才收徒）；
            // 余诀暂只走书市——扩散速度留观察（逐项放开的涌现口径）
            tuitionTaught += TryTeachManuals(world, market);

            // 势力：三社各自成社——条件成熟即涌现；此后每年行「义仓」：富余者纳会费、寒门者得周济（点对点移石、不设账外库）
            ProcessFactions(factions, slots, world, t, huntKills);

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
                    case Endeavor.Artisan: ActArtisan(world, market, m, slot, t, craftedGoods, talismansDrawn); break;
                    case Endeavor.Robber: ActRobber(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Ghost: ActGhost(world, market, m, slot, t, rawSold); break;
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
                ConsumePills(world, market, m, savingForManual, ref luxuryBought, ref talismanBought, slot.Role);
                if (!world.Cultivators.Contains(m)) continue;
                peakLayer = Math.Max(peakLayer, m.RealmIndex * 100 + m.Layer);
            }

            // 劫修拦路：本息有买卖成交者即有机会被劫修盯上——劫修挑最弱的买卖人下手，
            // 但偶有贪心挑最肥者（易踢铁板伏诛）；胜负与拾袋由领域 Ambush 结算
            RunRobberies(world, slots, robberyRng);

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
                    var newborn = world.BirthMortal($"{site.Name}·{RoleName(pick.Role)}{++birthSeq}", site.Name);
                    if (pick.Role == Endeavor.Ghost) world.GiveSoulBanner(newborn);
                    pick.Holder = newborn;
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
                else if (e is RobberyResolved rr)
                {
                    robberyTotal++;
                    if (rr.Warded) robberyWarded++;
                    else if (rr.RobberWon) { robberyWon++; robberyStones += rr.StonesLooted; robberyPills += rr.PillsLooted; }
                    else robbersSlain++;
                }
                else if (e is TalismanUsed) talismanUsed++;
                else if (e is SoulCaptured) soulsCaptured++;
                else if (e is SoulRefined sr) { soulsRefined++; soulQiRefined += sr.ReleasedQi.Strands; }
                else if (e is BeastCapturedToPen) penCaptured++;
                else if (e is WildsBeastSlain bs)
                {
                    // 除妖记功：不论猎户主动搏杀还是守土自卫毙兽，凡猎户席位斩杀皆记本年猎获
                    var hunter = slots.FirstOrDefault(s => s.Role == Endeavor.Hunter
                        && s.Holder != null && s.Holder.Id == bs.VictorId)?.Holder;
                    if (hunter != null && world.Cultivators.Contains(hunter))
                    {
                        huntKills[hunter] = huntKills.GetValueOrDefault(hunter) + 1;
                        hunterKillsCredited++;
                    }
                }
                else if (e is ManualTraded mt)
                {
                    trades.Add($"{mt.Tick / 12}年·{mt.ManualName} {mt.Stones} 石{(mt.Seller == null ? "·回收" : "")}");
                    var holder = world.Cultivators.FirstOrDefault(x => x.Id == mt.Buyer);
                    if (!market.Shelf.Any(b => b.Name == mt.ManualName))
                    {
                        if (holder != null)
                            world.ListManualForSale(market, holder, mt.ManualName,
                                BestAffordableBid(market, world, mt.ManualName) ?? ManualAskStones);
                        else // 买主同息殁于劫/兽：孤本不随人灭——归架上无主书（价按原成交价，知识永不灭）
                            market.StockManual(new ChiefManual(mt.ManualName,
                                Math.Min(ManualAskStones, Math.Max(1, mt.Stones))));
                    }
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
                var manuals = string.Join("/", new[] { ChiefManual.BreathingName, EmergenceCatalog.FarmingManual, EmergenceCatalog.MineGuardArray, EmergenceCatalog.SmithingManual, EmergenceCatalog.Tier1PillRecipe, EmergenceCatalog.CorePillRecipe, EmergenceCatalog.GhostManualName }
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
        Console.WriteLine($"  终态：{finalRealm} · 人口 {popMin}~{popMax} · 毙兽 {world.BeastsSlainTotal} · 误差峰值 {errMax}");
        Console.WriteLine($"  终局修士：{world.Cultivators.Count} 人 · 修为分布：{RealmBreakdown(world)}");
        var roleStones = string.Join(" ｜ ", slots
            .Where(x => x.Holder != null && world.Cultivators.Contains(x.Holder))
            .GroupBy(x => x.Role)
            .Select(g => $"{RoleLabel(g.Key)} {g.Sum(x => (long)x.Holder!.Stones)} 石/{g.Select(x => x.Holder).Distinct().Count()} 人"));
        var maxHolder = world.Cultivators.OrderByDescending(m => m.Stones).FirstOrDefault();
        var liveStones = StonesLive(world, market);
        Console.WriteLine($"  灵石分布：{roleStones} ｜ 市钱袋 {market.StoneStock} 石 · 在册 {liveStones} 枚"
            + $" · 最多一人 {(maxHolder?.Stones ?? 0)} 石（{(liveStones > 0 ? (maxHolder?.Stones ?? 0) * 100.0 / liveStones : 0):0.0}%）");
        Console.WriteLine($"  灵石消费：百工成品祭炼 {luxuryBought} 件 · 买符护身 {talismanBought} 张 · 用符做功归天 {talismanUsed} 次 · 在册上限 {MoneySupplyTarget} 枚 · 三社义仓周转 {factions.Sum(f => f.AidOut)} 石 · 夺田易主 {landSeized} 次 · 传授受业 {tuitionTaught} 人次 · 附庸投靠 {vassalsSworn} 人次/岁贡 {vassalTributeStones} 石");
        Console.WriteLine($"  劫修劫案：共 {robberyTotal} 起 · 劫修得手 {robberyWon} 起（夺袋 {robberyStones} 石/{robberyPills} 丹）· 劫修伏诛 {robbersSlain} 人 · 灵符挡劫 {robberyWarded} 起");
        Console.WriteLine($"  鬼修万魂幡：擒魂 {soulsCaptured} 魂 · 炼魂 {soulsRefined} 次（化气 {soulQiRefined} 缕） · 猎户记功 {hunterKillsCredited} 头");
        Console.WriteLine($"  兽栏：捕获 {penCaptured} 头 · 栏中 {world.Pen?.Beasts.Count ?? 0} 头（帮手 {world.Pen?.Beasts.Count(b => b.IsFarmHelper) ?? 0} 头）· 改土 {plots.Count(p => p.SoilGrade > 0)} 块（中品 {plots.Count(p => p.SoilGrade == 1)} · 上品 {plots.Count(p => p.SoilGrade == 2)}）· 灵肥沉淀入土 {world.Pen?.AppliedToSoil.Strands ?? 0} 缕 · 天地钱包余 {world.WalletBalance.Strands} 缕");
        foreach (var f in factions)
        {
            var state = f.FoundedYear == 0 ? "未立" : $"第 {f.FoundedYear} 年立社";
            var bounty = f.BountyOut > 0 ? $" · 除妖悬赏累计 {f.BountyOut} 石/{f.BountyCount} 头" : "";
            Console.WriteLine($"  势力：{f.Name}（{state} · {f.Creed} · 现有成员 {f.LiveMembers}）"
                + $" · 义仓岁入累计 {f.DuesIn} 石 · 周济累计 {f.AidOut} 石/{f.AidCount} 人次{bounty}");
        }
        Console.WriteLine("  百工产出：" + string.Join(" · ", CraftCatalog.All
            .Where(r => !CraftCatalog.IsTalisman(r.Product))
            .Select(r => $"{r.Product}{(craftedGoods.TryGetValue(r.Product, out var c) ? c : 0)}")));
        Console.WriteLine("  绘符产出：" + string.Join(" · ", GoodCatalog.Talismans.Select(u =>
            $"{u.Crop}{(talismansDrawn.TryGetValue(u.Crop, out var c) ? c : 0)}"))
            + $" · 引灵封存（一符一画锁灵 {TalismanRules.LockTicks} 息）");
        Console.WriteLine("  原料产出：" + string.Join(" · ", GoodCatalog.Raw
            .Where(u => u.Family is "矿石" or "符材" or "兽材")
            .Select(u => $"{u.Crop}{(rawSold.TryGetValue(u.Crop, out var c) ? c : 0)}")));
        Console.WriteLine("  生态自检：封闭账平（零输入/零泄漏）· 生产者（田/野草/矿脉/兽材/符材）→ 消费者（修士/丹师/猎户/器师）→ 分解者（坐化/溃散/袋消散归钱包）"
            + $" · 抑制：限株/兽上限/人口承载/超载兽压/矿衰/灵石在册上限{MoneySupplyTarget}/野草杂料抛售抑制"
            + " · 促进：丹药/七诀实效（含鬼修诀）/聚落互保/同地寒门拾遗/市惠均分/百工祭炼/三社义仓 · 劫修劫袋/鬼修摄魂炼魂");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 扩展账漂移");
        return ok;
    }

    private enum Endeavor { Farmer, Miner, Hunter, Alchemist, Artisan, Robber, Ghost, Forager }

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
        public long BountyOut { get; set; }
        public long BountyCount { get; set; }
        public int MinMembers { get; }
        public Faction(string name, string creed, string key, int minMembers = 6)
        { Name = name; Creed = creed; Key = key; MinMembers = minMembers; }
    }

    /// <summary>田·六 岁首夺田（岁首行一次）：同地散修若比田主强两成，可夺其田——
    /// 强者入农席、旧主转散修（席位对调，人口与产业不空）；连株带苗随田走，同田冷却由 LandRules 管。
    /// 两成门槛与夺成判定走领域 <see cref="WildsWorld.SeizeLandIfOutmatches"/>（一条一测）。</summary>
    private static long TrySeizePlots(WildsWorld world, List<RoleSlot> slots)
    {
        long seized = 0;
        foreach (var farmerSlot in slots.Where(s => s.Role == Endeavor.Farmer && s.Plot != null))
        {
            var plot = farmerSlot.Plot!;
            var holder = farmerSlot.Holder;
            if (holder == null || !world.Cultivators.Contains(holder)) continue;
            var challengerSlot = slots
                .Where(s => s.Role == Endeavor.Forager && s.Site == plot.Location
                    && s.Holder != null && world.Cultivators.Contains(s.Holder)
                    && s.Holder!.Id != plot.Holder)
                .OrderByDescending(s => world.StrengthOf(s.Holder!))
                .ThenBy(s => s.Holder!.Id.Serial)
                .FirstOrDefault();
            if (challengerSlot == null) continue;
            var challenger = challengerSlot.Holder!;
            if (!world.SeizeLandIfOutmatches(plot, challenger, marginPercent: 20)) continue;
            farmerSlot.Holder = challenger;   // 强者入农席得田
            challengerSlot.Holder = holder;   // 旧主转散修
            seized++;
        }
        return seized;
    }

    /// <summary>社·附庸（岁首）：寒门散修（&lt;300 石、未投靠）自愿投同地最强产业主
    /// （农/矿/猎/丹/器——劫修鬼修是邪途不可投）；一人一主，主可多附庸。投靠零对价。</summary>
    private static long TrySwearVassals(WildsWorld world, List<RoleSlot> slots)
    {
        long sworn = 0;
        foreach (var foragerSlot in slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null))
        {
            var forager = foragerSlot.Holder!;
            if (!world.Cultivators.Contains(forager)) continue;
            if (forager.Stones >= 300) continue;          // 寒门才投靠（有钱的散修自立）
            if (world.LiegeOf(forager) != null) continue; // 一人一主
            var liege = slots
                .Where(s => s.Site == foragerSlot.Site
                    && s.Role is not (Endeavor.Robber or Endeavor.Ghost or Endeavor.Forager)
                    && s.Holder != null && world.Cultivators.Contains(s.Holder!)
                    && s.Holder!.Id != forager.Id)
                .Select(s => s.Holder!)
                .Distinct()
                .OrderByDescending(h => world.StrengthOf(h))
                .FirstOrDefault();
            if (liege == null) continue;
            if (world.SwearVassal(forager, liege)) sworn++;
        }
        return sworn;
    }

    /// <summary>市·六 传授（受业）：首诀（吐纳诀）——书市买得起的先走书市（求购在先照旧）；
    /// 书市无望（无书/买不起）而同地有自悟老师在世，学费＝锚价之半（学生留 300 石活命本才收徒）。
    /// 受业者不可再教（教权只在自悟名册）；老师殁则此路断——学费通道随老师生灭。</summary>
    private static long TryTeachManuals(WildsWorld world, ChiefMarket market)
    {
        long taught = 0;
        var name = ChiefManual.BreathingName;
        var book = market.Shelf.FirstOrDefault(b => b.Name == name);
        foreach (var student in world.Cultivators
                     .Where(m => !m.Manuals.Contains(name) && m.Stones >= TuitionStones + 300)
                     .ToList())
        {
            if (book != null && book.StonePrice <= student.Stones) continue; // 书市买得起——先走书市
            var teacher = world.Cultivators
                .Where(t => t != student && t.AuthoredManuals.Contains(name)
                    && world.LocationOf(t) == world.LocationOf(student))
                .FirstOrDefault();
            if (teacher == null) continue;
            if (world.TeachManual(teacher, student, name, TuitionStones)) taught++;
        }
        return taught;
    }

    private static bool IsFarmSite(string site) => site is "青禾原" or "垂柳泽" or "寒泉涧"
        or "赤阳坡" or "紫髓谷" or "玉髓潭";

    private static bool BelongsTo(string key, RoleSlot slot)
        => key == "农社"
            ? slot.Role == Endeavor.Farmer || (slot.Role == Endeavor.Forager && IsFarmSite(slot.Site))
            : key == "猎队"
                ? slot.Role == Endeavor.Hunter || (slot.Role == Endeavor.Forager && slot.Site == "松风猎林")
                : slot.Role is Endeavor.Miner or Endeavor.Alchemist or Endeavor.Artisan
                    || (slot.Role == Endeavor.Forager && !IsFarmSite(slot.Site) && slot.Site != "松风猎林");

    /// <summary>
    /// 势力自治：三大生产群落（青禾农社＝灵农＋农地散修；百工行会＝矿/丹/器＋工坊散修；
    /// 猎妖队＝猎户＋猎林散修）条件成熟即立社；每年义仓周转——殷实者按身家纳会费
    /// （农社/百工：≥3000 石纳 100＋(身家−3000)/5 封顶 1000、留 3000 石底；猎队赏金行会口径：
    /// ≥200 石纳 20＋(身家−200)/5 封顶 200、留 200 石底），先补寒门买诀（差多少补多少、每人至多 300 石）；
    /// 猎妖队先兑除妖悬赏（每毙一头 100 石、每人每年至多 3 头、未兑跨年累计）；
    /// 余石按贫富次序以 100 石一手逐石周济（点对点移石，无账外库、不增不减）。
    /// </summary>
    private static void ProcessFactions(List<Faction> factions, List<RoleSlot> slots, WildsWorld world,
        long tick, Dictionary<Cultivator, long> huntKills)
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
                if (members.Count >= f.MinMembers
                    && members.Any(m => m.Manuals.Count > 0)
                    && members.Sum(m => m.Stones) >= 800)
                {
                    f.FoundedYear = (int)(tick / 12);
                    Console.WriteLine($"  势力涌现：{f.Name}（第 {f.FoundedYear} 年 · {f.Creed} · 成员 {members.Count}）");
                }
                continue;
            }
            if (tick % 12 != 0 || members.Count == 0) continue;

            // 会费：农社/百工只向殷实者（≥3000 石）征收 100＋(身家−3000)/5，封顶 1000，留 3000 石底子——
            // 既不让人囤石成山，也不夺寒门买诀本钱与高阶修士攒九转丹的指望。
            // 猎妖队是赏金行会：成员薄有积蓄（≥200 石）即纳 20＋(身家−200)/5，封顶 200，留 200 石底——
            // 会费先兑除妖悬赏、余者周济（取之于猎户、用之于猎户）
            long pot = 0;
            var dueFloor = f.Key == "猎队" ? 200 : 3000;
            var dueBase = f.Key == "猎队" ? 20 : 100;
            var dueCap = f.Key == "猎队" ? 200 : 1000;
            foreach (var m in members)
            {
                if (m.Stones < dueFloor) continue;
                var due = (int)Math.Min(dueCap, dueBase + (m.Stones - dueFloor) / 5);
                due = Math.Min(due, m.Stones - dueFloor);
                if (due <= 0) continue;
                m.SpendStones(due);
                pot += due;
                f.DuesIn += due;
            }
            if (pot <= 0) continue;

            // 猎妖除患悬赏（先于周济发——猎户拿命换的赏钱不能被人头周济挤没）：
            // 本年每毙一头妖 100 石（多杀多得、每人每年至多 3 头，出自会费；点对点，无账外库）
            if (f.Key == "猎队" && pot > 0)
            {
                foreach (var hunter in members.OrderByDescending(x => huntKills.GetValueOrDefault(x))
                    .ThenBy(x => x.Id.Serial))
                {
                    if (pot <= 0) break;
                    var kills = huntKills.GetValueOrDefault(hunter);
                    if (kills <= 0) continue;
                    var heads = (int)Math.Min(Math.Min(pot / 100, kills), 3);
                    var bounty = heads * 100;
                    if (bounty <= 0) continue;
                    hunter.ReceiveStones(bounty);
                    pot -= bounty;
                    f.BountyOut += bounty;
                    f.BountyCount += heads;
                    huntKills[hunter] = kills - heads; // 余功留待来年（欠账不清零——赏钱总会发到）
                }
            }

            // 周济一：先补买诀缺口（世上已有此诀而自己还缺、石不足 1000——差多少补多少，每人至多 300 石）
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
                var give = (int)Math.Min(Math.Min(pot, ManualAskStones - m.Stones), 300);
                if (give <= 0) continue;
                m.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
                f.AidCount++;
            }

            // 周济二：余石以 100 石为一手给最寒者（先补到 1000 石；都过线后仍按最贫次序轮济——钱必须流起来）
            var guard = 0;
            while (pot > 0 && members.Count > 0 && guard++ < 2000)
            {
                var recipient = members
                    .OrderBy(x => x.Stones).ThenBy(x => x.Id.Serial)
                    .First();
                var give = (int)Math.Min(100, pot);
                recipient.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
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
        if (tick % 12 == 0)
        {
            // 猎户殁后旧账清掉；在册猎户的未兑猎功跨年累计（今年无会费，来年一并兑）
            foreach (var dead in huntKills.Keys.Where(k => !world.Cultivators.Contains(k)).ToList())
                huntKills.Remove(dead);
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
        Endeavor.Robber => "劫修",
        Endeavor.Ghost => "鬼修",
        _ => "散修",
    };

    private static string RoleName(Endeavor role) => role switch
    {
        Endeavor.Farmer => "农",
        Endeavor.Miner => "矿",
        Endeavor.Hunter => "猎",
        Endeavor.Alchemist => "丹",
        Endeavor.Artisan => "器",
        Endeavor.Robber => "劫",
        Endeavor.Ghost => "鬼",
        _ => "散",
    };

    /// <summary>野草（杂料）兜售抑制：仓里杂料已积压（≥3000 缕）且自己买诀本钱已够（≥1000 石）就停止抛售——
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
            case Endeavor.Ghost:
                if (!m.Manuals.Contains(EmergenceCatalog.GhostManualName)
                    && market.Shelf.Any(b => b.Name == EmergenceCatalog.GhostManualName))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.GhostManualName, Math.Min(ManualAskStones, m.Stones));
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
        if (StonesLive(world, market) < MoneySupplyTarget && m.Stones < 2400 && mine.Shaft.Count < 2)
        {
            for (var i = 0; i < 2 && mine.Shaft.Count < 2; i++)
            {
                if (m.Qi.Strands >= 140)
                {
                    if (mine.InvestLabour(m) <= 0) break;
                }
                else if (m.Stones >= 200)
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
        // 兽栏·捕获（三章·兽栏）：栏未满逢兽不杀改捕（驯服不是搏杀；捕了这头不产兽材不计猎功——
        // 喂养栏、肥田改土是猎户对聚落的年贡之一；栏满即停，余兽照旧杀）
        var captured = false;
        if (world.Pen is { } livePen && livePen.Beasts.Count < livePen.Capacity)
        {   // 驯服口径＝域内裸实力（StrengthOf）：驯得服的里挑最壮的捕；捕不着这头再论杀
            var subduable = world.BeastsAt(slot.Site)
                .Where(b => b.Stored.Strands <= world.StrengthOf(m))
                .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
            if (subduable != null) captured = world.CaptureBeast(subduable, m);
        }
        var killed = !captured && target != null && world.HuntBeast(target, m);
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
        long tick, Dictionary<string, long> crafted, Dictionary<string, long> drawn)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        if (tick % 12 != 0) return;
        // 绘符（2026-12-24 新律）：无笔先买笔（架上有 符笔、留底买得起）→ 持笔/未锁/有诀则画一张
        // （符身自市仓取、差额引天地灵气封存；锁灵一年——战力伤员口径、不闯门）
        if (m.BrushDurability <= 0) TryBuyBrush(world, market, m);
        if (m.BrushDurability > 0 && m.QiLockedUntil <= world.Tick)
        {
            foreach (var talisman in GoodCatalog.Talismans)
            {
                if (market.PillShelf.Count(p => p.Name == talisman.Crop) >= 1) continue; // 一符一售
                var made = world.CraftTalisman(market, m, talisman.Crop);
                if (made != null) { Increment(drawn, talisman.Crop, 1); return; } // 画一张即本年之功（锁灵）
            }
        }
        // 无笔且架上亦无笔：先造一支（百工方——灵墨/朱砂/妖筋/妖兽血）
        if (m.BrushDurability <= 0 && market.PillShelf.All(p => p.Name != TalismanRules.BrushName)
            && market.HasCraftIngredientsFor(TalismanRules.BrushName))
        {
            var brush = market.CraftGood(m, TalismanRules.BrushName);
            if (brush != null) { Increment(crafted, TalismanRules.BrushName, 1); return; }
        }
        // 仙剑/法器照旧（合炼守恒——灵符已改走绘符，不再由 CraftGood 造）
        var recipes = CraftCatalog.All;
        var start = (int)((tick / 12 + (long)m.Id.Serial) % recipes.Count);
        for (var k = 0; k < recipes.Count; k++)
        {
            var recipe = recipes[(start + k) % recipes.Count];
            if (CraftCatalog.IsTalisman(recipe.Product) || recipe.Product == TalismanRules.BrushName) continue;
            if (market.PillShelf.Count(p => p.Name == recipe.Product) >= 1) continue; // 器架一件在售即不重造
            if (!market.HasCraftIngredientsFor(recipe.Product)) continue;
            var made = market.CraftGood(m, recipe.Product);
            if (made != null) { Increment(crafted, recipe.Product, 1); break; }
        }
    }

    /// <summary>器师买笔装笔（架上有 符笔、留 100 石底买得起——笔之灵气并入笔格，占盘不变）。</summary>
    private static void TryBuyBrush(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        var brush = market.PillShelf.FirstOrDefault(p => p.Name == TalismanRules.BrushName);
        if (brush == null) return;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, brush);
        if (price <= 0 || m.Stones < price + 100) return;
        var bought = market.BuyPill(m, TalismanRules.BrushName);
        if (bought != null) world.EquipBrush(m, bought);
    }

    /// <summary>
    /// 劫修日常：明面上在云集坊落脚——采草、按年采符材（符纸/灵墨）、余气折杂货卖市，
    /// 一面攒钱买吐纳诀与丹药提升修为；买卖成交后按概率拦路劫袋才是本业横财。
    /// </summary>
    private static void ActRobber(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        if (tick % 12 == 0)
        {
            var list = ForagerGoods(slot.Site);
            if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold, "劫修采办");
        }
        // 留 150 缕自用，余气折杂货卖市（买诀买丹、提升修为后再干）
        const long reserve = 150;
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
    }

    /// <summary>
    /// 鬼修日常：持万魂幡在松风猎林修行——幡中每有一魂即炼魂化气（残灵归体，不增一缕）；
    /// 实力所及主动猎兽（杀兽即吞兽躯＋幡自摄魂），年取兽材寄售换石，余气折杂货；
    /// 鬼修诀由首例摄魂自悟，此后新鬼修须向架上孤本求诀。
    /// </summary>
    private static void ActGhost(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, 80);
        if (m.Souls > 0) world.RefineSoul(m);
        // 以身饲幡：幡主迎最凶的那头（不限杀力——输则身死兽饱、猎户得残局；赢则摄魂入幡、乡邻为援）
        var target = world.BeastsAt(slot.Site)
            .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
        var killed = target != null && world.HuntBeast(target, m);
        if (!world.Cultivators.Contains(m)) return;
        if (killed && tick % 12 == 0)
            ProduceRawAnnual(world, market, m, GoodCatalog.BeastMaterials, tick, rawSold, "鬼修猎获");
        const long reserve = 150;
        if (m.Qi.Strands > reserve && ShouldSellWildMisc(world, market, m))
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
    }

    /// <summary>
    /// 买卖触发劫修：本息刚成交且身上有袋可劫的买卖人成为目标；每名在册劫修每息按
    /// <see cref="RobberyChancePerTick"/> 掷一次——挑最弱的目标下手，少量贪心挑最肥的。
    /// 实力高者胜（领域 Ambush），败者身死、胜者拾储物袋；劫修胜了继续修炼继续干，伏诛则年补新劫修。
    /// </summary>
    private static void RunRobberies(WildsWorld world, List<RoleSlot> slots, SeededRng rng)
    {
        var traders = slots.Where(s => s.Role != Endeavor.Robber && s.Holder != null
                && world.Cultivators.Contains(s.Holder)
                && s.Holder.LastTradeAge == s.Holder.AgeInTicks
                && (s.Holder.Stones > 0 || s.Holder.Pills.Count > 0))
            .Select(s => s.Holder!).ToList();
        if (traders.Count == 0) return;
        var robbers = slots.Where(s => s.Role == Endeavor.Robber && s.Holder != null
                && world.Cultivators.Contains(s.Holder))
            .Select(s => s.Holder!).Distinct().OrderBy(x => x.Id.Serial).ToList();
        foreach (var robber in robbers)
        {
            if (!world.Cultivators.Contains(robber)) continue;
            if (rng.NextDouble() >= RobberyChancePerTick) continue;
            var marked = traders.Where(t => world.Cultivators.Contains(t)
                    && (t.Stones > 0 || t.Pills.Count > 0))
                .OrderBy(t => world.StrengthOf(t)).ThenBy(t => t.Id.Serial).ToList();
            if (marked.Count == 0) break;
            var myPower = world.StrengthOf(robber);
            var prey = marked.Where(t => world.StrengthOf(t) <= myPower).ToList();
            Cultivator? victim;
            var greedy = rng.NextDouble() < 0.1; // 一成贪心：挑最肥的（可能踢铁板）
            if (greedy) victim = marked[^1];
            else if (prey.Count > 0) victim = prey[(int)rng.NextLong(0, prey.Count - 1)]; // 挑一个吃得下的
            else continue; // 没有吃得下的目标——按兵不动
            world.Ambush(robber, victim);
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
            case Endeavor.Ghost:
                list.Add(EmergenceCatalog.GhostManualName);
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
        ref long luxuryBought, ref long talismanBought, Endeavor role)
    {
        if (savingForManual) return; // 攒石买诀优先（无诀不炼——一诀在手胜过几枚散丹）
        var need = world.RootNeedOf(m);
        if (m.Pills.Any(p => !CraftCatalog.IsTalisman(p.Name))) return; // 丹药在身不重买（灵符不算——那是护身符不是口粮）
        // 富而气满者：先买一张灵符护身（消耗品——遇险自动触发做功归天，不是被吸收的），
        // 再买百工成品（仙剑/法器）祭炼护身——钱要有去处，不能只进不出；
        // 留 800 石底子，按阶溢价买架上有货者（高阶器符价高——灵石回流器师与原料卖家）
        if (m.Qi.Strands + m.Digesting.Strands >= need)
        {
            if (m.Pills.All(p => !CraftCatalog.IsTalisman(p.Name))
                && TryBuyTalisman(market, m, minReserve: 800)) talismanBought++;
            if (TryBuyCrafted(world, market, m, minReserve: 800)) luxuryBought++;
            return;
        }
        // 本层气未足：按手头灵石吃口粮丹（量入为出；留 2 倍丹价余石才当饭：固元 375→750、凝元 150→300）
        // 口粮丹按「每石得气」择优（固元 250/375＝0.67 > 凝元 100/150＝0.67 同率；高阶丹一步到位）。
        // 筑基丹与九转金丹是门丹：只由 TryGate 在末层气满时临门购买，不拿来当饭——
        // 否则六~八层修士把架上的门丹吃空，真爬到九层的寒门反而无丹可叩。
        if (m.Stones >= 800 && market.PillShelf.Any(p => p.Name == "固元丹"))
        {
            var p = market.BuyPill(m, "固元丹");
            if (p != null) world.EatPill(m, p);
        }
        else if (m.Stones >= 400 && market.PillShelf.Any(p => p.Name == "凝元丹"))
        {
            var p = market.BuyPill(m, "凝元丹");
            if (p != null) world.EatPill(m, p);
        }
        else if (TryBuyCrafted(world, market, m, minReserve: 1500))
        {
            luxuryBought++;
        }
        else if (m.Stones >= 100 && (m.Stones < 400 || (role == Endeavor.Farmer && m.Qi.Strands < 100)))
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

    /// <summary>买一件百工成品祭炼（架上有货、付得起且留足底石；挑最贵的买——高阶器符先消化，灵石回流器师）。
    /// 灵符与符笔不在此列：符是护身消耗品（TryBuyTalisman 持有）、笔是器师工具（TryBuyBrush 装笔）。</summary>
    private static bool TryBuyCrafted(WildsWorld world, ChiefMarket market, Cultivator m, int minReserve)
    {
        var pick = market.PillShelf
            .Where(p => CraftCatalog.Of(p.Name) != null && !CraftCatalog.IsTalisman(p.Name)
                        && p.Name != TalismanRules.BrushName)
            .Select(p => (p, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, p)))
            .Where(x => x.price > 0 && m.Stones >= x.price + minReserve)
            .OrderByDescending(x => x.price).FirstOrDefault();
        if (pick.p == null) return false;
        var bought = market.BuyPill(m, pick.p.Name);
        if (bought == null) return false;
        world.EatPill(m, bought);
        return true;
    }

    /// <summary>买一张灵符护身（消耗品——持有待险：兽袭/被劫自动触发做功归天；挑买得起的里最贵的一张——高阶符先买）。</summary>
    private static bool TryBuyTalisman(ChiefMarket market, Cultivator m, int minReserve)
    {
        var pick = market.PillShelf
            .Where(p => CraftCatalog.IsTalisman(p.Name))
            .Select(p => (p, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, p)))
            .Where(x => x.price > 0 && m.Stones >= x.price + minReserve)
            .OrderByDescending(x => x.price).FirstOrDefault();
        if (pick.p == null) return false;
        return market.BuyPill(m, pick.p.Name) != null; // 买入随身持有——不是被吸收的（用符走 BurnWardTalisman）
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
