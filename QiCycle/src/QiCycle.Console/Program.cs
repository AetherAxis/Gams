using QiCycle.Application.Sim;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.ConsoleApp;

/// <summary>
/// 灵气循环 · 经济实验室入口。
///   无参                  —— 阶梯四标准局（青禾村 · 万物入局 · 种子 7 · 20 万息）
///   --stage carriers|mortals|realms|stones   —— 选阶梯（默认 stones）
///   --greedy-harvest      —— 贪婪采集（见株割到死——v9 病根对照）
///   --no-wanderer         —— 无人开环局（妖兽与矿冻结为死期存款——A/B 对照面）
///   --ab                  —— 浅采 vs 贪婪 A/B 对照（同种子、同阶梯）
///   --sweep 32            —— 32 种子扫局
///   --seed N / --ticks N / --total N / --no-steady（贫瘠口径）
/// 退出码：0 = 全过，1 = 有失败。
/// </summary>
internal static class Program
{
    private const double TicksPerYear = 12.0; // 12 息 = 1 年（DESIGN.md 3.4）

    private enum Stage { Carriers, Mortals, Realms, Stones, Market }

    private static int Main(string[] args)
    {
        ulong seed = 7;
        long ticks = 200_000; // 修士局的慢模式（世代混合）需要长局——短局会误报「未收敛」
        long total = 100_000;
        var sweep = 0;
        var requireSteady = true;
        var greedy = false;
        var withWanderer = true;
        var stage = Stage.Market;
        var ab = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--sweep": sweep = ParseInt(args, ref i, 32); break;
                case "--seed": seed = (ulong)ParseInt(args, ref i, 7); break;
                case "--ticks": ticks = ParseInt(args, ref i, 200_000); break;
                case "--total": total = ParseInt(args, ref i, 100_000); break;
                case "--no-steady": requireSteady = false; break;
                case "--greedy-harvest": greedy = true; break;
                case "--no-wanderer": withWanderer = false; break;
                case "--stage":
                    stage = ParseString(args, ref i, "market") switch
                    {
                        "carriers" => Stage.Carriers,
                        "mortals" => Stage.Mortals,
                        "realms" => Stage.Realms,
                        "stones" => Stage.Stones,
                        _ => Stage.Market,
                    };
                    break;
                case "--ab": ab = true; break;
                default:
                    Console.Error.WriteLine($"未知参数：{args[i]}");
                    return 2;
            }
        }

        var runner = new SimulationRunner();
        // 验收口径随阶梯：境界/万物局放宽至 4%（封顶世代波）、坊市局 6%（钱政充满+世代慢模式）
        // ——慢模式收敛皆另有长局+严格口径的单测背书
        var options = requireSteady
            ? stage switch
            {
                Stage.Carriers or Stage.Mortals => RunOptions.Standard,
                Stage.Realms or Stage.Stones => RunOptions.Realm,
                _ => RunOptions.Market,
            }
            : RunOptions.Barren;

        if (ab)
            return RunAb(runner, stage, total, seed, ticks, options, withWanderer);

        var rules = RulesFor(stage, total, greedy, withWanderer);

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
        _ => Rulebook.Stage5(totalStrands: total, greedyHarvest: greedy, withWanderer: withWanderer),
    };

    private static string StageName(Stage stage) => stage switch
    {
        Stage.Carriers => "一（载体）",
        Stage.Mortals => "二（修士）",
        Stage.Realms => "三（境界）",
        Stage.Stones => "四（万物）",
        _ => "五（坊市）",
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
        var stage = !hasMortals ? "一（载体）"
            : !hasRealms ? "二（修士）"
            : !hasBeasts && !hasStones ? "三（境界）"
            : !hasMarket ? "四（万物）"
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
                + $" · 库存软线 {rules.Market.StockSoftLine} · 平价收药 · 赈济单次 {rules.Market.ReliefCapStrands} 缕——库房修士，只持有不吸收）");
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
                    + $"（窗口售药 {steady.WindowSells} 株 · 运石 {steady.WindowHauls} 枚 · 赈济 {steady.WindowReliefs} 次）");
            if (hasMortals)
            {
                var investedShare = steady.MortalInvestedMean / rules.TotalStrands;
                Console.WriteLine($"  修士 {steady.CultivatorCountMean:F1} 人 · 随身灵气 {steady.MortalQiMean:F0} 缕"
                    + (hasRealms
                        ? $" + 修为 {steady.MortalInvestedMean:F0} 缕（锁仓——{investedShare:P0} 的盘在修为大坑里）"
                        : $"（无界蓄水池——{steady.MortalQiMean / rules.TotalStrands:P0} 的盘在人身上）"));
                if (hasRealms)
                    Console.WriteLine($"  金字塔：炼气 {steady.Realm0CountMean:F1} · 筑基 {steady.Realm1CountMean:F1}"
                        + $"（窗口突破 {steady.WindowBreakthroughs} 成 {steady.WindowBreakthroughFailures} 败 · 封顶累计 {report.Totals.Capped}）");
            }
            if (hasWanderer)
                Console.WriteLine($"  游方修士：{DescribeWandererRealm(steady.WandererRealmMean)} · 随身 {steady.WandererQiMean:F0} 缕"
                    + $" + 修为 {steady.WandererInvestedMean:F0} + 持石 {steady.WandererStonesMean:F1} 枚"
                    + $"（窗口转世 {steady.WindowRebirths} 次——转世重修，回村再攀一轮）");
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
            Console.WriteLine(hasBeasts && hasStones && rules.Market.Enabled
                ? (hasWanderer
                    ? "[PASS] 万物皆环、市集在赶、账两清：坊市是只持有不吸收的库房修士——钱与药各走各的账。"
                    : "[PASS] 市无客之稳态：钱沉坊市钱箱（软线为顶）、无人售药无赈济（设计如此），两条账仍分毫不差。")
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
        Console.WriteLine($"════════ 灵气循环 · {seeds} 种子扫局（{ticks} 息/局 · "
            + (hasBeasts ? "万物局" : hasRealms ? "境界局" : hasMortals ? "修士局" : "载体局")
            + (rules.Mortals.GreedyHarvest ? " · 贪婪" : "")
            + (hasBeasts && !hasWanderer ? " · 无人开环" : "") + "） ════════");
        Console.WriteLine();
        Console.WriteLine($"{"种子",4}  {"钱包均值",10}  {"灵田缕",9}  {"妖兽缕",8}  {"矿石",5}  {"修为缕",9}  {"人",4}  {"筑基",4}  {"吐纳/息",8}  {"猎妖/息",8}  {"碎石/息",8}  {"净流",7}  判定");
        foreach (var r in reports)
        {
            var s = r.Steady;
            Console.WriteLine($"{r.Seed,4}  {(s?.WalletMean ?? 0),10:F0}  {(s?.HerbQiMean ?? 0),9:F0}"
                + $"  {(s?.BeastQiMean ?? 0),8:F0}  {(s?.MineStonesMean ?? 0),5:F1}"
                + $"  {(s?.MortalInvestedMean ?? 0),9:F0}"
                + $"  {(s?.CultivatorCountMean ?? 0),4:F1}  {(s?.Realm1CountMean ?? 0),4:F1}"
                + $"  {(s?.IntakePerTick ?? 0),8:F1}  {(s?.HuntPerTick ?? 0),8:F1}  {(s?.CrushPerTick ?? 0),8:F1}"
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
        GranaryRelief relief => $"[{relief.Tick,6}] 赈济 {relief.Villager} 领赈济粮 {relief.Relieved} 缕",
        StonesDug dug => $"[{dug.Tick,6}] 挥镐 {dug.Digger} 得灵石 {dug.Count} 枚",
        StonesCrushed crush => $"[{crush.Tick,6}] 碎石 {crush.Crusher} {crush.Count} 枚 · 引出封灵 {crush.Qi} 缕",
        WandererReborn reborn => $"[{reborn.Tick,6}] 游方转世 · 归还 {reborn.ReturnedQi} 缕 · 传承灵石 {reborn.InheritedStonesQi} 缕 · 新灵根 {reborn.NewRoot}",
        CultivatorAwakened awake => $"[{awake.Tick,6}] 觉醒 {awake.LedgerName}（{awake.Root}）",
        CultivatorPassedAway pass => $"[{pass.Tick,6}] 坐化 {pass.LedgerName} · 归还 {pass.ReturnedQi} 缕",
        BreakthroughSucceeded brk => $"[{brk.Tick,6}] 突破 {brk.LedgerName} → {brk.RealmTitle} · 炼化 {brk.RefinedQi} 缕",
        BreakthroughFailed fail => $"[{fail.Tick,6}] 破境失败 {fail.LedgerName} · 溃散 {fail.DissipatedQi} 缕",
        CultivatorCapped cap => $"[{cap.Tick,6}] 封顶 {cap.LedgerName}（{cap.RealmTitle}——本地至境）",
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
