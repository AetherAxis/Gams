using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>
/// 用例：跑一局模拟（灵气循环——载体局/修士局/境界局/万物局由规则册决定）。
///
/// 逐息演化、逐息核账（钱包恒等式与灵石枚数账从实体状态独立重算，整数账——误差必须为零）、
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

            int realm0 = 0, realm1 = 0, realm2 = 0;
            foreach (var m in region.Cultivators)
            {
                switch (m.RealmIndex)
                {
                    case 0: realm0++; break;
                    case 1: realm1++; break;
                    default: realm2++; break;
                }
            }
            var wanderer = region.Wanderer;

            samples.Add(new TickSample(
                audit.Tick,
                audit.WalletBalance.Strands,
                audit.HerbHoldings.Strands,
                audit.HerbCount,
                audit.SaturatedHerbs,
                audit.BeastHoldings.Strands,
                audit.BeastCount,
                audit.MineStones,
                audit.MarketStones,
                audit.MarketGranary.Strands,
                audit.MortalHoldings.Strands,
                audit.MortalInvested.Strands,
                audit.MortalStones,
                audit.CultivatorCount,
                WandererQiStrands: wanderer?.Qi.Strands ?? 0,
                WandererInvestedStrands: wanderer?.Invested.Strands ?? 0,
                WandererStones: wanderer?.Stones ?? 0,
                WandererRealmIndex: wanderer?.RealmIndex ?? 0,
                realm0, realm1, realm2,
                audit.DrawnTotal,
                audit.DepositedTotal,
                region.HarvestedStrandsTotal,
                region.RefinedStrandsTotal,
                region.DissipatedStrandsTotal,
                region.MortalReturnStrandsTotal,
                region.BeastIntakeStrandsTotal,
                region.HuntedStrandsTotal,
                region.HuntedBeastsTotal,
                region.MintedStonesTotal,
                region.CrushedStonesTotal,
                region.DugStonesTotal,
                region.WandererRebirthsTotal,
                region.HauledStonesTotal,
                region.SoldPlantsTotal,
                region.SoldStrandsTotal,
                region.StonesPaidTotal,
                region.ReliefStrandsTotal,
                region.ReliefsTotal,
                region.SproutedTotal,
                region.WitheredTotal,
                region.StrippedTotal,
                region.AwakenedTotal,
                region.PassedAwayTotal,
                region.BreakthroughsTotal,
                region.BreakthroughFailuresTotal));

            foreach (var e in region.DequeueEvents())
            {
                if (eventsTail.Count == TailKeep) eventsTail.Dequeue();
                eventsTail.Enqueue(e);
            }
        }

        var steady = SteadyStateAnalysis.Analyze(samples, rules, options);

        // 活口：循环没停（有生发、有枯亡、田里还有药）；修士局另需人丁与坐化；
        // 境界局另需突破真的发生过（天梯在爬）；万物局另需双环被开过（猎妖与碎石）
        // ——贫瘠局的全部要求，标准局的底线
        var herbLiveness = region.SproutedTotal >= rules.Flora.HerbSlots / 2
                           && region.WitheredTotal >= 1
                           && region.Herbs.Count >= 1;
        var mortalLiveness = rules.Mortals.PopCap == 0
                             || (region.AwakenedTotal >= 1
                                 && region.PassedAwayTotal >= 1
                                 && region.Cultivators.Count >= 1);
        var realmLiveness = rules.Mortals.Realms.Count == 0
                            || region.BreakthroughsTotal >= 1;
        var ringLiveness = !rules.Wanderer.Present
                           || (region.HuntedBeastsTotal >= 1 && region.CrushedStonesTotal >= 1);
        var marketLiveness = !rules.Market.Enabled || !rules.Wanderer.Present
                             || (region.Market.IsOpen && region.SoldPlantsTotal >= 1);

        var failures = new List<string>();
        if (violations.Count > 0)
            failures.Add($"恒等式被破：首个违例 {violations[0]}");
        if (!herbLiveness)
            failures.Add($"灵药循环停滞：生发 {region.SproutedTotal} · 枯亡 {region.WitheredTotal} · 在田 {region.Herbs.Count}");
        if (!mortalLiveness)
            failures.Add($"修士循环停滞：觉醒 {region.AwakenedTotal} · 坐化 {region.PassedAwayTotal} · 在册 {region.Cultivators.Count}");
        if (!realmLiveness)
            failures.Add($"天梯无人攀：突破 {region.BreakthroughsTotal}");
        if (!ringLiveness)
            failures.Add($"双环未开：猎妖 {region.HuntedBeastsTotal} · 碎石 {region.CrushedStonesTotal}");
        if (!marketLiveness)
            failures.Add($"市集冷清：开张 {region.Market.IsOpen} · 售药 {region.SoldPlantsTotal}");
        if (options.RequireSteadyState)
        {
            if (steady == null) failures.Add("局太短，无法评稳态");
            else if (!steady.Converged) failures.AddRange(steady.Failures);
        }

        var totals = new CycleTotals(
            region.SproutedTotal, region.WitheredTotal, region.StrippedTotal,
            region.BeastSpawnedTotal, region.HuntedBeastsTotal, region.HuntedStrandsTotal,
            region.MintedStonesTotal, region.DugStonesTotal, region.CrushedStonesTotal,
            region.HauledStonesTotal, region.SoldPlantsTotal, region.SoldStrandsTotal,
            region.StonesPaidTotal, region.ReliefStrandsTotal,
            region.WandererRebirthsTotal,
            region.AwakenedTotal, region.PassedAwayTotal,
            region.BreakthroughsTotal, region.BreakthroughFailuresTotal, region.CappedTotal,
            region.HarvestedStrandsTotal, region.RefinedStrandsTotal, region.DissipatedStrandsTotal,
            region.WitherReturnStrandsTotal, region.MortalReturnStrandsTotal);

        return new SimulationReport(
            rules, seed, ticks, checks, violations, steady,
            herbLiveness && mortalLiveness && realmLiveness && ringLiveness && marketLiveness,
            totals,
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
