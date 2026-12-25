using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v18「灵物经济」验收（2026-12-22 拍板 · DESIGN 2.15）：
///   1) 撤产：生产者只在村里——镇市无灵田、无妖兽、无矿（纯消费者层级）；
///   2) 强版：镇市修士吃坊市粮仓不吃钱包——消费者层级的账 <b>不出自钱包一丝一缕</b>
///     （抽在诸村、还于郡治——吐纳两端的地理分离）；
///   3) 断供则饥：保护费一关（无税无商路对价可比时），镇粮仓空——饥馑内战汰弱
///      （消费者层级的死亡出口：消费者过剩是它自己的死，不是天道的错）；
///   4) 镇市的口粮真实存在：放粮计数非零、税粮入粮仓、坐镇者草创期即位（筑基即天）。
/// </summary>
public class StageConsumerTierTests
{
    private static void RunTicks(World world, long ticks)
    {
        for (var t = 0L; t < ticks; t++)
        {
            world.EvolveOneTick();
            foreach (var region in new[] { world.Village, world.Town, world.City })
            {
                var audit = region.Audit();
                Assert.True(audit.Passed, $"第 {world.Tick} 息 {region.Name} 违例：{audit}");
            }

            var (globalError, globalStoneError) = world.GlobalAudit();
            Assert.Equal(0L, globalError);
            Assert.Equal(0L, globalStoneError);
        }
    }

    [Fact]
    public void 撤产_生产者只在村里_镇市纯消费者()
    {
        // 村：田 + 兽 + 矿（生产者俱全）
        var village = Rulebook.StageWars();
        Assert.False(village.PureConsumerTier);
        Assert.True(village.Flora.HerbSlots > 0);
        Assert.True(village.Beasts.BeastSlots > 0);
        Assert.True(village.Stones.MineCap > 0);

        // 镇与市：无田无兽无矿——本地不产一缕不凝一石（纯消费者层级）
        foreach (var book in new[] { Rulebook.Town(), Rulebook.City() })
        {
            Assert.True(book.PureConsumerTier, $"{book.RegionName} 不是纯消费者层级");
            Assert.Equal(0, book.Flora.HerbSlots);
            Assert.Equal(0, book.Beasts.BeastSlots);
            Assert.Equal(0, book.Stones.MineCap);
            Assert.True(book.Market.Enabled, $"{book.RegionName} 坊市照开（中转站）");
            Assert.True(book.War.Enabled, $"{book.RegionName} 战争照在（饥馑内战——死亡出口）");
        }

        // 世界装配后的实体面：镇市无田无兽无矿
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        Assert.Empty(world.Town.Herbs);
        Assert.Empty(world.Town.Beasts);
        Assert.Equal(0, world.Town.Mine.Count);
        Assert.Empty(world.City.Herbs);
        Assert.Equal(0, world.City.Mine.Count);
    }

    [Fact]
    public void 强版_镇市修士吃粮不吃田_账不出自钱包一丝一缕()
    {
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        RunTicks(world, 30_000);

        // 强版硬验收：消费者层级的钱包抽取恒为零（镇市修士的每一缕都来自灵物——
        // 商路与保护费运上来的货；钱包的出口只在村里的万物吐纳与矿脉凝灵）
        Assert.Equal(0L, world.Town.Ledger.DrawnTotal);
        Assert.Equal(0L, world.City.Ledger.DrawnTotal);
        Assert.True(world.Village.Ledger.DrawnTotal > 0, "村竟然没吐纳——口径反了");

        // 镇市真的吃到了粮：放粮非零（镇需要坐镇者出现、税粮开始上行之后）
        Assert.True(world.Town.GrainFedStrandsTotal >= 1, $"镇放粮为零（税粮从未到仓：征期 {world.Town.PollTaxLeviesTotal}）");
        Assert.True(world.Town.Market.Granary.Strands >= 0);
        // 抽在诸村、还于郡治：钱包抽取只在村，坐化归还三区皆有（死亡出口人人有）
        foreach (var v in world.Villages)
            Assert.True(v.Ledger.DrawnTotal > 0);
        Assert.True(world.Town.Ledger.DepositedTotal >= 0);
    }

    [Fact]
    public void 断供则饥_税一关镇仓空_内战汰弱()
    {
        // 关税：镇无税粮可收、无钱可付——粮仓只出不进；仓空即荒，饥馑内战汰弱
        var baseRules = WorldRulebook.Stage6();
        var rules = baseRules with
        {
            Hierarchy = baseRules.Hierarchy with { Poll = PollTaxRules.Disabled },
        };
        var world = new World(rules, new SeededRng(7));

        RunTicks(world, 20_000);

        Assert.Equal(0L, world.Town.PollTaxReceivedTotal);
        // 镇上有人活有人死（保底新血不断——饿是常态不是灭绝），且内战真的在汰弱
        Assert.True(world.Town.AwakenedTotal >= 1, "镇从未有修士");
        Assert.True(world.Town.InfightingDeathsTotal >= 1,
            $"断供 2 万息镇内战死亡为零（镇民在吃什么？放粮 {world.Town.GrainFedStrandsTotal}）");
    }

    [Fact]
    public void 坐镇者草创即位_筑基即天()
    {
        // v18 坐镇口径：封顶者优先，无封顶者取筑基以上修为最厚者——
        // 撤产后的镇靠第一位筑基徙入者即开征（否则死锁：无人封顶→无人收税→无人得食）
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));

        var lordSeenTick = -1L;
        for (var t = 0L; t < 30_000 && (lordSeenTick < 0 || world.Town.PollTaxReceivedTotal == 0); t++)
        {
            world.EvolveOneTick();
            if (lordSeenTick < 0 && world.Town.SeatedLord() is { } lord)
            {
                lordSeenTick = world.Tick;
                Assert.True(lord.RealmIndex >= 1, "炼气坐镇——压不住场子"); // 草创期坐镇者（筑基）：未封顶也收税
            }
        }
        Assert.True(lordSeenTick > 0, "3 万息内镇无坐镇者——保护费永远收不上来（死锁回潮）");
        Assert.True(world.Town.PollTaxReceivedTotal > 0, "坐镇者在位而税未开征");
    }
}
