using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Application.Sim;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯三（境界与突破）的单元验收——剧本骰逐息断言：突破炼化、失败溃散、
/// 大境界延寿、封顶钉层、按需割的持有界。
/// </summary>
public class RegionRealmTests
{
    /// <summary>单人境界局：一个灵药田（默认 12 株）、一个修士名额、无保底。
    /// 剧本：觉醒必成、灵根凡品 ×1.0（采速炼气 10 / 筑基 32 缕/息）、寿元 720 息、
    /// 突破节律 1 息（每息可尝试）、突破掷骰按 DoubleValue（0.0 = 必成）。</summary>
    private static (Region Region, ScriptedRng Rng) OneRealmlessMortal()
    {
        var stage3 = Rulebook.Stage3();
        var rules = stage3 with
        {
            Mortals = stage3.Mortals with { PopCap = 1, PopFloor = 0 }
        };
        var rng = new ScriptedRng
        {
            DoubleValue = 0.0,
            DoubleQueue = new Queue<double>(new[] { 0.0, 0.34 }), // 觉醒机缘必成、灵根凡品
        };
        return (new Region(rules, rng), rng);
    }

    private static Rulebook OneMortalStage3()
    {
        var stage3 = Rulebook.Stage3();
        return stage3 with { Mortals = stage3.Mortals with { PopCap = 1, PopFloor = 0 } };
    }

    [Fact]
    public void 突破成功_需求炼入修为_层进一()
    {
        var (region, rng) = OneRealmlessMortal();

        // 凡品 10 缕/息：t=61 起采，第 75 息攒 150 —— 未满一层需求，无从突破
        for (var t = 0; t < 75; t++) region.EvolveOneTick();
        var mortal = Assert.Single(region.Cultivators);
        Assert.Equal(Qi.Of(150), mortal.Qi);
        Assert.Equal(Qi.Zero, mortal.Invested);
        Assert.Equal(0, region.BreakthroughsTotal);

        region.EvolveOneTick(); // 第 76 息：采满 160 → 同息突破（账序 ⑥ 采 → ⑦ 破）

        Assert.Equal(1, region.BreakthroughsTotal);
        Assert.Equal(Qi.Zero, mortal.Qi);               // 需求全额炼入修为
        Assert.Equal(Qi.Of(160), mortal.Invested);      // 修为大坑的第一锹
        Assert.Equal(1, mortal.Layer);                  // 炼气·二层
        Assert.Equal(160, region.Ledger.RefinedTotal);  // 科目「炼化」累计
        Assert.Equal(Qi.Of(160), region.Audit().MortalInvested);
        Assert.True(region.Audit().Passed);             // 账户内转移：恒等式分毫不动
    }

    [Fact]
    public void 突破失败_四成溃散归还钱包()
    {
        var rules = OneMortalStage3();
        var rng = new ScriptedRng
        {
            DoubleValue = 0.99, // 掷骰必败（0.99 ≥ 0.92×0.9）
            DoubleQueue = new Queue<double>(new[] { 0.0, 0.34 }),
        };
        var region = new Region(rules, rng);

        for (var t = 0; t < 75; t++) region.EvolveOneTick();
        var mortal = Assert.Single(region.Cultivators);
        Assert.Equal(Qi.Of(150), mortal.Qi);

        region.EvolveOneTick(); // 第 76 息：采满 160 → 破境失败

        Assert.Equal(1, region.BreakthroughFailuresTotal);
        Assert.Equal(Qi.Of(96), mortal.Qi);                 // 160 − 64（四成）
        Assert.Equal(Qi.Zero, mortal.Invested);
        Assert.Equal(64, region.DissipatedStrandsTotal);    // 溃散累计
        Assert.Equal(64, region.Ledger.DepositedTotal);     // 已归钱包（科目「溃散」）
        var entry = Assert.Single(region.Ledger.Entries.Where(e => e.Op == "溃散").ToList());
        Assert.Equal("李青山", entry.From);
        Assert.True(region.Audit().Passed);
    }

    [Fact]
    public void 大境界晋升_延寿至新境界上限()
    {
        var (region, _) = OneRealmlessMortal();

        // 凡品爬满炼气九层（累计 6366 缕 · 10 缕/息）约 700 息，寿元 720 足够
        for (var t = 0; t < 710; t++) region.EvolveOneTick();
        var mortal = Assert.Single(region.Cultivators);
        Assert.Equal(1, mortal.RealmIndex);          // 已入筑基
        Assert.Equal(0, mortal.Layer);               // 筑基·初期
        Assert.Equal(1200, mortal.LifespanInTicks);  // max(720, 60 岁 + 40 岁) = 100 岁
        Assert.False(mortal.IsCapped);

        // 筑基采速 20×功法1.6×凡品 = 32 缕/息：十息采三百二十
        var before = region.HarvestedStrandsTotal;
        for (var t = 0; t < 10; t++) region.EvolveOneTick();
        Assert.Equal(320, region.HarvestedStrandsTotal - before);
    }

    [Fact]
    public void 封顶钉层_不采不动_坐化归还修为全额()
    {
        var (region, _) = OneRealmlessMortal();

        // 天梯全程的需求总额（如实入账的分毫标准——手算会进错位，让天梯自己报数）
        long ladderSum = 0;
        for (var r = 0; r < region.Ladder.Count; r++)
            for (var l = 0; l < region.Ladder.LayerCount(r); l++)
                ladderSum += region.Ladder.NeedOf(r, l);

        // 全程必成：凡品爬完天梯约 950 息封顶；寿元 1200 + 觉醒偏移 60 → 第 1260 息坐化
        // （同息或有新生儿入册——觉醒在账序 ⑧，采集 ⑥ 已过，新生儿两手空空）
        for (var t = 0; t < 1_260; t++)
        {
            region.EvolveOneTick();
            if (t == 1_100) // 封顶后百余息：不采不动
            {
                var m = Assert.Single(region.Cultivators);
                Assert.True(m.IsCapped);
                Assert.Equal(1, m.RealmIndex);
                Assert.Equal(2, m.Layer);                    // 钉在筑基·后期
                Assert.Equal(Qi.Of(ladderSum), m.Invested);  // 天梯全程如实入账
                Assert.Equal(Qi.Zero, m.Qi);                 // 封顶不采
            }
        }

        Assert.Equal(1, region.PassedAwayTotal);
        // 坐化一瞬：修为全额归还；在册者皆新生儿（觉醒与坐化同息合拍时）——两手空空
        Assert.Equal(ladderSum, region.MortalReturnStrandsTotal);
        foreach (var m in region.Cultivators)
        {
            Assert.Equal(Qi.Zero, m.Qi);
            Assert.Equal(Qi.Zero, m.Invested);
        }
        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.Equal(Qi.Zero, audit.MortalHoldings);
    }

    [Fact]
    public void 按需割_修士灵气永不越本层需求一拍()
    {
        // 性质断言（随机局 20 万息×快查）：ByNeed 之下，随身灵气 ≤ 本层需求 + 一拍采速
        // ——阶梯二「无界蓄水池」在阶梯三被修为大坑闭合的直接证据
        var region = new Region(Rulebook.Stage3(), new SeededRng(11));
        var ladder = region.Ladder;

        for (var t = 0; t < 20_000; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {audit.Tick} 息违例：{audit}");

            foreach (var m in region.Cultivators)
            {
                var need = ladder.NeedOf(m.RealmIndex, m.Layer);
                var maxWant = ladder.Realms[m.RealmIndex].HarvestRateStrands * 5; // 最猛灵根一拍
                Assert.True(m.Qi.Strands <= need + maxWant,
                    $"第 {region.Tick} 息 {m.LedgerName} 灵气 {m.Qi.Strands} > 需求 {need}+{maxWant}");
            }
        }
    }

    [Fact]
    public void 修士账户自洽_易主减去溃散坐化等于在册()
    {
        var region = new Region(Rulebook.Stage3(), new SeededRng(7));

        for (var t = 0; t < 30_000; t++) region.EvolveOneTick();
        Assert.True(region.Audit().Passed);

        long qi = 0, invested = 0;
        foreach (var m in region.Cultivators)
        {
            qi += m.Qi.Strands;
            invested += m.Invested.Strands;
        }
        // 修士账户唯一的进项是采集，出项是溃散与坐化——三数闭环
        Assert.Equal(region.HarvestedStrandsTotal - region.DissipatedStrandsTotal - region.MortalReturnStrandsTotal,
            qi + invested);
        // 钱包入账分解：枯亡 + 坐化 + 溃散（三条归路同账）
        Assert.Equal(region.WitherReturnStrandsTotal + region.MortalReturnStrandsTotal + region.DissipatedStrandsTotal,
            region.Ledger.DepositedTotal);
        // 炼化只进修为不动钱包
        Assert.Equal(region.Ledger.RefinedTotal, region.RefinedStrandsTotal);
    }

    [Fact]
    public void 突破事件_携带境界落款与炼化数额()
    {
        var (region, _) = OneRealmlessMortal();

        for (var t = 0; t < 75; t++) region.EvolveOneTick();
        region.DequeueEvents();

        region.EvolveOneTick(); // 第 76 息：突破

        var events = region.DequeueEvents().ToList();
        var succeeded = Assert.IsType<BreakthroughSucceeded>(
            Assert.Single(events.Where(e => e is BreakthroughSucceeded).ToList()));
        Assert.Equal(76, succeeded.Tick);
        Assert.Equal("李青山", succeeded.LedgerName);
        Assert.Equal(0, succeeded.ToRealm);
        Assert.Equal(1, succeeded.ToLayer);
        Assert.Equal("炼气·二层", succeeded.RealmTitle);
        Assert.Equal(Qi.Of(160), succeeded.RefinedQi);
    }
}

/// <summary>
/// 阶梯三（境界与突破）的模拟级验收——修为大坑闭合修士持有，金字塔立起来。
/// </summary>
public class Stage3SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 境界局_恒等式逐息为零_天梯在攀且稳态(ulong seed)
    {
        var report = Runner.Run(Rulebook.Stage3(), seed, 200_000, RunOptions.Realm);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        Assert.NotNull(report.Steady);
        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 天梯在攀：突破与修为存量（RealmsClimbing 判据的独立复核）
        Assert.True(steady.WindowBreakthroughs >= 10);
        Assert.True(steady.MortalInvestedMean >= 1_000, $"修为存量 {steady.MortalInvestedMean:F0}");

        // 金字塔：底在炼气、顶在筑基（村容炼气出筑基）
        Assert.True(steady.Realm0CountMean >= 1.0, $"炼气 {steady.Realm0CountMean:F1}");
        Assert.True(steady.Realm1CountMean >= 0.5, $"筑基 {steady.Realm1CountMean:F1}");

        // 修为大坑闭合持有：随身灵气远小于按需上限（不是阶梯二的无界蓄水池）
        Assert.True(steady.MortalQiMean <= 8_000, $"随身灵气 {steady.MortalQiMean:F0} 失界");

        // 流量平衡：吐纳 ⇄ 归还（枯亡 + 坐化 + 溃散）
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0, $"净流 {steady.NetPerTick:F2} 缕/息超容差");
    }

    [Fact]
    public void 收敛慢模式_种子5四十万息_严格口径亦收敛()
    {
        // 封顶筑基寿至 100 岁（1200 息世代波）——20 万息下种子 5 的钱包仍在漂移
        // （Realm 口径放行），40 万息严格口径（0.02）收敛：慢模式是真的收敛，不是晃荡
        var report = Runner.Run(Rulebook.Stage3(), 5UL, 400_000, RunOptions.Standard);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
    }

    [Fact]
    public void 修为大坑对照_阶梯三灵气远小于阶梯二无界蓄水池()
    {
        // 同种子同盘：按需割（阶梯三）vs 无界采（阶梯二）——修士随身灵气的量级差
        var realmless = Runner.Run(Rulebook.Stage2(), 7UL, 200_000);
        var realms = Runner.Run(Rulebook.Stage3(), 7UL, 200_000, RunOptions.Realm);

        Assert.True(realmless.Passed);
        Assert.True(realms.Passed);
        var hoard = realmless.Steady!.MortalQiMean;
        var disciplined = realms.Steady!.MortalQiMean;
        Assert.True(disciplined < hoard / 3,
            $"按需割 {disciplined:F0} 缕 vs 无界采 {hoard:F0} 缕——大坑没咬住");
    }

    [Fact]
    public void 贪婪局_守恒分毫不差_枯田且饿死天梯()
    {
        var shallow = Runner.Run(Rulebook.Stage3(greedyHarvest: false), 7UL, 200_000, RunOptions.Realm);
        var greedy = Runner.Run(Rulebook.Stage3(greedyHarvest: true), 7UL, 200_000, RunOptions.Realm);

        Assert.True(shallow.Passed, string.Join("；", shallow.FailReasons));

        // 账的底线：贪婪烂的是生态不是账
        Assert.Empty(greedy.InvariantViolations);
        Assert.True(greedy.Totals.Stripped >= 1, "贪婪局应有薅死");

        // 阶梯三的贪婪更狠：田枯死（生发上万、在田归零）、天梯被饿死（修为存量塌掉）
        Assert.NotNull(greedy.Steady);
        Assert.True(greedy.Steady!.HerbCountMean <= shallow.Steady!.HerbCountMean,
            "贪婪田不瘦——病根未现");
        Assert.True(greedy.Steady!.MortalInvestedMean < shallow.Steady!.MortalInvestedMean,
            "贪婪之下天梯反而更肥——病根未现");
    }

    [Fact]
    public void 贫瘠小盘_境界局_守恒与活口()
    {
        var report = Runner.Run(Rulebook.Stage3(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
    }

    [Fact]
    public void 多种子扫局_三十二局全过()
    {
        var reports = Runner.Sweep(Rulebook.Stage3(), 32, 200_000, RunOptions.Realm);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");

        var wallets = reports.Select(r => r.Steady!.WalletMean).Order().ToArray();
        Assert.InRange(wallets[^1] - wallets[0], 0, 6_000);
    }
}
