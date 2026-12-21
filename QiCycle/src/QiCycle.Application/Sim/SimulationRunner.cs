using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>
/// 用例：跑一局阶段一模拟（灵气循环 · 只载体）。
///
/// 逐息演化、逐息核账（钱包恒等式从实体状态独立重算，整数账——误差必须为零）、
/// 逐息采样，末段窗口做稳态判定。领域事件只留尾部若干（叙述用），
/// 统计一律走聚合的累计数——账的口径只有一个。
/// </summary>
public sealed class SimulationRunner
{
    private const int TailKeep = 16;

    public SimulationReport Run(Rulebook rules, ulong seed, long ticks, RunOptions? options = null)
    {
        options ??= RunOptions.Standard;
        var region = new Region(rules, new SeededRng(seed));

        var samples = new List<TickSample>((int)Math.Min(ticks, 500_000));
        var violations = new List<AuditResult>();
        var eventsTail = new Queue<IDomainEvent>(TailKeep);
        var checks = 0L;

        for (var t = 0L; t < ticks; t++)
        {
            region.EvolveOneTick();

            var audit = region.Audit();
            checks++;
            if (!audit.Passed && violations.Count < 5) violations.Add(audit);

            samples.Add(new TickSample(
                audit.Tick,
                audit.WalletBalance.Strands,
                audit.HerbHoldings.Strands,
                audit.HerbCount,
                audit.SaturatedHerbs,
                audit.DrawnTotal,
                audit.DepositedTotal,
                region.SproutedTotal,
                region.WitheredTotal));

            foreach (var e in region.DequeueEvents())
            {
                if (eventsTail.Count == TailKeep) eventsTail.Dequeue();
                eventsTail.Enqueue(e);
            }
        }

        var steady = SteadyStateAnalysis.Analyze(samples, rules, options);

        // 活口：循环没停（有生发、有枯亡、田里还有药）——贫瘠局的全部要求，标准局的底线
        var liveness = region.SproutedTotal >= rules.HerbSlots / 2
                       && region.WitheredTotal >= 1
                       && region.Herbs.Count >= 1;

        var failures = new List<string>();
        if (violations.Count > 0)
            failures.Add($"恒等式被破：首个违例 {violations[0]}");
        if (!liveness)
            failures.Add($"循环停滞：生发 {region.SproutedTotal} · 枯亡 {region.WitheredTotal} · 在田 {region.Herbs.Count}");
        if (options.RequireSteadyState)
        {
            if (steady == null) failures.Add("局太短，无法评稳态");
            else if (!steady.Converged) failures.AddRange(steady.Failures);
        }

        return new SimulationReport(
            rules, seed, ticks, checks, violations, steady, liveness,
            region.SproutedTotal, region.WitheredTotal,
            eventsTail.ToArray(),
            region.Ledger.Entries.TakeLast(TailKeep).ToArray(),
            options.RequireSteadyState,
            failures.Count == 0,
            failures.ToArray());
    }

    /// <summary>多种子扫局：一粒种子看不见的尾部事件由它暴露。</summary>
    public IReadOnlyList<SimulationReport> Sweep(Rulebook rules, int seeds, long ticks, RunOptions? options = null)
    {
        var reports = new List<SimulationReport>(seeds);
        for (var s = 1; s <= seeds; s++)
            reports.Add(Run(rules, (ulong)s, ticks, options));
        return reports;
    }
}
