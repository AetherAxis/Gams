using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Legacy;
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
/// 世界局（阶梯六）另走 RunWorld：三区各自立账 + 全图恒等式逐息核验，
/// 判定口径见 WorldSimulationReport（村被设计为被上行链抽薄，不套单区稳态判据）。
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

            samples.Add(SampleRegion(region, audit));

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
            region.WitherReturnStrandsTotal, region.MortalReturnStrandsTotal,
            region.BeastTidesTotal, region.MortalsFellInTideTotal + region.InfightingDeathsTotal,
            region.BeastsFellInTideTotal, region.WarReturnStrandsTotal,
            region.FoundationEntriesTotal, region.GoldenCoreEntriesTotal);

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

    // ================== 世界局（阶梯六——区划/迁徙） ==================

    /// <summary>
    /// 跑一局天下：三区各自演化、各自立账，World 统辖迁徙/游方/商队。
    /// 判定是诚实的新页：恒等式（三区含跨区项 + 全图）逐息为零；三区皆活；
    /// 上行链在流（人徙、货运、游方轮回）；全图流量相抵（跨区不动钱包）。
    /// 单区稳态照采只作读数（村被设计为被上行链抽薄——不套单区钱包收敛判据）。
    /// </summary>
    public WorldSimulationReport RunWorld(WorldRulebook rules, ulong seed, long ticks, RunOptions? options = null)
    {
        options ??= RunOptions.War;
        var world = new World(rules, new SeededRng(seed));
        var regions = new[] { world.Village, world.Town, world.City }; // 代表口径：全采样
        // 非代表区（多村多镇）：轻核账（无分配流量式）+ 事件弃置——叙述只走代表区
        var extras = world.AllRegions.Except(regions).ToArray();

        var sampleLists = new List<TickSample>[3];
        var violationLists = new List<AuditResult>[3];
        for (var i = 0; i < 3; i++)
        {
            sampleLists[i] = new List<TickSample>((int)Math.Min(ticks, 500_000));
            violationLists[i] = new List<AuditResult>();
        }
        var eventsTail = new Queue<IDomainEvent>(TailKeep);
        var lastAudits = new AuditResult[3];
        var checks = 0L;
        var globalErrorMax = 0L;
        var globalStoneErrorMax = 0L;
        var extraViolations = new List<(Region Region, long Tick, long Error, long StoneError)>();

        for (var t = 0L; t < ticks; t++)
        {
            world.EvolveOneTick();

            for (var i = 0; i < 3; i++)
            {
                var audit = regions[i].Audit();
                lastAudits[i] = audit;
                checks++;
                if (!audit.Passed && violationLists[i].Count < 5) violationLists[i].Add(audit);
                sampleLists[i].Add(SampleRegion(regions[i], audit));

                foreach (var e in regions[i].DequeueEvents())
                {
                    if (eventsTail.Count == TailKeep) eventsTail.Dequeue();
                    eventsTail.Enqueue(e);
                }
            }

            foreach (var region in extras)
            {
                var (error, stoneError) = region.CheckInvariant();
                checks++;
                if (error != 0 || stoneError != 0)
                {
                    if (extraViolations.Count < 5)
                        extraViolations.Add((region, world.Tick, error, stoneError));
                }
                region.DiscardEvents();
            }

            var (globalError, globalStoneError) = world.GlobalAudit();
            checks++;
            if (Math.Abs(globalError) > globalErrorMax) globalErrorMax = globalError;
            if (Math.Abs(globalStoneError) > globalStoneErrorMax) globalStoneErrorMax = globalStoneError;
        }

        // 非代表区违例并入村区违例册（报告口径：代表区的 violations + 非代表区摘要）
        foreach (var v in extraViolations)
            violationLists[0].Add(new AuditResult(v.Tick, v.Region.Name,
                v.Region.Total, v.Region.WalletBalance,
                Qi.Zero, 0, 0, Qi.Zero, Qi.Zero, 0,
                0, 0, 0,
                Qi.Zero, Qi.Zero, Qi.Zero, 0,
                v.Error, v.StoneError, false, 0, 0));


        var steadies = new SteadyStateAnalysis?[3];
        for (var i = 0; i < 3; i++)
            steadies[i] = SteadyStateAnalysis.Analyze(sampleLists[i], regions[i].Rules, options);

        // 三区皆活（各按其册：村验灵药换茬；v18 纯消费者层级验「吃进来了」——商路与
        // 保护费的入项 ≥1 且放粮喂过人；修士轮回、天梯有人攀；村另验坊市——游方在赶集）
        var liveness = true;
        var livenessDetail = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var r = regions[i];
            var rulesI = r.Rules;
            var herbAlive = rulesI.PureConsumerTier
                            ? r.CaravanStrandsInTotal + r.PollTaxReceivedTotal >= 1
                              && r.GrainFedStrandsTotal >= 1
                            : r.SproutedTotal >= rulesI.Flora.HerbSlots / 2
                              && r.WitheredTotal >= 1 && r.Herbs.Count >= 1;
            var mortalAlive = rulesI.Mortals.PopCap == 0
                              || (r.AwakenedTotal >= 1 && r.PassedAwayTotal >= 1 && r.Cultivators.Count >= 1);
            var realmAlive = rulesI.Mortals.Realms.Count == 0 || r.BreakthroughsTotal >= 1;
            var marketAlive = rulesI.Market.Enabled && i == 0 && rulesI.Wanderer.Present
                              ? r.Market.IsOpen && r.SoldPlantsTotal >= 1
                              : true; // 镇市坊市无本地游方客：库存自商路来，冷清不是失败
            if (!herbAlive) livenessDetail.Add(rulesI.PureConsumerTier
                ? $"{r.Name}口粮断流（商运入 {r.CaravanStrandsInTotal} · 税粮 {r.PollTaxReceivedTotal} · 放粮 {r.GrainFedStrandsTotal}）"
                : $"{r.Name}灵药停滞（生发{r.SproutedTotal}·枯亡{r.WitheredTotal}·在田{r.Herbs.Count}）");
            if (!mortalAlive) livenessDetail.Add($"{r.Name}修士停滞（觉醒{r.AwakenedTotal}·坐化{r.PassedAwayTotal}·在册{r.Cultivators.Count}）");
            if (!realmAlive) livenessDetail.Add($"{r.Name}天梯无人攀（突破{r.BreakthroughsTotal}）");
            if (!marketAlive) livenessDetail.Add($"{r.Name}市集冷清（开张{r.Market.IsOpen}·售药{r.SoldPlantsTotal}）");
            liveness = liveness && herbAlive && mortalAlive && realmAlive && marketAlive;
        }

        // 上行链在流：人徙上去了、货运上来了、镇市吃到粮了（两跳都要有）。
        // v17 多村多镇：村侧一律全郡聚合（诸村加总，非代表村独算——现实口径 81 村）
        var villageSealedQi = rules.Village.Stones.SealedQi;
        long vEmigrated = 0, vXferOut = 0, vXferIn = 0, vCaravanOut = 0, vPollPaid = 0,
             vPollStonesPaid = 0, vCaravanStonesIn = 0;
        foreach (var v in world.Villages)
        {
            vEmigrated += v.EmigratedTotal;
            vXferOut += v.XferOutTotal;
            vXferIn += v.XferInTotal;
            vCaravanOut += v.CaravanStrandsOutTotal;
            vPollPaid += v.PollTaxPaidTotal;
            vPollStonesPaid += v.PollTaxPaidStonesTotal;
            vCaravanStonesIn += v.CaravanStonesInTotal;
        }
        long tImmigrated = 0, tEmigrated = 0, tCaravanIn = 0, tXferIn = 0, tXferOut = 0,
             tPollPaid = 0, tPollReceived = 0, tPollStonesPaid = 0, tPollStonesReceived = 0,
             tGrainFed = 0, tWandererRebirths = 0;
        foreach (var t in world.Towns)
        {
            tImmigrated += t.ImmigratedTotal;
            tEmigrated += t.EmigratedTotal;
            tCaravanIn += t.CaravanStrandsInTotal;
            tXferIn += t.XferInTotal;
            tXferOut += t.XferOutTotal;
            tPollPaid += t.PollTaxPaidTotal;
            tPollReceived += t.PollTaxReceivedTotal;
            tPollStonesPaid += t.PollTaxPaidStonesTotal;
            tPollStonesReceived += t.PollTaxReceivedStonesTotal;
            tGrainFed += t.GrainFedStrandsTotal;
            tWandererRebirths += t.WandererRebirthsTotal;
        }
        // 纯人走的随身缕 = 出项 − 商运药 − 税货 − 税石封灵（货与税皆非人）
        var villagePeopleCarried = vXferOut - vCaravanOut - vPollPaid - vPollStonesPaid * villageSealedQi;
        var flows = new UpchainFlows(
            vEmigrated,
            villagePeopleCarried,
            tImmigrated, tEmigrated, world.City.ImmigratedTotal,
            tCaravanIn, world.City.CaravanStrandsInTotal,
            tGrainFed, world.City.GrainFedStrandsTotal,
            vCaravanStonesIn,
            vXferOut, vXferIn,
            tXferIn, tXferOut,
            world.City.XferInTotal,
            world.WandererJourneySteps,
            world.Village.WandererRebirthsTotal + tWandererRebirths
            + world.City.WandererRebirthsTotal,
            vPollPaid,
            tPollPaid,
            tPollReceived,
            world.City.PollTaxReceivedTotal,
            vPollStonesPaid,
            tPollStonesPaid,
            tPollStonesReceived,
            world.City.PollTaxReceivedStonesTotal);
        var pollTaxChained = !rules.Hierarchy.Poll.Enabled
                             || (vPollPaid >= 1
                                 && tPollPaid >= 1
                                 && tPollReceived == vPollPaid
                                 && world.City.PollTaxReceivedTotal == tPollPaid
                                 && tPollStonesReceived == vPollStonesPaid
                                 && world.City.PollTaxReceivedStonesTotal == tPollStonesPaid);
        var upchainFlow = vEmigrated >= 1 && tImmigrated >= 1
                          && tEmigrated >= 1 && world.City.ImmigratedTotal >= 1
                          && tCaravanIn >= 1                       // 镇收到了货（商路收购）
                          && tGrainFed >= 1                         // 镇真的吃到粮了（v18 强版验收）
                          && world.City.PollTaxReceivedTotal >= 1   // 市收到了税粮（镇→市食链）
                          && world.City.GrainFedStrandsTotal >= 1   // 市也吃到粮了
                          && pollTaxChained;

        // 游方轮回：完整攀登走得通（无游方之局豁免）
        var wandererLoop = !rules.Village.Wanderer.Present
                           || (world.WandererJourneySteps >= 3 && flows.WandererRebirths >= 1);

        // 全图流量相抵：跨区不动钱包——全郡净流应近零（吐纳总量作分母）。
        // v17 全量局修病：旧口径加代表区三家，但「抽」散在 81 村（修士吸灵攀升）、「还」聚于
        // 郡治（攀顶者坐化）——只采 1/81 个村，归还却全额入账，账平而三家之和不平（实测 −659
        // 缕/息）。改全郡口径：Σ全部地盘的账本计数增量（基线＝开局播种后——播种是开局存量，
        // 不计入运行期流量）；1+1+1 代表局两种口径恒等，行为不变。
        long drawnAll = 0, depositedAll = 0, openingDrawn = 0, openingDeposited = 0;
        foreach (var region in world.AllRegions)
        {
            drawnAll += region.Ledger.DrawnTotal;
            depositedAll += region.Ledger.DepositedTotal;
            var (d0, p0) = region.OpeningLedger;
            openingDrawn += d0;
            openingDeposited += p0;
        }
        double intakeSum = (drawnAll - openingDrawn) / (double)ticks;
        double returnSum = (depositedAll - openingDeposited) / (double)ticks;
        double netSum = intakeSum - returnSum;
        var flowBalanced = Math.Abs(netSum) <= Math.Max(0.5, options.FlowToleranceRatio * Math.Max(intakeSum, returnSum));

        var failures = new List<string>();
        for (var i = 0; i < 3; i++)
            if (violationLists[i].Count > 0)
                failures.Add($"{regions[i].Name}恒等式被破：首个违例 {violationLists[i][0]}");
        if (globalErrorMax != 0) failures.Add($"全图恒等式误差 {globalErrorMax}");
        if (globalStoneErrorMax != 0) failures.Add($"全图枚数账误差 {globalStoneErrorMax}");
        if (!liveness) failures.AddRange(livenessDetail);
        if (!upchainFlow)
            failures.Add($"上行链断流：村徙出 {flows.VillageEmigrated} · 镇徙入/出 {flows.TownImmigrated}/{flows.TownEmigrated}"
                         + $" · 市徙入 {flows.CityImmigrated} · 商运入镇 {flows.HerbsUpToTown}"
                         + $" · 镇放粮 {flows.GrainFedInTowns} · 市收税粮 {flows.CityPollTaxReceived}/放粮 {flows.GrainFedInCity}"
                         + $" · 保护费 村→镇 {flows.VillagePollTaxPaid}/镇收 {flows.TownPollTaxReceived}"
                         + $"，镇→市 {flows.TownPollTaxPaid}/市收 {flows.CityPollTaxReceived}");
        if (!wandererLoop)
            failures.Add($"游方轮回未走通：跨区 {flows.WandererSteps} 步 · 转世 {flows.WandererRebirths} 次");
        if (!flowBalanced) failures.Add($"全图流量失衡：净流和 {netSum:F2} 缕/息");

        // 流水尾三区合并按息排序（叙述用——账的口径只有一个）
        var journalTail = regions.SelectMany(r => r.Ledger.Entries)
            .OrderBy(e => e.Tick).TakeLast(TailKeep).ToArray();

        RegionOutcome Outcome(int i) => new(
            regions[i].Rules, lastAudits[i], sampleLists[i].Count,
            violationLists[i], steadies[i],
            regions[i].AwakenedTotal, regions[i].FoundationEntriesTotal, regions[i].GoldenCoreEntriesTotal);

        RegionCensus? Census(bool multi, IEnumerable<Region> list) => !multi ? null : new RegionCensus(
            list.Count(),
            list.Sum(r => r.AwakenedTotal),
            list.Sum(r => r.FoundationEntriesTotal),
            list.Sum(r => r.GoldenCoreEntriesTotal),
            list.Sum(r => (long)r.Cultivators.Count),
            list.Sum(r => r.Audit().MortalHoldings.Strands),
            list.Sum(r => r.Audit().MortalInvested.Strands),
            list.Sum(r => r.Audit().HerbHoldings.Strands),
            list.Sum(r => r.Audit().BeastHoldings.Strands),
            list.Sum(r => (long)r.Audit().MarketStones),
            list.Sum(r => r.Audit().MarketGranary.Strands),
            list.Sum(r => r.GrainFedStrandsTotal),
            list.Sum(r => r.MortalsFellInTideTotal + r.InfightingDeathsTotal),
            list.Sum(r => r.BeastTidesTotal));

        return new WorldSimulationReport(
            rules, seed, ticks, checks, globalErrorMax, globalStoneErrorMax,
            Outcome(0), Outcome(1), Outcome(2),
            Census(world.Villages.Count > 1, world.Villages),
            Census(world.Towns.Count > 1, world.Towns),
            flows,
            eventsTail.ToArray(), journalTail,
            netSum, intakeSum, returnSum,
            liveness, upchainFlow, wandererLoop, flowBalanced,
            failures.Count == 0, failures.ToArray());
    }

    /// <summary>世界局多种子扫局：一粒种子看不见的尾部事件由它暴露。</summary>
    public IReadOnlyList<WorldSimulationReport> SweepWorld(WorldRulebook rules, int seeds, long ticks, RunOptions? options = null)
    {
        var reports = new List<WorldSimulationReport>(seeds);
        for (var s = 1; s <= seeds; s++)
            reports.Add(RunWorld(rules, (ulong)s, ticks, options));
        return reports;
    }

    /// <summary>一息采样（单区——Run 与 RunWorld 共用，口径只有一个）。</summary>
    private static TickSample SampleRegion(Region region, AuditResult audit)
    {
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

        return new TickSample(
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
            region.BreakthroughFailuresTotal,
            region.BeastTidesTotal,
            region.MortalsFellInTideTotal + region.InfightingDeathsTotal,
            region.BeastsFellInTideTotal,
            region.WarReturnStrandsTotal);
    }
}
