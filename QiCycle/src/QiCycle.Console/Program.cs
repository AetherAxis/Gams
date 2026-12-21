using QiCycle.Application.Sim;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;

namespace QiCycle.ConsoleApp;

/// <summary>
/// 灵气循环 · 经济实验室入口（阶段一：载体循环）。
///   无参            —— 标准单局（青禾村 · 种子 7 · 10 万息）详细报告
///   --sweep 32      —— 32 种子扫局，一眼看分布与尾部
///   --seed N        —— 指定种子
///   --ticks N       —— 模拟息数
///   --total N       —— 立账之盘（改小即贫瘠局）
///   --no-steady     —— 贫瘠口径（只求守恒与活口）
/// 退出码：0 = 全过，1 = 有失败。
/// </summary>
internal static class Program
{
    private const double TicksPerYear = 12.0; // 12 息 = 1 年（DESIGN.md 3.4）

    private static int Main(string[] args)
    {
        ulong seed = 7;
        long ticks = 100_000;
        long total = 100_000;
        var sweep = 0;
        var requireSteady = true;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--sweep": sweep = ParseInt(args, ref i, 32); break;
                case "--seed": seed = (ulong)ParseInt(args, ref i, 7); break;
                case "--ticks": ticks = ParseInt(args, ref i, 100_000); break;
                case "--total": total = ParseInt(args, ref i, 100_000); break;
                case "--no-steady": requireSteady = false; break;
                default:
                    Console.Error.WriteLine($"未知参数：{args[i]}");
                    return 2;
            }
        }

        var rules = Rulebook.Stage1(totalStrands: total);
        var options = requireSteady ? RunOptions.Standard : RunOptions.Barren;
        var runner = new SimulationRunner();

        return sweep > 0
            ? RunSweep(runner, rules, sweep, ticks, options)
            : RunSingle(runner, rules, seed, ticks, options);
    }

    private static int RunSingle(SimulationRunner runner, Rulebook rules, ulong seed, long ticks, RunOptions options)
    {
        var report = runner.Run(rules, seed, ticks, options);

        Console.WriteLine("════════ 灵气循环 · 阶段一（载体） ════════");
        Console.WriteLine($"{rules.RegionName} · 盘 {Qi.Of(rules.TotalStrands)} 缕 · 灵田 {rules.HerbSlots} 株"
            + $" · 吐纳 {rules.HerbIntakeStrands} 缕/息 · 蕴灵上限 {rules.HerbStorageCap}"
            + $" · 寿限 {rules.HerbLifespanMin}–{rules.HerbLifespanMax} 息");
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
            Console.WriteLine($"  吐纳 {steady.IntakePerTick:F1} 缕/息 ⇄ 枯亡归还 {steady.ReturnPerTick:F1} 缕/息"
                + $"（净流 {FmtNet(steady.NetPerTick)}）");
            Console.WriteLine($"  换茬：窗口生发 {steady.WindowSprouts} 株 · 枯亡 {steady.WindowDeaths} 株"
                + $" · 累计生发 {report.SproutedTotal} · 枯亡 {report.WitheredTotal}");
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
            Console.WriteLine(report.RequireSteadyState
                ? "[PASS] 动态饱和稳态：田会满、茬会换、账不动——静止的不是循环，是误差。"
                : "[PASS] 贫瘠局：只求守恒与活口——天地虽薄，循环不灭。");
            return 0;
        }
        Console.WriteLine("[FAIL] 阶段一未过：");
        foreach (var reason in report.FailReasons) Console.WriteLine($"  · {reason}");
        return 1;
    }

    private static int RunSweep(SimulationRunner runner, Rulebook rules, int seeds, long ticks, RunOptions options)
    {
        var reports = runner.Sweep(rules, seeds, ticks, options);
        Console.WriteLine($"════════ 灵气循环 · 阶段一 · {seeds} 种子扫局（{ticks} 息/局） ════════");
        Console.WriteLine();
        Console.WriteLine($"{"种子",4}  {"钱包均值",10}  {"灵田缕",9}  {"株数",5}  {"吐纳/息",8}  {"归还/息",8}  {"净流",7}  判定");
        foreach (var r in reports)
        {
            var s = r.Steady;
            Console.WriteLine($"{r.Seed,4}  {(s?.WalletMean ?? 0),10:F0}  {(s?.HerbQiMean ?? 0),9:F0}"
                + $"  {(s?.HerbCountMean ?? 0),5:F1}  {(s?.IntakePerTick ?? 0),8:F1}  {(s?.ReturnPerTick ?? 0),8:F1}"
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

    /// <summary>净流的符号格式（显式拼装——净流 ±0 附近才是稳态，值得一个干净的显示）。</summary>
    private static string FmtNet(double v)
        => v > 0 ? $"+{v:0.0}" : v < 0 ? $"{v:0.0}" : "0.0";

    private static string Describe(IDomainEvent e) => e switch
    {
        HerbSprouted sprout => $"[{sprout.Tick,6}] 生发 {sprout.Herb}（寿限已掷）",
        HerbWithered wither => $"[{wither.Tick,6}] 枯亡 {wither.Herb} · 归还 {wither.ReturnedQi} 缕",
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
}
