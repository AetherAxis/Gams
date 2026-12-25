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
/// 阶梯五·五（战争与回流）的单元验收：兽潮泄洪、内战汰弱、阵亡全额尸解归还——
/// 两条恒等式全程为零（战争是回流的泵，不是账的豁免）。
/// </summary>
public class RegionWarTests
{
    private static void RunTicks(Region region, long ticks)
    {
        for (var t = 0L; t < ticks; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }
    }

    /// <summary>阵亡归还的独立复核：事件流上的每一笔阵亡，总额必须与累计数分毫不差。</summary>
    private static long SumWarReturns(IReadOnlyList<IDomainEvent> events)
    {
        long sum = 0;
        foreach (var e in events)
        {
            switch (e)
            {
                case WarMortalFell fell: sum += fell.ReturnedQi.Strands; break;
                case WarBeastFell beast: sum += beast.ReturnedQi.Strands; break;
            }
        }
        return sum;
    }

    [Fact]
    public void 兽潮_林压淤满则潮起_阵亡全额尸解归还()
    {
        // 无人开环局：妖兽无人猎、冻成死期存款——林压淤满，兽潮自然泄洪
        var region = new Region(Rulebook.StageWars(withWanderer: false), new SeededRng(7));

        RunTicks(region, 6_000);

        Assert.True(region.BeastTidesTotal >= 1, $"兽潮 {region.BeastTidesTotal} 次未起");
        Assert.True(region.WarReturnStrandsTotal > 0, "阵亡归还为零——回流泵没转");
        // 账本流水只留滚动窗口，事件流才是全量：阵亡事件必有、逐笔总额与累计数分毫不差
        var events = region.DequeueEvents();
        Assert.Contains(events, e => e is WarMortalFell or WarBeastFell);
        Assert.Equal(region.WarReturnStrandsTotal, SumWarReturns(events));
    }

    [Fact]
    public void 兽潮战场_弱者死于兽口_强者剿灭来兽()
    {
        // 标准战争局（游方在局）：早期弱修士死于兽口、后期强者剿灭来兽——两种结局都会发生
        var region = new Region(Rulebook.StageWars(), new SeededRng(7));

        RunTicks(region, 30_000);

        Assert.True(region.MortalsFellInTideTotal >= 1, $"兽潮中修士阵亡 {region.MortalsFellInTideTotal}");
        Assert.True(region.BeastsFellInTideTotal >= 1, $"兽潮中妖兽剿灭 {region.BeastsFellInTideTotal}");
        // 游方修士游历在外，不参战——阵亡名册上没有他
        Assert.DoesNotContain(region.DequeueEvents(), e => e is WarMortalFell f && f.LedgerName == "游方修士");
    }

    [Fact]
    public void 内战_荒田饥馑淤积_最弱者败亡全额归还()
    {
        // 贫瘠小盘 + 低内战阈值（兽潮阈值推到天上——外科口径：只验内战这一环）
        var rules = Rulebook.StageWars(totalStrands: 6_000) with
        {
            War = new WarRules(TidePressureTicks: long.MaxValue, FaminePressureTicks: 100),
        };
        var region = new Region(rules, new SeededRng(7));

        RunTicks(region, 20_000);

        Assert.True(region.InfightingDeathsTotal >= 1, $"内战 {region.InfightingDeathsTotal} 次未起");
        var fell = region.DequeueEvents().OfType<WarMortalFell>().FirstOrDefault(e => e.Cause == "内战");
        Assert.NotNull(fell);
        Assert.True(fell!.ReturnedQi.Strands > 0, "内战阵亡归还为零");
        // 活口仍在：低阈值外科局汰得狠，但保底觉醒不断补位——村子灭不了
        // （内战在觉醒之后收尾，末息可能恰停在保底-1，下一息保底必醒——标准阈值局人口均值 6.2）
        Assert.True(region.Cultivators.Count >= 1, "内战汰空了村子");
        Assert.True(region.AwakenedTotal >= region.InfightingDeathsTotal, "杀得比醒得快——村子在凋零");
    }

    [Fact]
    public void 无战争之局_阶数不动_兽潮内战皆零()
    {
        // 阶梯五照旧（无战争之局）：兽潮与内战一步都不走——随机流不动
        var region = new Region(Rulebook.Stage5(), new SeededRng(7));

        RunTicks(region, 10_000);

        Assert.Equal(0, region.BeastTidesTotal);
        Assert.Equal(0, region.WarReturnStrandsTotal);
        Assert.DoesNotContain(region.Ledger.Entries, e => e.Op == "阵亡");
    }
}

/// <summary>
/// 阶梯五·五的模拟级验收——战争入局，账仍两清、循环仍畅、死期存款被强制泄洪。
/// </summary>
public class StageWarsSimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 战争局_双账逐息为零_阵亡回流在途(ulong seed)
    {
        var report = Runner.Run(Rulebook.StageWars(), seed, 200_000, RunOptions.War);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 回流泵在转：窗口里有兽潮、有阵亡、阵亡归还为正流
        Assert.True(steady.WindowTides >= 10, $"窗口兽潮 {steady.WindowTides} 次");
        Assert.True(steady.WindowWarDeaths + steady.WindowBeastsFell >= 10,
            $"窗口阵亡 {steady.WindowWarDeaths} 人 / 剿灭 {steady.WindowBeastsFell} 兽");
        Assert.True(steady.WarReturnPerTick > 0.0, $"阵亡回流 {steady.WarReturnPerTick:F2} 缕/息");
        // 循环仍畅：流量相抵（阵亡归还已计入归还族——净流仍应近零）
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0, $"净流 {steady.NetPerTick:F2} 超容差");
    }

    [Fact]
    public void 无人开环战争局_死期存款被强制泄洪()
    {
        // 兽潮是天地自己的泵：无人猎妖，妖兽冻满的 2×3000 死期存款被战争周期性强制开环
        var report = Runner.Run(Rulebook.StageWars(withWanderer: false), 7UL, 200_000, RunOptions.War);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        var steady = report.Steady!;
        Assert.True(steady.WindowTides >= 20, $"窗口兽潮 {steady.WindowTides} 次——泵没转起来");
        Assert.True(steady.BeastQiMean < 5_800,
            $"妖兽林 {steady.BeastQiMean:F0} 缕仍冻在 2×3000——死期存款没被泄洪");
        Assert.True(steady.WarReturnPerTick > 0.5, $"阵亡回流 {steady.WarReturnPerTick:F2} 缕/息");
    }

    [Fact]
    public void 贫瘠小盘_战争局_守恒与活口()
    {
        var report = Runner.Run(Rulebook.StageWars(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
    }

    [Fact]
    public void 收敛慢模式_种子3五十万息_严格口径亦收敛()
    {
        // 阵亡回流是脉冲式归还（一潮可吐上千缕入钱包），叠世代慢模式：20 万息下种子 3 的
        // 钱包仍在漂移（War 口径放行），50 万息满足 2% 严格口径——回流的脉冲被天地真的
        // 吸掉了（浓度负反馈数息即回吞），漂的是世代，不是泵
        var report = Runner.Run(Rulebook.StageWars(), 3UL, 500_000, RunOptions.Standard);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
    }

    [Fact]
    public void 多种子扫局_八局全过()
    {
        // 战争世代波比坊市局慢：扫局加深到 30 万息/局（种子 3 的钱包慢浪在 20 万息窗口仍在走）
        var reports = Runner.Sweep(Rulebook.StageWars(), 8, 300_000, RunOptions.War);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");
    }
}
