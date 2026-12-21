using QiCycle.Application.Sim;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.ConsoleApp;

/// <summary>
/// 灵气循环 · 经济实验室入口。
///   无参                  —— 阶梯二标准局（青禾村 · 修士入局 · 种子 7 · 10 万息）
///   --stage carriers      —— 阶梯一（无人之局，纯载体循环）
///   --greedy-harvest      —— 贪婪采集（见株割到死——v9 病根对照）
///   --ab                  —— 浅采 vs 贪婪 A/B 对照（同种子）
///   --sweep 32            —— 32 种子扫局
///   --seed N / --ticks N / --total N / --no-steady（贫瘠口径）
/// 退出码：0 = 全过，1 = 有失败。
/// </summary>
internal static class Program
{
    private const double TicksPerYear = 12.0; // 12 息 = 1 年（DESIGN.md 3.4）

    private static int Main(string[] args)
    {
        ulong seed = 7;
        long ticks = 200_000; // 修士局的慢模式（世代混合）需要长局——短局会误报「未收敛」
        long total = 100_000;
        var sweep = 0;
        var requireSteady = true;
        var greedy = false;
        var stageCarriers = false;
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
                case "--stage":
                    stageCarriers = ParseString(args, ref i, "mortals") == "carriers";
                    break;
                case "--ab": ab = true; break;
                default:
                    Console.Error.WriteLine($"未知参数：{args[i]}");
                    return 2;
            }
        }

        var runner = new SimulationRunner();
        var options = requireSteady ? RunOptions.Standard : RunOptions.Barren;

        if (ab)
            return RunAb(runner, total, seed, ticks, options);

        var rules = stageCarriers
            ? Rulebook.Stage1(totalStrands: total)
            : Rulebook.Stage2(totalStrands: total, greedyHarvest: greedy);

        return sweep > 0
            ? RunSweep(runner, rules, sweep, ticks, options)
            : RunSingle(runner, rules, seed, ticks, options);
    }

    private static int RunSingle(SimulationRunner runner, Rulebook rules, ulong seed, long ticks, RunOptions options)
    {
        var report = runner.Run(rules, seed, ticks, options);
        var hasMortals = rules.Mortals.PopCap > 0;
        var stageName = hasMortals ? "二（修士）" : "一（载体）";

        Console.WriteLine($"════════ 灵气循环 · 阶梯{stageName} ════════");
        Console.WriteLine($"{rules.RegionName} · 盘 {Qi.Of(rules.TotalStrands)} 缕"
            + $" · 灵田 {rules.Flora.HerbSlots} 株（吐纳 {rules.Flora.HerbIntakeStrands} 缕/息 · 蕴灵上限 {rules.Flora.HerbStorageCap}"
            + $" · 寿限 {rules.Flora.HerbLifespanMin}–{rules.Flora.HerbLifespanMax} 息）");
        Console.WriteLine(hasMortals
            ? $"修士 {rules.Mortals.PopCap} 人（保底 {rules.Mortals.PopFloor} · 采速 {rules.Mortals.HarvestBaseStrands}×灵根"
            + $" · 寿元 {rules.Mortals.MortalLifespanMin}–{rules.Mortals.MortalLifespanMax} 息）"
            + (rules.Mortals.GreedyHarvest ? " · 贪婪采集（割到死）" : " · 浅采留青")
            : "无人之局（纯载体循环）");
        Console.WriteLine($"种子 {seed} · {ticks} 息（约 {(long)(ticks / TicksPerYear)} 年）");
        Console.WriteLine();

        Console.WriteLine("── 恒等式核验 ──");
        Console.WriteLine($"  逐息核账 {report.InvariantChecks} 次 · 违例 {report.InvariantViolations.Count}"
            + "（整数账：误差恒为 0，不是「噪声级」）");
        Console.WriteLine();

        if (report.Steady is { } steady)
        {
            Console.WriteLine($"── 稳态窗口（第 {steady.WindowStartTick} 息起 · {steady.WindowTicks} 息）──");
            Console.WriteLine($"  钱包 {steady.WalletMean:F0} ± {steady.WalletStd:F0} 缕"
                + $"（浓度 {steady.WalletMean / rules.TotalStrands:F2} · 长势 ×{0.2 + 1.3 * steady.WalletMean / rules.TotalStrands:F2}）");
            Console.WriteLine($"  灵田 {steady.HerbQiMean:F0} 缕 · {steady.HerbCountMean:F1} 株"
                + $"（熟株 {steady.SaturatedMean:F1} · 峰值 {steady.SaturatedMax}）");
            if (hasMortals)
                Console.WriteLine($"  修士 {steady.CultivatorCountMean:F1} 人 · 持有 {steady.MortalQiMean:F0} 缕"
                    + $"（体内灵气，无突破修为——{steady.MortalQiMean / rules.TotalStrands:P0} 的盘在人身上）");
            Console.WriteLine($"  灵药吐纳 {steady.IntakePerTick:F1} ⇄ 归还 {steady.ReturnPerTick:F1} 缕/息"
                + (hasMortals ? $"（枯亡 {steady.HerbReturnPerTick:F1} · 坐化 {steady.MortalReturnPerTick:F1}）" : "")
                + $"（净流 {FmtNet(steady.NetPerTick)}）");
            if (hasMortals)
                Console.WriteLine($"  修士采集 {steady.HarvestPerTick:F1} 缕/息 ⇄ 坐化归还 {steady.MortalReturnPerTick:F1} 缕/息"
                    + "（搬运工在搬，且终会回家）");
            Console.WriteLine($"  换茬：灵药 生发{steady.WindowSprouts}/枯亡{steady.WindowDeaths}"
                + (report.Totals.Stripped > 0 ? $"/薅死{report.Totals.Stripped}" : "")
                + (hasMortals ? $" · 修士 觉醒{steady.WindowAwakened}/坐化{steady.WindowPassedAway}" : ""));
            Console.WriteLine();
        }

        Console.WriteLine("── 账本流水（最近 8 笔）──");
        foreach (var entry in report.JournalTail.TakeLast(8))
            Console.WriteLine($"  {entry}");
        Console.WriteLine();

        Console.WriteLine("── 领域事件（最近 4 件）──");
        foreach (var e in report.EventsTail.TakeLast(4))
            Console.WriteLine($"  {Describe(e)}");
        Console.WriteLine();

        if (report.Passed)
        {
            Console.WriteLine(hasMortals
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
        Console.WriteLine($"════════ 灵气循环 · {seeds} 种子扫局（{ticks} 息/局 · "
            + (hasMortals ? "修士局" : "载体局") + (rules.Mortals.GreedyHarvest ? " · 贪婪" : "") + "） ════════");
        Console.WriteLine();
        Console.WriteLine($"{"种子",4}  {"钱包均值",10}  {"灵田缕",9}  {"修士缕",9}  {"人",4}  {"吐纳/息",8}  {"采集/息",8}  {"坐化/息",8}  {"净流",7}  判定");
        foreach (var r in reports)
        {
            var s = r.Steady;
            Console.WriteLine($"{r.Seed,4}  {(s?.WalletMean ?? 0),10:F0}  {(s?.HerbQiMean ?? 0),9:F0}"
                + $"  {(s?.MortalQiMean ?? 0),9:F0}  {(s?.CultivatorCountMean ?? 0),4:F1}"
                + $"  {(s?.IntakePerTick ?? 0),8:F1}  {(s?.HarvestPerTick ?? 0),8:F1}  {(s?.MortalReturnPerTick ?? 0),8:F1}"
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
    private static int RunAb(SimulationRunner runner, long total, ulong seed, long ticks, RunOptions options)
    {
        var shallow = runner.Run(Rulebook.Stage2(totalStrands: total, greedyHarvest: false), seed, ticks, options);
        var greedy = runner.Run(Rulebook.Stage2(totalStrands: total, greedyHarvest: true), seed, ticks, options);

        Console.WriteLine($"════════ A/B 对照 · 浅采留青 vs 贪婪割到死（种子 {seed} · {ticks} 息） ════════");
        Console.WriteLine();
        foreach (var (label, r) in new[] { ("浅采", shallow), ("贪婪", greedy) })
        {
            var s = r.Steady;
            Console.WriteLine($"── {label}（{(r.Passed ? "PASS" : "FAIL")}）──");
            if (s is null) { Console.WriteLine("  （局太短无稳态）"); continue; }
            Console.WriteLine($"  钱包 {s.WalletMean:F0} ± {s.WalletStd:F0} · 灵田 {s.HerbQiMean:F0} 缕（{s.HerbCountMean:F1} 株 · 熟 {s.SaturatedMean:F1}）"
                + $" · 修士 {s.CultivatorCountMean:F1} 人持 {s.MortalQiMean:F0}");
            Console.WriteLine($"  吐纳 {s.IntakePerTick:F1} · 采集 {s.HarvestPerTick:F1} · 坐化 {s.MortalReturnPerTick:F1} 缕/息"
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

    /// <summary>净流的符号格式（显式拼装——净流 ±0 附近才是稳态，值得一个干净的显示）。</summary>
    private static string FmtNet(double v)
        => v > 0 ? $"+{v:0.0}" : v < 0 ? $"{v:0.0}" : "0.0";

    private static string Describe(IDomainEvent e) => e switch
    {
        HerbSprouted sprout => $"[{sprout.Tick,6}] 生发 {sprout.Herb}（寿限已掷）",
        HerbWithered wither => $"[{wither.Tick,6}] 枯亡 {wither.Herb} · 归还 {wither.ReturnedQi} 缕",
        HerbStripped strip => $"[{strip.Tick,6}] 薅死 {strip.Herb}（贪婪采集，整株拿走）",
        CultivatorAwakened awake => $"[{awake.Tick,6}] 觉醒 {awake.LedgerName}（{awake.Root}）",
        CultivatorPassedAway pass => $"[{pass.Tick,6}] 坐化 {pass.LedgerName} · 归还 {pass.ReturnedQi} 缕",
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
