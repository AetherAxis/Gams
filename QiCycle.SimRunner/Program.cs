using QiCycle.Application.Rng;
using QiCycle.Application.Sim;
using QiCycle.Domain.Common;
using QiCycle.Domain.Emergence;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.SimRunner;

/// <summary>
/// 灵气循环 · 经济实验室入口。
///   无参                  —— 阶梯六标准局（云都郡 · 区划/迁徙 · 种子 7 · 20 万息）
///   --stage world|wars|market|stones|realms|mortals|carriers   —— 选阶梯（默认 world）
///   --greedy-harvest      —— 贪婪采集（见株割到死——v9 病根对照；单区阶梯用）
///   --no-wanderer         —— 无人开环局（世界局即全程无游方——上行链只剩村民与商队）
///   --from-zero           —— 荒地稳态局 D 组从零起步（0 人开野、82 席全空、逐年补员）
///   --ab                  —— 浅采 vs 贪婪 A/B 对照（同种子、同阶梯；单区阶梯用）
///   --emergence           —— 自涌现实验（无预设职业/产业：野采 → 种养 → 采掘/炼制；默认 300 息）
///   --sweep 32            —— 32 种子扫局
///   --seed N / --ticks N / --total N / --no-steady（贫瘠口径）
/// 退出码：0 = 全过，1 = 有失败。
/// </summary>
internal static class Program
{
    private const double TicksPerYear = 12.0; // 12 息 = 1 年（DESIGN.md 3.4）

    private enum Stage { Carriers, Mortals, Realms, Stones, Market, Wars, World, Wilds }

    private static int Main(string[] args)
    {
        ulong seed = 7;
        long ticks = 200_000; // 修士局的慢模式（世代混合）需要长局——短局会误报「未收敛」
        long total = 100_000;
        var sweep = 0;
        var requireSteady = true;
        var greedy = false;
        var withWanderer = true;
        var withGates = false;
        var popOverride = -1;
        var townPop = -1;
        var cityPop = -1;
        var villages = -1;
        var towns = -1;
        var stage = Stage.World;
        var ab = false;
        var emergence = false;
        var ticksExplicit = false;
        var fromZero = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--sweep": sweep = ParseInt(args, ref i, 32); break;
                case "--seed": seed = (ulong)ParseInt(args, ref i, 7); break;
                case "--ticks": ticks = ParseInt(args, ref i, 200_000); ticksExplicit = true; break;
                case "--total": total = ParseInt(args, ref i, 100_000); break;
                case "--no-steady": requireSteady = false; break;
                case "--greedy-harvest": greedy = true; break;
                case "--no-wanderer": withWanderer = false; break;
                case "--gates": withGates = true; break;
                case "--pop":
                    popOverride = ParseInt(args, ref i, -1); break;
                case "--townpop":
                    townPop = ParseInt(args, ref i, -1); break;
                case "--villages":
                    villages = ParseInt(args, ref i, 30); break;
                case "--towns":
                    towns = ParseInt(args, ref i, 3); break;
                case "--citypop":
                    cityPop = ParseInt(args, ref i, -1); break;
                case "--stage":
                    stage = ParseString(args, ref i, "world") switch
                    {
                        "carriers" => Stage.Carriers,
                        "mortals" => Stage.Mortals,
                        "realms" => Stage.Realms,
                        "stones" => Stage.Stones,
                        "market" => Stage.Market,
                        "wars" => Stage.Wars,
                        "world" => Stage.World,
                        "wilds" => Stage.Wilds,
                        _ => Stage.World,
                    };
                    break;
                case "--ab": ab = true; break;
                case "--emergence": emergence = true; break;
                case "--from-zero": fromZero = true; break;
                default:
                    Console.Error.WriteLine($"未知参数：{args[i]}");
                    return 2;
            }
        }

        if (emergence)
            return RunEmergence(seed, sweep > 0 ? sweep : 1, ticksExplicit ? ticks : 300);

        var runner = new SimulationRunner();
        // 验收口径随阶梯：境界/万物局 4%（封顶世代波）、坊市局 6%（钱政充满+世代慢模式）、
        // 战争局 8%（阵亡回流的脉冲式归还+世代慢模式）——慢模式收敛皆另有长局+严格口径的单测背书
        var options = requireSteady
            ? stage switch
            {
                Stage.Carriers or Stage.Mortals => RunOptions.Standard,
                Stage.Realms or Stage.Stones => RunOptions.Realm,
                Stage.Market => RunOptions.Market,
                _ => RunOptions.War,
            }
            : RunOptions.Barren;

        // 荒野稳态局（阶梯七 · WildsWorld）：三组对照（纯自然 / 一世扰动 / 人口再生产）——
        // 默认 12000 息（1000 年），--ticks 可改
        if (stage == Stage.Wilds)
            return WildsSteadySim.Run(seed, ticksExplicit ? ticks : 12_000, fromZero);

        // 世界局（阶梯六）：默认全量局 81 村 · 9 镇 · 1 市（现实口径：市辖 9 镇、镇辖 9 村，
        // 一郡一账总盘 2645 万＝81×10万＋9×100万＋935万）；--villages 99 --towns 8 为人口金字塔
        // 口径（每镇 12–13 村）；省略或给 1/1 即代表局（1045 万）；--total 不适用（换划分改
        // WorldRulebook，账一行不动）；A/B 对照属单区阶梯。
        if (stage == Stage.World)
        {
            if (ab)
            {
                Console.Error.WriteLine("A/B 对照用于单区阶梯；世界局换划分走 WorldRulebook。");
                return 2;
            }
            var worldRules = villages > 0 || towns > 0
                ? WorldRulebook.Stage6Full(villages < 0 ? 30 : villages, towns < 0 ? 3 : towns,
                    withWanderer, withGates, popOverride, townPop, cityPop)
                : WorldRulebook.Stage6(withWanderer, withGates, popOverride, townPop, cityPop);
            return sweep > 0
                ? RunWorldSweep(runner, worldRules, sweep, ticks, options)
                : RunWorldSingle(runner, worldRules, seed, ticks, options);
        }

        if (ab)
            return RunAb(runner, stage, total, seed, ticks, options, withWanderer);

        var rules = RulesFor(stage, total, greedy, withWanderer);
        if (withGates) rules = rules.WithGates(popOverride);

        return sweep > 0
            ? RunSweep(runner, rules, sweep, ticks, options)
            : RunSingle(runner, rules, seed, ticks, options);
    }

    private static Rulebook RulesFor(Stage stage, long total, bool greedy, bool withWanderer) => stage switch
    {
        Stage.Carriers => Rulebook.Stage1(totalStrands: total),
        Stage.Mortals => Rulebook.Stage2(totalStrands: total, greedyHarvest: greedy),
        Stage.Realms => Rulebook.Stage3(totalStrands: total, greedyHarvest: greedy),
        Stage.Stones => Rulebook.Stage4(totalStrands: total, greedyHarvest: greedy, withWanderer: withWanderer),
        Stage.Market => Rulebook.Stage5(totalStrands: total, greedyHarvest: greedy, withWanderer: withWanderer),
        _ => Rulebook.StageWars(totalStrands: total, greedyHarvest: greedy, withWanderer: withWanderer),
    };

    private static string StageName(Stage stage) => stage switch
    {
        Stage.Carriers => "一（载体）",
        Stage.Mortals => "二（修士）",
        Stage.Realms => "三（境界）",
        Stage.Stones => "四（万物）",
        Stage.Market => "五（坊市）",
        _ => "五·五（战争）",
    };

    private static int RunSingle(SimulationRunner runner, Rulebook rules, ulong seed, long ticks, RunOptions options)
    {
        var report = runner.Run(rules, seed, ticks, options);
        var hasMortals = rules.Mortals.PopCap > 0;
        var hasRealms = rules.Mortals.Realms.Count > 0;
        var hasBeasts = rules.Beasts.BeastSlots > 0;
        var hasStones = rules.Stones.MineCap > 0;
        var hasWanderer = rules.Wanderer.Present;
        var hasMarket = rules.Market.Enabled;
        var hasWar = rules.War.Enabled;
        var stage = !hasMortals ? "一（载体）"
            : !hasRealms ? "二（修士）"
            : !hasBeasts && !hasStones ? "三（境界）"
            : !hasMarket ? "四（万物）"
            : hasWar ? "五·五（战争）"
            : "五（坊市）";

        Console.WriteLine($"════════ 灵气循环 · 阶梯{stage} ════════");
        Console.WriteLine($"{rules.RegionName} · 盘 {Qi.Of(rules.TotalStrands)} 缕"
            + $" · 灵田 {rules.Flora.HerbSlots} 株（吐纳 {rules.Flora.HerbIntakeStrands} 缕/息 · 蕴灵上限 {rules.Flora.HerbStorageCap}"
            + $" · 寿限 {rules.Flora.HerbLifespanMin}–{rules.Flora.HerbLifespanMax} 息）");
        if (hasBeasts)
            Console.WriteLine($"妖兽林 {rules.Beasts.BeastSlots} 头（吸灵 {rules.Beasts.BeastIntakeStrands} 缕/息"
                + $" · 上限 {rules.Beasts.BeastStorageCap} · 不死——无人猎则冻结成死期存款）");
        if (hasStones)
            Console.WriteLine($"灵石矿（封灵 {rules.Stones.SealedQi} 缕/枚 · 凝速 {rules.Stones.MineInterval} 息一枚"
                + $" · 矿容 {rules.Stones.MineCap} · 天然 {rules.Stones.MineSeed} 枚 · 市面软目标 {rules.Stones.CirculatingSoftTarget} 枚）");
        if (hasMortals)
        {
            Console.WriteLine($"修士 {rules.Mortals.PopCap} 人（保底 {rules.Mortals.PopFloor} · 采速 "
                + (hasRealms ? "境界×功法×灵根" : $"{rules.Mortals.HarvestBaseStrands}×灵根")
            + $" · 寿元 {rules.Mortals.MortalLifespanMin / 12}–{rules.Mortals.MortalLifespanMax / 12} 岁）"
            + (hasRealms ? $" · 天梯：{DescribeLadder(rules.Mortals.Realms)}" : " · 无境界之局")
            + (rules.Mortals.GreedyHarvest ? " · 贪婪采集（割到死）" : " · 浅采留青")
            + (hasRealms ? " · 按需割" : " · 无界采"));
        }
        if (hasWanderer)
            Console.WriteLine("游方修士（玩家代理：猎妖挑最弱 · 挥镐五枚 · 饥馑碎石 · 盈余售药 · 转世传承灵石 · 按需行事）");
        else if (hasBeasts || hasStones)
            Console.WriteLine("无人开环（妖兽与矿将冻结为死期存款——DESIGN.md 六之对照局）");
        if (rules.Market.Enabled)
            Console.WriteLine($"坊市（演化开张：村中 {rules.Market.OpenThreshold} 名修士后成集市 · 商队 {rules.Market.HaulEvery} 息一枚"
                + $" · 库存软线 {rules.Market.StockSoftLine} · 平价收药 · 存药回流单次 {rules.Market.ReliefCapStrands} 缕——库房修士，只持有不吸收）");
        if (hasWar)
            Console.WriteLine($"战争（兽潮：饱和妖兽淤满 {rules.War.TidePressureTicks} 饱和兽·息则下山攻村"
                + $" · 内战：荒田饥饿淤满 {rules.War.FaminePressureTicks} 人·息则资源相争"
                + "——败者阵亡全额尸解归还，无战利品）");
        Console.WriteLine($"种子 {seed} · {ticks} 息（约 {(long)(ticks / TicksPerYear)} 年）");
        Console.WriteLine();

        Console.WriteLine("── 恒等式核验 ──");
        Console.WriteLine($"  逐息核账 {report.InvariantChecks} 次 · 违例 {report.InvariantViolations.Count}"
            + "（整数账：钱包恒等式 + 灵石枚数账，误差恒为 0）");
        Console.WriteLine();

        if (report.Steady is { } steady)
        {
            Console.WriteLine($"── 稳态窗口（第 {steady.WindowStartTick} 息起 · {steady.WindowTicks} 息）──");
            Console.WriteLine($"  钱包 {steady.WalletMean:F0} ± {steady.WalletStd:F0} 缕"
                + $"（浓度 {steady.WalletMean / rules.TotalStrands:F2} · 长势 ×{0.2 + 1.3 * steady.WalletMean / rules.TotalStrands:F2}）");
            Console.WriteLine($"  灵田 {steady.HerbQiMean:F0} 缕 · {steady.HerbCountMean:F1} 株"
                + $"（熟株 {steady.SaturatedMean:F1} · 峰值 {steady.SaturatedMax}）");
            if (hasBeasts)
                Console.WriteLine($"  妖兽林 {steady.BeastQiMean:F0} 缕 · {steady.BeastCountMean:F1} 头"
                    + (hasWanderer ? $"（窗口被猎 {steady.WindowHunted} 头——环开着）" : "（冻结：死期存款）"));
            if (hasStones)
                Console.WriteLine($"  矿藏 {steady.MineStonesMean:F1} 枚 · 修士持石 {steady.MortalStonesMean:F1} 枚"
                    + $"（窗口碎石 {steady.WindowCrushed} 枚——凝 ⇄ 炼动态平衡）");
            if (rules.Market.Enabled)
                Console.WriteLine($"  坊市：灵石库存 {steady.MarketStonesMean:F1} 枚 · 粮仓 {steady.GranaryMean:F0} 缕"
                    + $"（窗口售药 {steady.WindowSells} 株 · 运石 {steady.WindowHauls} 枚 · 存药回流 {steady.WindowReliefs} 次）");
            if (hasMortals)
            {
                var investedShare = steady.MortalInvestedMean / rules.TotalStrands;
                Console.WriteLine($"  修士 {steady.CultivatorCountMean:F1} 人 · 随身灵气 {steady.MortalQiMean:F0} 缕"
                    + (hasRealms
                        ? $" + 修为 {steady.MortalInvestedMean:F0} 缕（锁仓——{investedShare:P0} 的盘在修为大坑里）"
                        : $"（无界蓄水池——{steady.MortalQiMean / rules.TotalStrands:P0} 的盘在人身上）"));
                if (hasRealms)
                    Console.WriteLine($"  门槛流量（一生摸到）：{PyramidFlow.Describe(report.Totals.Awakened, report.Totals.FoundationEntries, report.Totals.GoldenCoreEntries)}");
                    Console.WriteLine($"  金字塔：炼气 {steady.Realm0CountMean:F1} · 筑基 {steady.Realm1CountMean:F1}"
                        + $"（窗口突破 {steady.WindowBreakthroughs} 成 {steady.WindowBreakthroughFailures} 败 · 封顶累计 {report.Totals.Capped}）");
            }
            if (hasWanderer)
                Console.WriteLine($"  游方修士：{DescribeWandererRealm(steady.WandererRealmMean)} · 随身 {steady.WandererQiMean:F0} 缕"
                    + $" + 修为 {steady.WandererInvestedMean:F0} + 持石 {steady.WandererStonesMean:F1} 枚"
                    + $"（窗口转世 {steady.WindowRebirths} 次——转世重修，回村再攀一轮）");
            if (hasWar)
                Console.WriteLine($"  战争回流：窗口兽潮 {steady.WindowTides} 次 · 修士阵亡 {steady.WindowWarDeaths}"
                    + $" · 妖兽剿灭 {steady.WindowBeastsFell} · 阵亡归还 {steady.WarReturnPerTick:F2} 缕/息"
                    + "（强制回流泵——妖兽的死期存款与修士的锁仓由此泄洪）");
            Console.WriteLine($"  万物吐纳 {steady.IntakePerTick:F1} ⇄ 归还 {steady.ReturnPerTick:F1} 缕/息"
                + $"（枯亡 {steady.HerbReturnPerTick:F1} · 坐化 {steady.MortalReturnPerTick:F1}"
                + (hasRealms ? $" · 溃散 {steady.DissipatedPerTick:F1}" : "") + "）"
                + $"（净流 {FmtNet(steady.NetPerTick)}）");
            if (hasBeasts)
                Console.WriteLine($"  妖兽吐纳 {steady.BeastIntakePerTick:F1} ⇄ 被猎 {steady.HuntPerTick:F1} 缕/息"
                    + "——无人猎则冻、有人猎则流");
            if (hasMortals)
                Console.WriteLine($"  修士采集 {steady.HarvestPerTick:F1} 缕/息 ⇄ 坐化归还 {steady.MortalReturnPerTick:F1}"
                    + (hasRealms ? $" + 炼化 {steady.RefinedPerTick:F1}（修为进仓）" : "")
                    + (hasStones && hasWanderer ? $" + 碎石 {steady.CrushPerTick:F1}（灵石炼化）" : "")
                    + "——搬运工在搬，且终会回家");
            Console.WriteLine($"  换茬：灵药 生发{steady.WindowSprouts}/枯亡{steady.WindowDeaths}"
                + (report.Totals.Stripped > 0 ? $"/薅死{report.Totals.Stripped}" : "")
                + (hasMortals ? $" · 修士 觉醒{steady.WindowAwakened}/坐化{steady.WindowPassedAway}" : ""));
            Console.WriteLine();
        }

        Console.WriteLine("── 账本流水（最近 8 笔）──");
        foreach (var entry in report.JournalTail.TakeLast(8))
            Console.WriteLine($"  {entry}");
        Console.WriteLine();

        Console.WriteLine("── 领域事件（最近 5 件）──");
        foreach (var e in report.EventsTail.TakeLast(5))
            Console.WriteLine($"  {Describe(e)}");
        Console.WriteLine();

        if (report.Passed)
        {
            Console.WriteLine(hasWar
                ? (hasWanderer
                    ? "[PASS] 战争入局而账两清：阵亡者全额尸解归还——妖兽的死期存款与修士的修为大坑皆由战争泄洪，循环不息。"
                    : "[PASS] 无人猎妖亦有回流：兽潮周期泄洪，死期存款被战争强制开环——战争是天地自己的泵。")
                : hasBeasts && hasStones && rules.Market.Enabled
                ? (hasWanderer
                    ? "[PASS] 万物皆环、市集在赶、账两清：坊市是只持有不吸收的库房修士——钱与药各走各的账。"
                    : "[PASS] 市无客之稳态：钱沉坊市钱箱（软线为顶）、无人售药无存药回流（设计如此），两条账仍分毫不差。")
                : hasBeasts && hasStones
                ? (hasWanderer
                    ? "[PASS] 万物皆环、账两清：钱包恒等式 + 灵石枚数账皆零——妖兽与灵石的环，唯修士可开。"
                    : "[PASS] 无人开环之稳态：妖兽与矿冻结为死期存款（设计如此），两条账仍分毫不差。")
                : hasRealms
                    ? "[PASS] 循环闭合且天梯在攀：修为是锁仓的坑——修士持有回到境界需求曲线附近。"
                    : hasMortals
                        ? "[PASS] 循环闭合：钱包→灵药→修士→钱包——吐纳与归还相抵，人是搬运工不是水龙头。"
                        : "[PASS] 动态饱和稳态：田会满、茬会换、账不动——静止的不是循环，是误差。");
            return 0;
        }
        Console.WriteLine("[FAIL] 未过：");
        foreach (var reason in report.FailReasons) Console.WriteLine($"  · {reason}");
        return 1;
    }

    private static int RunSweep(SimulationRunner runner, Rulebook rules, int seeds, long ticks, RunOptions options)
    {
        var reports = runner.Sweep(rules, seeds, ticks, options);
        var hasMortals = rules.Mortals.PopCap > 0;
        var hasRealms = rules.Mortals.Realms.Count > 0;
        var hasBeasts = rules.Beasts.BeastSlots > 0;
        var hasWanderer = rules.Wanderer.Present;
        var hasWar = rules.War.Enabled;
        Console.WriteLine($"════════ 灵气循环 · {seeds} 种子扫局（{ticks} 息/局 · "
            + (hasWar ? "战争局" : hasBeasts ? "万物局" : hasRealms ? "境界局" : hasMortals ? "修士局" : "载体局")
            + (rules.Mortals.GreedyHarvest ? " · 贪婪" : "")
            + (hasBeasts && !hasWanderer ? " · 无人开环" : "") + "） ════════");
        Console.WriteLine();
        Console.WriteLine($"{"种子",4}  {"钱包均值",10}  {"灵田缕",9}  {"妖兽缕",8}  {"矿石",5}  {"修为缕",9}  {"人",4}  {"筑基",4}  {"吐纳/息",8}  {"猎妖/息",8}  {"碎石/息",8}  {"阵亡/息",8}  {"净流",7}  判定");
        foreach (var r in reports)
        {
            var s = r.Steady;
            Console.WriteLine($"{r.Seed,4}  {(s?.WalletMean ?? 0),10:F0}  {(s?.HerbQiMean ?? 0),9:F0}"
                + $"  {(s?.BeastQiMean ?? 0),8:F0}  {(s?.MineStonesMean ?? 0),5:F1}"
                + $"  {(s?.MortalInvestedMean ?? 0),9:F0}"
                + $"  {(s?.CultivatorCountMean ?? 0),4:F1}  {(s?.Realm1CountMean ?? 0),4:F1}"
                + $"  {(s?.IntakePerTick ?? 0),8:F1}  {(s?.HuntPerTick ?? 0),8:F1}  {(s?.CrushPerTick ?? 0),8:F1}"
                + (hasWar ? $"  {(s?.WarReturnPerTick ?? 0),8:F2}" : "")
                + $"  {FmtNet(s?.NetPerTick ?? 0),7}  {(r.Passed ? "PASS" : "FAIL")}");
        }
        Console.WriteLine();
        var passed = reports.Count(r => r.Passed);
        Console.WriteLine($"{passed}/{reports.Count} PASS");
        foreach (var r in reports.Where(r => !r.Passed))
        {
            Console.WriteLine($"  种子 {r.Seed}：{string.Join("；", r.FailReasons)}");
        }
        return passed == reports.Count ? 0 : 1;
    }

    // ================== 世界局（阶梯六——区划/迁徙） ==================

    private static int RunEmergence(ulong seed, int count, long ticks)
    {
        var seeds = count > 1
            ? Enumerable.Range(1, count).Select(s => (ulong)s).ToArray()
            : new[] { seed };
        var allPassed = true;
        foreach (var s in seeds)
        {
            var economy = new EmergentEconomy(EmergenceRules.Standard, new SeededRng(s));
            for (var t = 0; t < ticks; t++) economy.EvolveOneTick();
            var r = economy.Snapshot();
            allPassed = allPassed && r.AuditPassed;

            Console.WriteLine($"════════ 自涌现实验 · 种子 {s} · {ticks} 息（无预设职业/产业）════════");
            Console.WriteLine($"  开局：{r.InitialAgents} 名无产低阶修士；田 0 · 矿 0 · 坊 0（野采为唯一活路）");
            Console.WriteLine($"  结果：存活 {r.AliveAgents} · 亡故 {r.DeathsTotal} · 野采余 {r.WildOnlyAgents}"
                + $" · 田主 {r.FieldOwners} · 矿主 {r.MineOwners} · 坊主 {r.WorkshopOwners}"
                + $" · 由野采转行 {r.TransitionedFromWild}");
            Console.WriteLine($"  首次出现：种养第 {r.FirstFieldTick} 息 · 采掘第 {r.FirstMineTick} 息 · 炼制第 {r.FirstWorkshopTick} 息"
                + $"（开荒累计 {r.FieldClaimsTotal} · 占矿 {r.MineClaimsTotal} · 建坊 {r.WorkshopBuildsTotal}）");
            Console.WriteLine($"  产出：野采 {r.WildRawTotal} 生药 · 种养 {r.FieldRawTotal} 生药 · 采掘 {r.MineQiTotal} 缕"
                + $" · 炼制售出 {r.WorkshopSalesTotal} 炉 / {r.WorkshopRevenueQiTotal} 缕"
                + $"（成品库存 {r.ExternalInventoryQi} · 买家池余 {r.ExternalPoolRemainingQi}）");
            Console.WriteLine($"  守恒：开局 {economy.InitialTotalQi} 缕 · 逐息误差 {r.MaxAuditError}"
                + $" · 末态 钱包 {r.WalletQi} + 修士 {r.AgentQiTotal}+{r.AgentRawTotal} + 外市 {r.ExternalPoolRemainingQi}+{r.ExternalInventoryQi}");
            if (count == 1) Console.WriteLine(r.AuditPassed ? "  [PASS]" : "  [FAIL]");
            Console.WriteLine();
        }
        Console.WriteLine(allPassed
            ? $"[PASS] 自涌现实验 {seeds.Length} 种子全过：职业与产业由个体选择长出，不是预设分配；逐息守恒零误差。"
            : "[FAIL] 自涌现实验存在守恒违例。");
        return allPassed ? 0 : 1;
    }

    private static int RunWorldSingle(SimulationRunner runner, WorldRulebook rules, ulong seed, long ticks, RunOptions options)
    {
        var report = runner.RunWorld(rules, seed, ticks, options);
        var h = rules.Hierarchy;
        var worldTotal = rules.Villages.Sum(v => v.TotalStrands) + rules.Towns.Sum(t => t.TotalStrands)
                         + rules.City.TotalStrands;

        Console.WriteLine($"════════ 灵气循环 · 阶梯六（区划/迁徙） ════════");
        Console.WriteLine($"{rules.WorldName} · 一郡一账 {Qi.Of(worldTotal)} 缕（唯一钱包）"
            + $"——{rules.Villages.Count} 村 ⊂ {rules.Towns.Count} 镇 ⊂ 1 市（皆地盘，嵌套子集，没有区级灵气上限）"
            + $"：地盘大小=生态产能（灵田/矿/兽/人口），灵气无墙");
        Console.WriteLine("跨地盘唯人货税可携（账户级转移，与钱包无关）：封顶者束装上行（修为随身）· 商队下乡平价收购（灵石付账）· 游方转世回村"
            + " · 实物保护费逐级上行（药、兽、灵石——不缴灵气）");
        Console.WriteLine($"v18 灵物经济：生产只在村里（田/兽/矿）· 镇市纯消费者（无田无兽无矿，修士吃坊市粮仓——强版不吃钱包）"
            + $" · 货上行皆有对价（钱下行）");
        Console.WriteLine($"商队 {h.CaravanEvery:0} 息/趟（≤{h.CaravanPlantQiCap} 缕熟药 · 平价一枚封灵 100 缕 · 按买方库存折预算）"
            + $" · 盘桓 {h.EmigrateAfter:0} 息（上级人满再候 {h.EmigrateRetry:0} 息）"
            + $" · 保护费 {h.Poll.EveryTicks} 息/期 每头 {h.Poll.PerHeadStrands} 缕实物＋{h.Poll.FlatStonesPerPeriod} 枚灵石（受庇护者缴，入上级坊市）");
        Console.WriteLine($"种子 {seed} · {ticks} 息（约 {(long)(ticks / TicksPerYear)} 年）");
        Console.WriteLine();

        Console.WriteLine("── 恒等式核验 ──");
        Console.WriteLine($"  逐息核账 {report.InvariantChecks} 次（三区 + 全图）· 违例 {report.Village.InvariantViolations.Count
            + report.Town.InvariantViolations.Count + report.City.InvariantViolations.Count}"
            + $" · 全图误差 {report.GlobalErrorMax}/{report.GlobalStoneErrorMax}（跨区两笔互抵——整数账，误差恒为 0）");
        Console.WriteLine();

        if (report.VillagesAll is { } va)
        {
            Console.WriteLine($"── {va.RegionCount} 村合计（每镇下辖 {(double)va.RegionCount / Math.Max(1, rules.Towns.Count):F1} 村）──");
            Console.WriteLine($"  门槛流量（一生摸到）：{PyramidFlow.Describe(va.Awakened, va.FoundationEntries, va.GoldenCoreEntries)}");
            Console.WriteLine($"  在册 {va.Mortals} 修士 · 修为锁仓 {va.MortalInvested:N0} 缕 · 灵田 {va.HerbQi:N0} 缕"
                + $" · 妖兽 {va.BeastQi:N0} · 坊市 {va.MarketStones:N0} 石 · 粮仓 {va.MarketGranary:N0} 缕"
                + $" · 阵亡 {va.WarDeaths}（兽潮 {va.BeastTides} 次）");
        }
        if (report.TownsAll is { } ta)
        {
            Console.WriteLine($"── {ta.RegionCount} 镇合计 ──");
            Console.WriteLine($"  门槛流量（一生摸到）：{PyramidFlow.Describe(ta.Awakened, ta.FoundationEntries, ta.GoldenCoreEntries)}");
            Console.WriteLine($"  在册 {ta.Mortals} 修士 · 修为锁仓 {ta.MortalInvested:N0} 缕（纯消费者：无田无矿无兽）"
                + $" · 坊市 {ta.MarketStones:N0} 石 · 粮仓 {ta.MarketGranary:N0} 缕 · 放粮 {ta.GrainFed:N0} 缕");
        }
        foreach (var (outcome, up) in new[] { (report.Village, "⊂ 临江镇"), (report.Town, "⊂ 云都"), (report.City, "（郡治之巅）") })
        {
            var r = outcome.Rules;
            Console.WriteLine($"── {r.RegionName}（盘 {r.TotalStrands:N0} {up}）──");
            if (outcome.Steady is { } s)
            {
                Console.WriteLine($"  全郡钱包（共享）{s.WalletMean:F0} ± {s.WalletStd:F0} 缕（全郡浓度 {s.WalletMean / worldTotal:F2}"
                    + $" · 灵田 {s.HerbQiMean:F0} 缕/{s.HerbCountMean:F1} 株 · 修士 {s.CultivatorCountMean:F1} 人 · 修为 {s.MortalInvestedMean:F0}）");
                Console.WriteLine($"  坊市：灵石库存 {s.MarketStonesMean:F1} 枚 · 粮仓 {s.GranaryMean:F0} 缕"
                    + (r.Beasts.BeastSlots > 0
                        ? $" · 妖兽林 {s.BeastQiMean:F0} 缕/{s.BeastCountMean:F1} 头 · 窗口兽潮 {s.WindowTides} 次"
                        : "")
                    + (r.War.Enabled ? $" · 阵亡归还 {s.WarReturnPerTick:F2} 缕/息" : ""));
            }
            if (r.Mortals.HasGates)
                Console.WriteLine($"  门槛流量（一生摸到）：{PyramidFlow.Describe(outcome.Awakened, outcome.FoundationEntries, outcome.GoldenCoreEntries)}");
            Console.WriteLine();
        }

        var f = report.Flows;
        Console.WriteLine("── 上行链（阶梯六的核心叙事）──");
        Console.WriteLine($"  人：村→镇 {f.VillageEmigrated} 人次（随身带走 {f.VillageCarriedStrands:N0} 缕）"
            + $" · 镇→市 {f.TownEmigrated} 人次 · 市共徙入 {f.CityImmigrated} 人");
        Console.WriteLine($"  货：药 村→镇 {f.HerbsUpToTown:N0} 缕（商队平价收购）· 镇→市 {f.HerbsUpToCity:N0} 缕（余粮上市，口粮留镇）"
            + $" · 钱下行：村收讫货款 {f.CaravanStonesDownToVillages:N0} 枚（乡下的钱——卖货挣的）");
        Console.WriteLine($"  粮：镇坊市放粮 {f.GrainFedInTowns:N0} 缕 · 市坊市放粮 {f.GrainFedInCity:N0} 缕"
            + "（v18 消费者层级的口粮——商路与保护费养的）");
        Console.WriteLine($"  税：实物保护费 村→镇 {f.VillagePollTaxPaid:N0} 缕＋{f.VillagePollTaxStonesPaid:N0} 枚（镇收讫 {f.TownPollTaxReceived:N0} 缕）"
            + $" · 镇→市 {f.TownPollTaxPaid:N0} 缕＋{f.TownPollTaxStonesPaid:N0} 枚（市收讫 {f.CityPollTaxReceived:N0} 缕）"
            + "——税粮入粮仓（口粮）、税石入库存（采购金），坐镇者是门神不是归属人");
        Console.WriteLine($"  游方：跨区 {f.WandererSteps} 步 · 转世 {f.WandererRebirths} 次"
            + (rules.Village.Wanderer.Present ? "（村→镇→市→坐化→转世回村——每一世都是完整攀登）" : "（无游方之局——上行链只剩村民与商队）"));
        Console.WriteLine($"  村的跨区进出：出 {f.VillageXferOut:N0} 缕（人 + 货）· 入 {f.VillageXferIn:N0} 缕（游方归乡）"
            + $"——被抽薄是村的设计位（EconLab v12 既证），战争与游方归乡是它的回流泵");
        Console.WriteLine($"  全图流量：吐纳 {report.IntakePerTick:F1} ⇄ 归还 {report.ReturnPerTick:F1} 缕/息（净流和 {FmtNet(report.NetPerTick)}——跨区不动钱包）");
        Console.WriteLine();

        Console.WriteLine("── 账本流水（最近 8 笔，三区合并）──");
        foreach (var entry in report.JournalTail.TakeLast(8))
            Console.WriteLine($"  {entry}");
        Console.WriteLine();

        Console.WriteLine("── 领域事件（最近 6 件）──");
        foreach (var e in report.EventsTail.TakeLast(6))
            Console.WriteLine($"  {Describe(e)}");
        Console.WriteLine();

        if (report.Passed)
        {
            Console.WriteLine("[PASS] 三盘各自立账而全图恒等：跨区唯人货可携——人上去、货上来、游方轮回归乡，"
                + "账分毫不差。村被抽薄是设计位（上行链单向），战争与转世归乡是它的回流泵。");
            return 0;
        }
        Console.WriteLine("[FAIL] 未过：");
        foreach (var reason in report.FailReasons) Console.WriteLine($"  · {reason}");
        return 1;
    }

    private static int RunWorldSweep(SimulationRunner runner, WorldRulebook rules, int seeds, long ticks, RunOptions options)
    {
        var reports = runner.SweepWorld(rules, seeds, ticks, options);
        Console.WriteLine($"════════ 灵气循环 · 世界局 {seeds} 种子扫局（{ticks} 息/局 · 区划/迁徙） ════════");
        Console.WriteLine();
        Console.WriteLine($"{"种子",4}  {"村钱包",9}  {"村出项缕",10}  {"村徙出",6}  {"镇徙入",6}  {"镇徙出",6}  {"市徙入",6}  {"药入镇",8}  {"镇放粮",8}  {"市放粮",8}  {"游方步",6}  {"转世",5}  {"净流和",7}  判定");
        foreach (var r in reports)
        {
            var f = r.Flows;
            Console.WriteLine($"{r.Seed,4}  {r.Village.Steady?.WalletMean ?? 0,9:F0}  {f.VillageXferOut,10:N0}"
                + $"  {f.VillageEmigrated,6}  {f.TownImmigrated,6}  {f.TownEmigrated,6}  {f.CityImmigrated,6}"
                + $"  {f.HerbsUpToTown,8:N0}  {f.GrainFedInTowns,8:N0}  {f.GrainFedInCity,8:N0}"
                + $"  {f.WandererSteps,6}  {f.WandererRebirths,5}  {FmtNet(r.NetPerTick),7}  {(r.Passed ? "PASS" : "FAIL")}");
        }
        Console.WriteLine();
        var passed = reports.Count(r => r.Passed);
        Console.WriteLine($"{passed}/{reports.Count} PASS");
        foreach (var r in reports.Where(r => !r.Passed))
            Console.WriteLine($"  种子 {r.Seed}：{string.Join("；", r.FailReasons)}");
        return passed == reports.Count ? 0 : 1;
    }

    /// <summary>A/B 对照：同种子浅采 vs 贪婪——框架不动，细节拔插，看链条怎么变。</summary>
    private static int RunAb(SimulationRunner runner, Stage stage, long total, ulong seed, long ticks, RunOptions options, bool withWanderer)
    {
        var shallow = runner.Run(RulesFor(stage, total, greedy: false, withWanderer), seed, ticks, options);
        var greedy = runner.Run(RulesFor(stage, total, greedy: true, withWanderer), seed, ticks, options);

        Console.WriteLine($"════════ A/B 对照 · 浅采留青 vs 贪婪割到死（阶梯{StageName(stage)} · 种子 {seed} · {ticks} 息） ════════");
        Console.WriteLine();
        foreach (var (label, r) in new[] { ("浅采", shallow), ("贪婪", greedy) })
        {
            var s = r.Steady;
            Console.WriteLine($"── {label}（{(r.Passed ? "PASS" : "FAIL")}）──");
            if (s is null) { Console.WriteLine("  （局太短无稳态）"); continue; }
            Console.WriteLine($"  钱包 {s.WalletMean:F0} ± {s.WalletStd:F0} · 灵田 {s.HerbQiMean:F0} 缕（{s.HerbCountMean:F1} 株 · 熟 {s.SaturatedMean:F1}）"
                + $" · 妖兽 {s.BeastQiMean:F0} · 矿 {s.MineStonesMean:F1} 石"
                + $" · 修士 {s.CultivatorCountMean:F1} 人持 {s.MortalQiMean:F0} + 修为 {s.MortalInvestedMean:F0}");
            Console.WriteLine($"  吐纳 {s.IntakePerTick:F1} · 采集 {s.HarvestPerTick:F1} · 炼化 {s.RefinedPerTick:F1} · 猎妖 {s.HuntPerTick:F1} · 碎石 {s.CrushPerTick:F1} 缕/息"
                + $" · 薅死 {r.Totals.Stripped} 株 · 净流 {FmtNet(s.NetPerTick)}");
            if (!r.Passed)
                foreach (var reason in r.FailReasons) Console.WriteLine($"  · {reason}");
            Console.WriteLine();
        }

        // A/B 的退出码只对「账」负责：恒等式被破 = 实验器故障 = FAIL。
        // 生态判据（稳态/田况）是被试策略自己的答卷——贪婪局 FAIL 是发现，不是事故。
        var ledgersIntact = shallow.InvariantViolations.Count == 0 && greedy.InvariantViolations.Count == 0;
        Console.WriteLine(!ledgersIntact
            ? "[结论] 账出洞——实验器故障，见上。"
            : "[结论] 两边账都分毫不差。生态另论："
            + (greedy.Passed
                ? "本种子下贪婪也能稳——田瘦但没塌。"
                : "贪婪局不稳（震荡/枯田）——烂的是生态不是账，这正是 A/B 要看的。"));
        return ledgersIntact ? 0 : 1;
    }

    private static string DescribeWandererRealm(double realmMean) => realmMean switch
    {
        < 0.5 => "炼气在攀",
        < 1.5 => "筑基在途",
        _ => "筑基圆满（封顶待转世）",
    };

    private static string DescribeLadder(IReadOnlyList<RealmCfg> realms)
        => string.Join(" → ", realms.Select(r => $"{r.Name}{r.LayerNames.Length}层"));

    /// <summary>净流的符号格式（显式拼装——净流 ±0 附近才是稳态，值得一个干净的显示）。</summary>
    private static string FmtNet(double v)
        => v > 0 ? $"+{v:0.0}" : v < 0 ? $"{v:0.0}" : "0.0";

    private static string Describe(IDomainEvent e) => e switch
    {
        HerbSprouted sprout => $"[{sprout.Tick,6}] 生发 {sprout.Herb}（寿限已掷）",
        HerbWithered wither => $"[{wither.Tick,6}] 枯亡 {wither.Herb} · 归还 {wither.ReturnedQi} 缕",
        HerbStripped strip => $"[{strip.Tick,6}] 薅死 {strip.Herb}（贪婪采集，整株拿走）",
        BeastSpawned spawn => $"[{spawn.Tick,6}] 出没 {spawn.Beast}",
        BeastHunted hunt => $"[{hunt.Tick,6}] 猎杀 {hunt.Beast} · {hunt.Hunter} 整头得 {hunt.Qi} 缕",
        MarketOpened open => $"[{open.Tick,6}] 坊市开张（村中修士渐多，互通有无——货架空空从零攒起）",
        StonesHauled hauled => $"[{hauled.Tick,6}] 商队运石 {hauled.Count} 枚入坊市",
        HerbsSold sold => $"[{sold.Tick,6}] 售药 {sold.Seller} 整株 {sold.Plants} 株（{sold.HerbQi} 缕）· 兑灵石 {sold.StonesPaid} 枚",
        GranaryRelief relief => $"[{relief.Tick,6}] 存药回流 {relief.Villager} 取粮仓存药粮 {relief.Relieved} 缕",
        StonesDug dug => $"[{dug.Tick,6}] 挥镐 {dug.Digger} 得灵石 {dug.Count} 枚",
        StonesCrushed crush => $"[{crush.Tick,6}] 碎石 {crush.Crusher} {crush.Count} 枚 · 引出封灵 {crush.Qi} 缕",
        WandererReborn reborn => $"[{reborn.Tick,6}] 游方转世 · 归还 {reborn.ReturnedQi} 缕 · 传承灵石 {reborn.InheritedStonesQi} 缕 · 新灵根 {reborn.NewRoot}",
        CultivatorAwakened awake => $"[{awake.Tick,6}] 觉醒 {awake.LedgerName}（{awake.Root}）",
        CultivatorPassedAway pass => $"[{pass.Tick,6}] 坐化 {pass.LedgerName} · 归还 {pass.ReturnedQi} 缕",
        BreakthroughSucceeded brk => $"[{brk.Tick,6}] 突破 {brk.LedgerName} → {brk.RealmTitle} · 炼化 {brk.RefinedQi} 缕",
        BreakthroughFailed fail => $"[{fail.Tick,6}] 破境失败 {fail.LedgerName} · 溃散 {fail.DissipatedQi} 缕",
        CultivatorCapped cap => $"[{cap.Tick,6}] 封顶 {cap.LedgerName}（{cap.RealmTitle}——本地至境）",
        BeastTideBroke tide => $"[{tide.Tick,6}] 兽潮爆发（林压淤满，{tide.Beasts} 头下山攻村）",
        WarMortalFell fell => $"[{fell.Tick,6}] 阵亡 {fell.LedgerName}（{fell.Cause}）· 尸解归还 {fell.ReturnedQi} 缕",
        WarBeastFell beast => $"[{beast.Tick,6}] 剿灭 {beast.Beast}（{beast.Slayer} 拒之村外）· 尸解归天 {beast.ReturnedQi} 缕",
        CultivatorEmigrated emig => $"[{emig.Tick,6}] 徙出 {emig.LedgerName} → {emig.ToRegion}（束装上行 · 随身 {emig.CarriedQi} 缕）",
        CultivatorImmigrated immig => $"[{immig.Tick,6}] 徙入 {immig.LedgerName} ← {immig.FromRegion}（随身 {immig.CarriedQi} 缕 · 上级天地更宽）",
        WandererMigrated move => $"[{move.Tick,6}] 游方跨区 {move.FromRegion} → {move.ToRegion}（随身 {move.CarriedQi} 缕 · 灵石下行归乡）",
        CaravanHerbsCollected herbs => $"[{herbs.Tick,6}] 商队收药：{herbs.BuyerRegion}商队自 {herbs.SellerRegion} 割熟药 {herbs.HerbQi} 缕（田里留青）",
        CaravanStonesPaid pay => $"[{pay.Tick,6}] 商队货款：{pay.BuyerRegion}付 {pay.SellerRegion} {pay.Stones} 枚（平价整枚——货上行钱下行）",
        MarketGrainFed grain => $"[{grain.Tick,6}] 放粮：{grain.Mortal} 领口粮 {grain.Grain} 缕（粮仓即田——消费者层级）",
        LevyPaid levy => $"[{levy.Tick,6}] 保护费：{levy.PayerRegion} {levy.Heads} 头缴 {levy.Goods} 缕＋{levy.Stones} 枚 → {levy.CollectorRegion}坊市",
        LevyReceived recv => $"[{recv.Tick,6}] 保护费收讫：{recv.CollectorRegion}坊市 收 {recv.PayerRegion} 税粮 {recv.Goods} 缕＋{recv.Stones} 枚（税粮入口粮、税石入采购金）",
        _ => e.ToString() ?? "",
    };

    private static int ParseInt(string[] args, ref int i, int fallback)
    {
        if (i + 1 < args.Length && int.TryParse(args[i + 1], out var v))
        {
            i++;
            return v;
        }
        return fallback;
    }

    private static string ParseString(string[] args, ref int i, string fallback)
    {
        if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
        {
            i++;
            return args[i];
        }
        return fallback;
    }
}
