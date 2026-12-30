using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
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
public static partial class WildsSteadySim
{
    private const long Pool = 2_000_000;    // 立账之盘（缕）：2026-12-28 调「活人不是金字塔」终版——钱包触底即杀经济引信
                                            // （野草吸不到灵→枯绝→新生儿挣不到第一缕灵气→底层永久锁死炼气一层→中层断供→塔尖灭）。
                                            // 钱包是全经济唯一泉眼，活气盘必须深到岁入岁出周期（田增益～万缕/年·死亡归天回血滞后）
                                            // 触不到底——200 万缕对百口级世界留足周转深水（全组账平不变）
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int FarmPop = 4;          // D 组目标人口（草 3 株位的承载力——小村）
    private const long HerbMatureStrands = 300; // D 组养草线：蓄到 300 缕才采（幼草留着长——浅采留青）
    private const long GrassLeaveGreenStrands = 100; // 野粟留青线（2026-12-28 拍「草 3000 年全枯」）：野粟蓄到一束灵米当量
                                                     // （100 缕）才可采——幼草留着长。旧口径 1 缕即采（goods 1 缕＝1 份）＝
                                                     // 全镇逐息围猎，42 株草破土 2 息内被薅、存灵永零→兽线饿瘦→凡人野采第一缕灵气断供。
                                                     // 采率不变（草 50 息长成·采一份 100 缕＝旧速率 2 缕/息），只是不掐苗
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const double ParityPerStrand = 1.0;  // 平价：1 灵晶=1 缕灵气（2026-12-24 改币值——整枚结算更细）
    private const long MoneySupplyTarget = 40_000; // 世界局货币供给目标（枚）：1 灵晶=1 灵气·人均约 400 枚 × 百口级人口
                                                   // ——铸币是天地钱包最大的一笔不可逆锁定（原 12 万枚曾把 60 万盘的 1/5 钉进钱袋·钱包归零的推手之一）
    private const double RobberyChancePerTick = 0.005; // 每名在册劫修每息对买卖人下手的概率（仅当本息有成交可劫）
    private const int RawIngestPercent = 70; // 生食转化率（2026-12-27 调参「对口生食半损拖慢低段」——50→70：
                                             // 低段对口生食积累提速 40%，炼丹师优势仍存〔丹全额 100%〕但不再是断崖；
                                             // 账恒平——半损差额本就当场散归天地钱包，比例只改人拿到多少）

    public static int Run(ulong seed, long ticks, bool fromZero = false, bool printRoster = false)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"天地灵气总量 {Qi.Of(Pool)} · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        ok &= RunFarmGroup(seed ^ 0x4B5D, ticks, fromZero, printRoster);
        Console.WriteLine(ok ? "════════ 全组账平 · 实验通过 ════════" : "════════ FAIL：账漂或判据不达 ════════");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// D 组 · 农耕文明（占有制口径，2026-12-23 拍板「没有村长」）：
    /// 实验假设（均待拍板成规则，先记档跑数）：
    ///   ① **灵晶无初值**（2026-12-23 拍板）——灵晶只从矿里劳动铸出（徒手起挖：百缕灵气为工本）；
    ///   ② 价目——卖货 1 灵晶/缕（同政三测试口径）；**田契已废——下种即占**（田·一）；
    ///   ③ 无拾遗规则——坐化走死则袋律（袋落 12 息倒计时，无人捡则消散归还钱包）。
    /// 代理策略：**养草**（蓄到 300 缕才采——浅采留青，幼草留着长）→ 采回不生吃、全额攒体内
    /// （防身实力＋开田资本）→ 粮有余（150 缕）卖 20 缕换 20 灵晶（市钱袋的灵晶源头＝矿）→
    /// 下种 100 → 年满收 200（入体吃半——收成是生灵粮）；矿工徒手起挖铸灵晶、灵晶 ≥40 复投（留契本）；
    /// 每息试炼一层。
    /// 审计为扩展口径（含田种苗/矿工灵晶/全部灵晶封灵/地面袋——world.Audit 只核荒野侧）。
    /// </summary>
    private static bool RunFarmGroup(ulong seed, long ticks, bool fromZero = false, bool printRoster = false)
    {
        // 批十·SimDriver 提取（2026-12-30）：建世界/逐息编排/终局报告全部平移入 WildsSimSession
        // （嵌套会话类·见 WildsSteadySim.Session.cs）——本壳只编排；实验室 CLI 与 game-cs 共用同一会话驱动
        // （漂移纪律的终态：两边同源同账·不立两套）。
        var session = WildsSimSession.Create(seed, fromZero);
        session.StepTicks(ticks);
        return session.WriteReport(printRoster);
    }

    /// <summary>终局人名册（--roster）：按修为等级分组列出每位存活修士的详情——
    /// 职业席位、灵根、年岁/寿元、灵晶、随身灵气、已炼修为、战力、田/矿/丹/符笔/魂幡。</summary>
    private static void PrintRoster(WildsWorld world, ChiefMarket? market,
        List<RoleSlot> slots, IReadOnlyList<FarmPlot> plots, List<Faction> factions)
    {
        var roleOf = new Dictionary<CultivatorId, List<RoleSlot>>();
        foreach (var slot in slots)
        {
            if (slot.Holder == null || !world.Cultivators.Contains(slot.Holder)) continue;
            if (!roleOf.TryGetValue(slot.Holder.Id, out var list)) roleOf[slot.Holder.Id] = list = new();
            list.Add(slot);
        }
        string Describe(Cultivator m)
        {
            var roles = roleOf.TryGetValue(m.Id, out var rs) && rs.Count > 0
                ? string.Join("/", rs.Select(r => RoleLabel(r.Role)).Distinct())
                : "散修";
            var site = world.LocationOf(m) ?? "荒野";
            var realmName = m.RealmIndex < world.Ladder.Realms.Count ? world.Ladder.Realms[m.RealmIndex].Name : $"境{m.RealmIndex}";
            var layerName = m.RealmIndex < world.Ladder.Realms.Count ? world.Ladder.Realms[m.RealmIndex].LayerNames[m.Layer] : $"层{m.Layer}";
            var age = $"{m.AgeInTicks / 12}/{m.LifespanInTicks / 12} 岁";
            var owned = plots.Where(p => p.Holder == m.Id).ToList();
            var extra = new List<string>();
            if (owned.Count > 0)
                extra.Add("田 " + string.Join("、", owned.Select(p => $"{p.Crop}{p.Crops.Count}株/{(p.SoilGrade == 2 ? "上品" : p.SoilGrade == 1 ? "中品" : "凡土")}{(p.HasSpiritGatherArray ? "+聚灵阵" : "")}")));
            var mineSlots = roleOf.TryGetValue(m.Id, out var ms) ? ms.Where(r => r.Mine != null).Select(r => r.Mine!).ToList() : new();
            if (mineSlots.Count > 0)
                extra.Add("矿工灵晶 " + string.Join("/", mineSlots.Select(mi => mi.Shaft.Count)));
            if (m.Pills.Count > 0)
                extra.Add("丹 " + string.Join("、", m.Pills.GroupBy(p => p.Name).Select(g => $"{g.Key}×{g.Count()}")));
            if (m.HasBrush) extra.Add($"符笔({m.BrushQi.Strands}缕)");
            if (m.HasSoulBanner) extra.Add($"万魂幡({m.SoulBannerQi.Strands}缕/{m.Souls}魂)");
            if (m.LianTiHalf > 0) extra.Add(m.LianTiHalf == 1 ? "炼体 半档（血气丹）" : $"炼体 {m.BloodLianTiTier} 档"); // 血气丹＝半档 0.5——别显示成「0 档」
            if (m.QiLockedUntil > world.Tick) extra.Add($"锁灵至{m.QiLockedUntil - world.Tick}息");
            return $"{m.LedgerName} ｜ {realmName}{layerName} ｜ {roles} ｜ 灵根 {m.Root} ｜ {age} ｜ 灵晶 {m.Stones} 灵晶＋{m.LingShi} 灵石 ｜ 随身 {m.Qi.Strands} 缕 ｜ 修为 {m.Invested.Strands} 缕 ｜ 战力 {world.StrengthOf(m)}"
                + (extra.Count > 0 ? " ｜ " + string.Join(" ｜ ", extra) : "");
        }

        var all = world.Cultivators.ToList();
        Console.WriteLine();
        Console.WriteLine($"  终局人名册（{all.Count} 人 · 按修为等级分组）：");
        var maxHolder = all.OrderByDescending(m => m.LiquidStones).FirstOrDefault();
        if (maxHolder != null)
            Console.WriteLine($"  灵晶最多者：{Describe(maxHolder)}");
        var groups = all
            .GroupBy(m => (m.RealmIndex, m.Layer))
            .OrderBy(g => g.Key.RealmIndex).ThenBy(g => g.Key.Layer);
        var idx = 0;
        foreach (var g in groups)
        {
            var r = g.Key.RealmIndex;
            var realmName = r < world.Ladder.Realms.Count ? world.Ladder.Realms[r].Name : $"境{r}";
            var layerName = r < world.Ladder.Realms.Count ? world.Ladder.Realms[r].LayerNames[g.Key.Layer] : $"层{g.Key.Layer}";
            Console.WriteLine($"  ── {realmName}{layerName}（{g.Count()} 人）──");
            foreach (var m in g.OrderByDescending(x => x.LiquidStones).ThenBy(x => x.Id.Serial))
                Console.WriteLine($"  {++idx,2}. {Describe(m)}");
        }
    }

    internal enum Endeavor { Farmer, Miner, Hunter, Alchemist, Artisan, TalismanMaster, ArrayMaster, Robber, Forager }

    private sealed class ArrayCraftStats
    {
        public long Crafted { get; set; }
        public long Failed { get; set; }
        public long FeesEarned { get; set; }
        public Dictionary<string, long> CraftedByName { get; } = new();
        public Dictionary<string, long> FailedByName { get; } = new();
    }

    internal sealed class TalismanCraftStats
    {
        public long Failed { get; set; }
        public long WastedQi { get; set; }
        public long PillsUsed { get; set; }
    }

    /// <summary>野粟卖钱计数：只计野采长成整株采得、满百缕折一份入市的真实成交（份数与现付灵晶）。
    /// 未长成的草、以及人体余气都不折野粟——无货即 0。</summary>
    private sealed class YeSuSaleStats
    {
        public long GrassSoldUnits { get; set; }
        public long GrassPaidStones { get; set; }
    }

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

}
