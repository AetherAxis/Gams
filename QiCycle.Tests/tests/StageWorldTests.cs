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
/// 阶梯六（区划/迁徙）的单元验收：跨区唯人货可携——徙出修为随身两区各记一笔、
/// 商队只割熟药只收余石、游方完整攀登轮回归乡。三区各自立账，全图恒等式
/// 从实体状态独立重算，逐息为零（跨区两笔互抵，恒等式不动分毫）。
/// </summary>
public class WorldTests
{
    /// <summary>逐息核账（三区 + 全图）——跨区入账后两式仍零，账才两清。</summary>
    private static void RunTicks(World world, long ticks, Action<IReadOnlyList<IDomainEvent>>? onEvents = null)
    {
        for (var t = 0L; t < ticks; t++)
        {
            world.EvolveOneTick();
            foreach (var region in new[] { world.Village, world.Town, world.City })
            {
                var audit = region.Audit();
                Assert.True(audit.Passed, $"第 {world.Tick} 息 {region.Name} 违例：{audit}");
                if (onEvents != null) onEvents(region.DequeueEvents());
            }

            var (globalError, globalStoneError) = world.GlobalAudit();
            Assert.Equal(0L, globalError);
            Assert.Equal(0L, globalStoneError);
        }
    }

    [Fact]
    public void 徙出_修为随身两区各记一笔_村被抽薄而全图恒等()
    {
        // 束装上行：封顶修士销名离册，修为随身——出村入镇各记一笔，数额同一
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        var emigrations = new List<CultivatorEmigrated>();
        var immigrations = new List<CultivatorImmigrated>();

        RunTicks(world, 10_000, events =>
        {
            foreach (var e in events)
                switch (e)
                {
                    case CultivatorEmigrated emig: emigrations.Add(emig); break;
                    case CultivatorImmigrated immig: immigrations.Add(immig); break;
                }
        });

        Assert.True(world.Town.ImmigratedTotal >= 1, $"村→镇徙入 {world.Town.ImmigratedTotal} 人——无人上行");
        Assert.Equal(world.Town.ImmigratedTotal, (long)emigrations.Count(e => e.ToRegion == "临江镇"));
        // 两笔同额（互抵有据）：每一笔徙入都能对上同一位修士的徙出
        Assert.Contains(immigrations, i => emigrations.Any(e => e.Cultivator == i.Cultivator && e.CarriedQi == i.CarriedQi));
        // v17 一郡一账：钱包无墙，村不会被「抽干到浓度 0」（那是墙造的假病）——
        // 「抽薄」的真口径是上行链的流量：跨区出项 > 入项（修为随人走了，差额对得上）
        var village = world.Village;
        Assert.True(village.XferOutTotal > village.XferInTotal,
            $"村跨区进出：出 {village.XferOutTotal} · 入 {village.XferInTotal}——上行链没搬走东西");
        Assert.True(village.XferOutTotal - village.XferInTotal
                    >= (village.EmigratedTotal > 0 ? 1L : 0L) * 1_000,
            "跨区出项对不上徙出者的随身修为量级");
    }

    [Fact]
    public void 商运_平价收购_只割熟药_货上行钱下行()
    {
        // v18 有对价：商队按买方预算平价收购熟药（浅采线之上），整枚灵石付给村里坊市——
        // 货上行、钱下行；村收讫货款（乡下的钱——卖货挣的），镇付讫货款（采购金花在了粮上）
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        var herbCut = false;
        var paidStones = false;

        for (var t = 0L; t < 10_000 && !(herbCut && paidStones); t++)
        {
            world.EvolveOneTick();
            foreach (var region in new[] { world.Village, world.Town, world.City })
                Assert.True(region.Audit().Passed, $"第 {world.Tick} 息 {region.Name} 违例");
            var (globalError, globalStoneError) = world.GlobalAudit();
            Assert.Equal(0L, globalError);
            Assert.Equal(0L, globalStoneError);

            foreach (var e in world.Village.DequeueEvents())
                if (e is CaravanHerbsCollected) herbCut = true;
            foreach (var e in world.Town.DequeueEvents())
                if (e is CaravanStonesPaid) paidStones = true;
        }

        Assert.True(herbCut, "商队没来割过药");
        Assert.True(paidStones, "商队没付过账——无对价的旧通道复活了？");
        // 只割熟药：收药后田间每株仍在浅采线之上（乡下卖药不卖根，植株存续）
        foreach (var herb in world.Village.Herbs)
            Assert.True(herb.Stored.Strands >= world.Village.Rules.Mortals.ShallowLeaveStrands,
                $"收药后株 {herb.Id} 仅存 {herb.Stored}——留青被破");
        // 货与钱两头镜像：村出的药 == 镇入的药；镇付的款 == 村收的款
        var herbs = world.Village.CaravanStrandsOutTotal;
        var paid = world.Village.CaravanStonesInTotal;
        Assert.True(herbs >= 1, "商运到货为零");
        Assert.True(paid >= 1, "村一分钱货款没收到");
        Assert.Equal(herbs, world.Town.CaravanStrandsInTotal);
        Assert.Equal(paid, world.Town.CaravanStonesOutTotal);
        // 平价口径：一枚封灵 100 缕——付讫灵石折缕不得多于买走的药（每趟抹零归买方）
        Assert.True((long)paid * 100 <= herbs, $"货款 {paid} 枚×100 > 药 {herbs} 缕——不是平价");
        Assert.Contains(world.Village.Ledger.Entries, e => e.Op == "商运");
    }

    [Fact]
    public void 游方修士_完整攀登轮回归乡_灵石随身()
    {
        // 村→镇→市→坐化→转世回村：玩家代理每一世都是完整攀登，灵石随身下行
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        var cameHome = false;

        RunTicks(world, 30_000, events =>
        {
            foreach (var e in events)
                if (e is WandererMigrated move && move.ToRegion == "青禾村")
                    cameHome = true;
        });

        var rebirths = world.Village.WandererRebirthsTotal + world.Town.WandererRebirthsTotal
                       + world.City.WandererRebirthsTotal;
        Assert.True(world.WandererJourneySteps >= 3, $"游方跨区 {world.WandererJourneySteps} 步——一轮完整攀登未走完");
        Assert.True(rebirths >= 1, $"游方转世 {rebirths} 次——轮回没转起来");
        Assert.True(cameHome, "转世之魂没归乡");
    }

    [Fact]
    public void 买方坊市未开张_商队不来()
    {
        // 无市可赶：镇上无修士则坊市不开，商队不来村收购（外科口径——只关镇的人口）
        var rules = WorldRulebook.Stage6() with
        {
            Towns = new[] { Rulebook.Town() with
            {
                Mortals = Rulebook.Town().Mortals with { PopCap = 0, PopFloor = 0 },
            } },
        };
        var world = new World(rules, new SeededRng(7));

        RunTicks(world, 3_000);

        Assert.False(world.Town.Market.IsOpen);
        Assert.Equal(0L, world.Town.CaravanStrandsInTotal);
        Assert.Equal(0L, world.Town.CaravanStonesInTotal);
        // v18 连锁（市吃镇的食链）：镇无修士 → 无坐镇者 → 无税可缴；无粮可卖 → 市无粮可买；
        // 市无税石收入 → 无钱可付——市商队来了也是空手。断供是消费者层级自己的死活，
        // 账不受影响（两式逐息为零）
        Assert.Equal(0L, world.City.CaravanStrandsInTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedTotal);
    }

    [Fact]
    public void 跨区走账_两区手工对倒_区账与物数账皆零()
    {
        // 游方跨区的账制直验：不靠涌现——手工把游方从村倒进镇，两区各记一笔后
        // 双方恒等式（含跨区项）与物数账仍零；灵石随身的枚数也两区对得上
        var village = new Region(Rulebook.StageWars(), new SeededRng(7));
        var town = new Region(Rulebook.Town(), new SeededRng(11));
        for (var t = 0L; t < 500; t++)
        {
            village.EvolveOneTick();
            town.EvolveOneTick();
            Assert.True(village.Audit().Passed);
            Assert.True(town.Audit().Passed);
        }

        var wanderer = village.Wanderer;
        Assert.NotNull(wanderer);
        var stonesBefore = wanderer!.Stones;
        var carried = village.DepartWanderer("临江镇");
        town.ReceiveWanderer(wanderer, "青禾村", carried);

        // 两区各跑一息再核账（跨区项入账后混入正常演化，仍须两清）
        village.EvolveOneTick();
        town.EvolveOneTick();
        Assert.True(village.Audit().Passed, "村（徙出后）恒等式被破");
        Assert.True(town.Audit().Passed, "镇（徙入后）恒等式被破");
        Assert.Same(wanderer, town.Wanderer);
        Assert.Null(village.Wanderer);
        Assert.Equal(carried.Strands, village.XferOutTotal);
        Assert.Equal(carried.Strands, town.XferInTotal);
        Assert.Equal(stonesBefore, town.StoneXferInTotal);
        Assert.Contains(village.Ledger.Entries, e => e.Op == "徙出" && e.To == "→临江镇");
        Assert.Contains(town.Ledger.Entries, e => e.Op == "徙入" && e.From == "←青禾村");
    }
}

/// <summary>
/// 阶梯六的模拟级验收——三盘各自立账而全图恒等：上行链在流（人、货、游方轮回）、
/// 三区皆活、全图流量相抵（跨区不动钱包）。村被抽薄是设计位（上行链单向），
/// 故不套单区「钱包收敛」判据——那是新页的诚实口径。
/// v18 起用现实镇型局（10 村 1 镇 1 市）：消费者的存续取决于下辖生产者数量——
/// 1+1+1 抽样局的镇只有 1/10 口粮，养不出金丹（结构性失真）。
/// </summary>
public class Stage6SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 世界局_三区与全图恒等_上行链在流_游方轮回(ulong seed)
    {
        var report = Runner.RunWorld(WorldRulebook.Stage6Full(10, 1), seed, 100_000);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Equal(0L, report.GlobalErrorMax);
        Assert.Equal(0L, report.GlobalStoneErrorMax);
        Assert.Empty(report.Village.InvariantViolations);
        Assert.Empty(report.Town.InvariantViolations);
        Assert.Empty(report.City.InvariantViolations);

        var flows = report.Flows;
        Assert.True(flows.VillageEmigrated >= 1, $"村徙出 {flows.VillageEmigrated}");
        Assert.True(flows.TownEmigrated >= 1 && flows.CityImmigrated >= 1, "镇→市断流");
        Assert.True(flows.HerbsUpToTown >= 1, "商运断流（村→镇药）");
        Assert.True(flows.GrainFedInTowns >= 1 && flows.GrainFedInCity >= 1, "v18 口粮断流（镇/市没吃到粮）");
        Assert.True(flows.WandererSteps >= 3 && flows.WandererRebirths >= 1, "游方轮回未走通");
        // 全图流量相抵（跨区不动钱包——三区净流之和为钱包形态的慢漂移，恒等式逐息为零才是硬保证）
        Assert.True(report.FlowBalanced, $"净流和 {report.NetPerTick:F2} 缕/息超容差");
    }

    [Fact]
    public void 无人之世界局_村民与商队仍上行_账两清()
    {
        // 无游方之局：上行链只剩村民与商队——人照走、货照运（游方轮回豁免）
        var report = Runner.RunWorld(WorldRulebook.Stage6Full(9, 1, withWanderer: false), 7UL, 100_000);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Equal(0L, report.GlobalErrorMax);
        Assert.Empty(report.Village.InvariantViolations);
        Assert.True(report.Flows.VillageEmigrated >= 1, "无人局村徙出为零");
        Assert.True(report.Flows.HerbsUpToTown >= 1, "无人局商运为零");
    }

    [Fact]
    public void 多种子世界局扫局_八局全过()
    {
        var reports = Runner.SweepWorld(WorldRulebook.Stage6Full(10, 1), 8, 100_000);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");
    }
}
