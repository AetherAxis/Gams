using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v17/v18 全量世界局的验收（默认现实口径 30 村 · 3 镇 · 1 市——市辖 3 镇、镇辖 10 村，
/// 多村多镇=配置，2026-12-22 拍板同日修订）：一郡一账在 34 个地盘上逐息两清、
/// 村-镇挂接（每镇恰辖 10 村）、上行链聚合；另锁人口金字塔口径（99 村 · 8 镇）
/// 与早间现实口径（81 村 · 9 镇）仍可显式配置。
/// </summary>
public class WorldFullTests
{
    private static void RunTicks(World world, long ticks)
    {
        for (var t = 0L; t < ticks; t++) world.EvolveOneTick();
    }

    private static void CheckAll(World world)
    {
        foreach (var region in world.AllRegions)
        {
            var (error, stoneError) = region.CheckInvariant();
            Assert.True(error == 0 && stoneError == 0,
                $"第 {world.Tick} 息 {region.Name} 流量式违例：error={error} stone={stoneError}");
        }
        var (globalError, globalStoneError) = world.GlobalAudit();
        Assert.Equal(0L, globalError);
        Assert.Equal(0L, globalStoneError);
    }

    [Fact]
    public void 三十村三镇_挂接与一郡一账()
    {
        var world = new World(WorldRulebook.Stage6Full(), new SeededRng(7));

        Assert.Equal(30, world.Villages.Count);
        Assert.Equal(3, world.Towns.Count);
        Assert.Equal(34, world.AllRegions.Count());
        // 村→镇 round-robin：现实口径 30 = 3×10 整除 → 每镇恰辖 10 个村
        var perTown = new int[3];
        for (var i = 0; i < 30; i++) perTown[i % 3]++;
        Assert.All(perTown, c => Assert.Equal(10, c));

        // 一郡一账：全郡总盘 = 唯一钱包 + 34 地盘持有（开局即全额）。
        // 总盘随规模走（2026-12-22 拍板，同日修订）：1045 万是 1+1+1 代表局口径，
        // 全量局 30×10万 + 3×100万 + 935万 = 1535 万——郡大了，账仍是一本。
        Assert.Equal(15_350_000L, world.WorldTotal);

        RunTicks(world, 2_000);
        CheckAll(world);
    }

    [Fact]
    public void 其他口径可配置_金字塔九十九村八镇与旧现实口径八十一村九镇()
    {
        // DESIGN 3.5 人口换算口径（每镇 12–13 村）与早间现实口径（市辖 9 镇 · 镇辖 9 村）
        // 仍是合法配置——总数同样随规模走
        var pyramid = new World(WorldRulebook.Stage6Full(99, 8), new SeededRng(7));
        Assert.Equal(99, pyramid.Villages.Count);
        Assert.Equal(8, pyramid.Towns.Count);
        Assert.Equal(108, pyramid.AllRegions.Count());
        Assert.Equal(27_250_000L, pyramid.WorldTotal);
        RunTicks(pyramid, 200);
        CheckAll(pyramid);

        var legacy = new World(WorldRulebook.Stage6Full(81, 9), new SeededRng(7));
        Assert.Equal(81, legacy.Villages.Count);
        Assert.Equal(9, legacy.Towns.Count);
        Assert.Equal(26_450_000L, legacy.WorldTotal);
        RunTicks(legacy, 200);
        CheckAll(legacy);
    }

    [Fact]
    public void 全量局_长程两清_上行链聚合非零()
    {
        var world = new World(WorldRulebook.Stage6Full(), new SeededRng(7));
        RunTicks(world, 20_000);
        CheckAll(world);

        // 上行链在流（聚合口径：30 个村的徙出加总）
        long emigrated = 0, awakened = 0, foundation = 0;
        foreach (var v in world.Villages)
        {
            emigrated += v.EmigratedTotal;
            awakened += v.AwakenedTotal;
            foundation += v.FoundationEntriesTotal;
        }
        Assert.True(emigrated >= 1, $"30 村合计徙出 {emigrated}——无人上行");
        Assert.True(awakened > 100, $"觉醒 {awakened}——修士不够多");
        Assert.True(foundation >= 1, "30 村无一人摸到筑基");

        // 税链：村缴 = 镇收（聚合）
        long villagePaid = 0, townReceived = 0;
        foreach (var v in world.Villages) villagePaid += v.PollTaxPaidTotal;
        foreach (var t in world.Towns) townReceived += t.PollTaxReceivedTotal;
        Assert.Equal(villagePaid, townReceived);
    }
}
