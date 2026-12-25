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
/// 阶梯五（坊市——只持有不吸收的库房修士）的单元验收：演化开张、商队运石、
/// 平价收药、粮仓存药回流、枚数账与恒等式全维。
/// </summary>
public class RegionMarketTests
{
    private static ScriptedRng UnluckyRng() => new() { DoubleValue = 0.99 };

    [Fact]
    public void 演化开张_村中修士渐多集市成形()
    {
        var region = new Region(Rulebook.Stage5(), UnluckyRng());

        // 觉醒保底：t=60/120 两位村民入册（骰子全落空也拦不住）。
        // 账序：觉醒居末（⑭），坊市开张检查在其后一息（⑥）——第 121 息集市成形
        for (var t = 0; t < 120; t++) region.EvolveOneTick();
        Assert.False(region.Market.IsOpen);

        region.EvolveOneTick(); // 第 121 息：村中另有 2 名修士，集市自然成形

        Assert.True(region.Market.IsOpen);
        Assert.Equal(0, region.Market.StoneStock); // 货架空空，从零攒起
        Assert.Equal(0, region.Market.Granary.Strands);
        var opened = Assert.IsType<MarketOpened>(
            Assert.Single(region.DequeueEvents().Where(e => e is MarketOpened).ToList()));
        Assert.Equal(121, opened.Tick);
    }

    [Fact]
    public void 商队运石_矿藏到坊市_软线为顶()
    {
        var region = new Region(Rulebook.Stage5(), UnluckyRng());

        // 开张于 t=121，商队节律 30 息（无抖动）：首趟 t=151，矿里有石就运
        for (var t = 0; t < 150; t++) region.EvolveOneTick();
        Assert.Equal(0, region.HauledStonesTotal);

        region.EvolveOneTick(); // 第 151 息：首趟

        Assert.Equal(1, region.HauledStonesTotal);
        Assert.Equal(1, region.Market.StoneStock);
        Assert.Contains(region.Ledger.Entries, e => e.Op == "易主" && e.From == "灵石矿" && e.To == "坊市" && e.Amount.Strands == 100);
        Assert.True(region.Audit().Passed); // 枚数账：凝 − 炼 == 矿 + 持石 + 坊市库存
    }

    [Fact]
    public void 无客坊市_钱沉钱箱_软线为顶()
    {
        // 有市无客（无游方修士）：坊市照开、商队照运——钱一枚枚沉进钱箱直至软线
        var region = new Region(Rulebook.Stage5(withWanderer: false), new SeededRng(7));

        for (var t = 0; t < 30_000; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }

        Assert.True(region.Market.IsOpen);
        Assert.True(region.Market.StoneStock >= 290, $"钱箱 {region.Market.StoneStock} 枚未及软线");
        Assert.True(region.Market.StoneStock <= 300, "钱箱越软线");
        Assert.Equal(0, region.SoldPlantsTotal);      // 无客：无售药
        Assert.Equal(0, region.Market.Granary.Strands); // 无收药即无粮
        Assert.Equal(0, region.ReliefsTotal);         // 无粮即无存药回流
    }

    [Fact]
    public void 平价收药_粮仓账自洽()
    {
        var region = new Region(Rulebook.Stage5(), new SeededRng(7));

        for (var t = 0; t < 30_000; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }

        Assert.True(region.SoldPlantsTotal >= 10, $"售药 {region.SoldPlantsTotal} 株");
        Assert.True(region.ReliefsTotal >= 1, "田荒之年应有过存药回流");

        // 粮仓账自洽：进（售药） − 出（存药回流） == 存（粮仓）——唯一进出的两口
        Assert.Equal(region.SoldStrandsTotal - region.ReliefStrandsTotal,
            region.Market.Granary.Strands);

        // 平价无滑点：付石 × 封灵 ≈ 售药蕴灵（逐趟取整，误差 < 每株一石）
        var slack = region.SoldPlantsTotal * 100;
        Assert.InRange(region.SoldStrandsTotal - region.StonesPaidTotal * 100, 0, slack);

        // 枚数账独立复核：凝 − 炼 == 矿 + 修士持石 + 坊市库存
        var mortalStones = region.Cultivators.Sum(m => m.Stones) + region.Wanderer!.Stones;
        Assert.Equal(region.MintedStonesTotal - region.CrushedStonesTotal,
            region.Mine.Count + mortalStones + region.Market.StoneStock);
    }

    [Fact]
    public void 坊市持有计入修士_恒等式含坊市()
    {
        // 坊市是修士：库存与粮仓计入③——审计恒等式必须含它（随机局逐息核验）
        var region = new Region(Rulebook.Stage5(), new SeededRng(11));

        for (var t = 0; t < 20_000; t++) region.EvolveOneTick();

        Assert.True(region.Market.StoneStock > 0);
        Assert.True(region.Market.Granary.Strands >= 0);
        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.Equal(0, audit.StoneCountError);
    }
}

/// <summary>
/// 阶梯五的模拟级验收——市集在赶、账两清、钱与药各走各的账。
/// </summary>
public class Stage5SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 坊市局_双账逐息为零_市集在赶且稳态(ulong seed)
    {
        var report = Runner.Run(Rulebook.Stage5(), seed, 200_000, RunOptions.Market);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        Assert.NotNull(report.Steady);
        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 市集在赶（MarketCycling 判据的独立复核）
        Assert.True(steady.WindowSells >= 10, $"售药 {steady.WindowSells} 株");
        Assert.True(steady.WindowHauls >= 10, $"运石 {steady.WindowHauls} 枚");

        // 社会闭环：粮仓有存、荒年放粮
        Assert.True(steady.GranaryMean >= 1.0, $"粮仓 {steady.GranaryMean:F0} 缕");

        // 凝 ⇄ 炼仍平衡，双环仍开
        Assert.True(steady.WindowCrushed >= 10);
        Assert.True(steady.WindowHunted >= 10);
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0, $"净流 {steady.NetPerTick:F2} 超容差");
    }

    [Fact]
    public void 无客坊市局_市集冷清是设计_账仍两清()
    {
        var report = Runner.Run(Rulebook.Stage5(withWanderer: false), 7UL, 200_000, RunOptions.Market);

        // 有市无客：钱沉钱箱（软线为顶）——判据豁免，账必须两清
        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        var steady = report.Steady!;
        Assert.Equal(0, report.Totals.SoldPlants);
        Assert.True(steady.MarketStonesMean >= 290, $"钱箱 {steady.MarketStonesMean:F1} 未及软线");
    }

    [Fact]
    public void 贫瘠小盘_坊市局_守恒与活口()
    {
        var report = Runner.Run(Rulebook.Stage5(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
    }

    [Fact]
    public void 收敛慢模式_种子4五十万息_严格口径亦收敛()
    {
        // 钱政充满 + 游方世代的慢模式：20 万息下种子 4 的钱包仍在漂移（Market 口径放行），
        // 50 万息严格口径（0.02）收敛——慢模式是真的收敛，不是晃荡
        var report = Runner.Run(Rulebook.Stage5(), 4UL, 500_000, RunOptions.Standard);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
    }

    [Fact]
    public void 多种子扫局_三十二局全过()
    {
        var reports = Runner.Sweep(Rulebook.Stage5(), 32, 200_000, RunOptions.Market);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");

        var wallets = reports.Select(r => r.Steady!.WalletMean).Order().ToArray();
        Assert.InRange(wallets[^1] - wallets[0], 0, 8_000);
    }
}
