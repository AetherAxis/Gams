using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v18「实物保护费」验收（DESIGN.md 2.13 演进 · 2026-12-22 拍板）：
///   1) 受庇护判定（口径不变）与实物三段组成：先药（浅采留青）、荒年交兽（最肥整头）、
///      后石（市面库存、不足按实缴）——只动村社公产（田/林/坊市库存），
///      <b>不动修为、不动随身灵气</b>（不缴灵气，缴的是灵物）；
///   2) 世界局两跳（村→镇、镇→市）：受庇护者缴实物、上级坊市收讫（税粮入粮仓、
///      税石入库存），两区跨区账互为镜像（缕与枚两本），逐息三区与全图恒等式为零；
///   3) 权力真空（上级无坐镇者）税断——只停在无人坐镇的那一跳，下一跳不征；
///   4) 关闭开关（PollTaxRules.Disabled）下一缕不征一枚不缴。
/// </summary>
public class StagePollTaxTests
{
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
    public void 保护费规则_受庇护判定与实物三段_不动修为不动随身_守恒()
    {
        var rules = PollTaxRules.Standard;
        Assert.True(rules.Enabled);
        Assert.Equal(90, rules.PerHeadStrands);
        Assert.Equal(60, rules.EveryTicks);
        Assert.Equal(3, rules.ProtectedCultivatorCount);
        Assert.Equal(6, rules.FlatStonesPerPeriod);
        Assert.False(PollTaxRules.Disabled.Enabled);

        // 受庇护：无妖兽天然安全；有妖兽则人数过线（≥3）或合力（灵气＋修为）压过最强妖兽
        Assert.True(PollTax.IsSheltered(hasBeasts: false, 0, 0, 0, 3));
        Assert.False(PollTax.IsSheltered(hasBeasts: true, 2, 100, 300, 3)); // 人少力弱：不受庇护，无税基
        Assert.True(PollTax.IsSheltered(hasBeasts: true, 3, 90, 300, 3));   // 三人成村：兽退避
        Assert.True(PollTax.IsSheltered(hasBeasts: true, 1, 300, 300, 3));  // 孤修实力压过妖兽：同样安全
        Assert.False(PollTax.IsSheltered(hasBeasts: true, 2, 299, 300, 3));

        // 实物三段（一征见全）：村庄长出田林与市面后，巨额配额下——药割到浅采线、
        // 兽出至多一头（最肥整头）、石按库存实缴；修为与随身灵气分毫不动
        var village = new Region(Rulebook.StageWars(), new SeededRng(7));
        for (var t = 0L; t < 2_000; t++) village.EvolveOneTick();
        var shallow = village.Rules.Mortals.ShallowLeaveStrands;
        var beastsBefore = village.Beasts.Count;
        var beastsQiBefore = village.Beasts.Sum(b => b.Stored.Strands);
        var herbsBefore = village.Herbs.Sum(h => h.Stored.Strands);
        var stockBefore = village.Market.StoneStock;
        var pocketsBefore = village.Cultivators.Sum(m => m.Qi.Strands + m.Invested.Strands);
        var xferBefore = village.XferOutTotal;
        var stoneXferBefore = village.StoneXferOutTotal;
        var heads = village.Cultivators.Count;
        Assert.True(heads >= 3, "村庄未成村（在册不足 3 人）——税基不存在，前置失败");

        var (goods, stones) = village.PayLevyInKind(1_000_000, 2, 3, "临江镇");

        // 药：割到浅采线（株株留青——税吏不刨根）；兽：至多一头出栏；石：按实缴
        Assert.True(goods.Strands >= 1, "荒年无药无兽——此局实征为零，前置失败");
        foreach (var herb in village.Herbs)
            Assert.True(herb.Stored.Strands <= shallow, $"税后株 {herb.Id} 存 {herb.Stored}——留青被破");
        var beastsTaken = beastsBefore - village.Beasts.Count;
        Assert.InRange(beastsTaken, 0, 1); // 一期至多交一头兽（整头不可拆）
        // 实物总额 = 药段 + 兽段（兽段 = 出栏那头的蕴灵——账上即宰）
        var herbsCut = herbsBefore - village.Herbs.Sum(h => h.Stored.Strands);
        var beastsQi = beastsQiBefore - village.Beasts.Sum(b => b.Stored.Strands);
        Assert.Equal(herbsCut + beastsQi, goods.Strands);
        Assert.Equal(Math.Min(2, stockBefore), stones);
        Assert.Equal(stockBefore - stones, village.Market.StoneStock);

        // 不缴灵气、不动修为：村民随身分毫未动（v15 口袋税口径退役）
        Assert.Equal(pocketsBefore, village.Cultivators.Sum(m => m.Qi.Strands + m.Invested.Strands));

        // 跨区账：药兽入缕账、石入枚账（缕 = 枚 × 封灵 100——两本都记）
        Assert.Equal(xferBefore + goods.Strands + (long)stones * 100, village.XferOutTotal);
        Assert.Equal(stoneXferBefore + stones, village.StoneXferOutTotal);
        Assert.Contains(village.Ledger.Entries, e => e.Op == "保护费" && e.To.StartsWith("→临江镇"));
        var (error, stoneError) = village.CheckInvariant();
        Assert.Equal(0L, error);
        Assert.Equal(0L, stoneError);
    }

    [Fact]
    public void 世界局_实物保护费两跳上行_税粮入坊市_两头镜像且逐息守恒()
    {
        // 现实镇型局（10 村 1 镇 1 市——镇辖 10 村的正典形状）：消费者的存续取决于
        // 下辖生产者数量，1+1+1 抽样局的镇只有 1/10 口粮（结构性失真，不作本测之床）
        var world = new World(WorldRulebook.Stage6Full(10, 1), new SeededRng(7));
        var paidEvents = new List<LevyPaid>();
        var receivedEvents = new List<LevyReceived>();
        var sawVillageLevyOut = false;
        var sawTownLevyIn = false;
        var sawTownLevyOut = false;
        var sawCityLevyIn = false;

        RunTicks(world, 30_000, events =>
        {
            foreach (var e in events)
                switch (e)
                {
                    case LevyPaid paid: paidEvents.Add(paid); break;
                    case LevyReceived recv: receivedEvents.Add(recv); break;
                }
            // 流水是 256 笔滚动窗口：在税笔入窗的当下核对科目与落款
            if (!sawVillageLevyOut)
                sawVillageLevyOut = world.Village.Ledger.Entries.Any(e => e.Op == "保护费" && e.To.StartsWith("→临江镇"));
            if (!sawTownLevyIn)
                sawTownLevyIn = world.Town.Ledger.Entries.Any(e => e.Op == "保护费" && e.From.StartsWith("←青禾村"));
            if (!sawTownLevyOut)
                sawTownLevyOut = world.Town.Ledger.Entries.Any(e => e.Op == "保护费" && e.To.StartsWith("→云都"));
            if (!sawCityLevyIn)
                sawCityLevyIn = world.City.Ledger.Entries.Any(e => e.Op == "保护费" && e.From.StartsWith("←临江镇"));
        });

        // 两跳都真实开征：村→镇、镇→市（消费者层级的镇自粮仓缴税粮——市吃镇）
        // 多村镜像一律聚合诸村（镇收的是 10 个村的税，代表村只是 1/10）
        var villagesPaid = world.Villages.Sum(v => v.PollTaxPaidTotal);
        var villagesPaidStones = world.Villages.Sum(v => v.PollTaxPaidStonesTotal);
        Assert.True(villagesPaid > 0, "村→镇保护费断流");
        Assert.True(world.Town.PollTaxPaidTotal > 0, "镇→市保护费断流");
        Assert.Equal(villagesPaid, world.Town.PollTaxReceivedTotal);
        Assert.Equal(world.Town.PollTaxPaidTotal, world.City.PollTaxReceivedTotal);
        // 灵石两本镜像：村缴 == 镇收；镇缴 == 市收
        Assert.Equal(villagesPaidStones, world.Town.PollTaxReceivedStonesTotal);
        Assert.Equal(world.Town.PollTaxPaidStonesTotal, world.City.PollTaxReceivedStonesTotal);
        Assert.True(world.Village.PollTaxPayersTotal > 0);
        Assert.True(world.Village.PollTaxLeviesTotal > 0 && world.Town.PollTaxLeviesTotal > 0);
        // 税粮真的喂了人（强版吃粮）：镇放粮非零
        Assert.True(world.Town.GrainFedStrandsTotal >= 1, "镇坊市从未放粮——税粮没变成口粮");

        // 事件与累计数对账：每一笔缴出都有同额收讫（缕与枚）
        var villagePaid = paidEvents.Where(e => e.PayerRegion == "青禾村" && e.CollectorRegion == "临江镇").ToList();
        var townPaid = paidEvents.Where(e => e.PayerRegion == "临江镇" && e.CollectorRegion == "云都").ToList();
        Assert.NotEmpty(villagePaid);
        Assert.NotEmpty(townPaid);
        Assert.Equal(world.Village.PollTaxPaidTotal, villagePaid.Sum(e => e.Goods.Strands));
        Assert.Equal(world.Village.PollTaxPaidStonesTotal, villagePaid.Sum(e => e.Stones));
        Assert.Equal(world.Town.PollTaxPaidTotal, townPaid.Sum(e => e.Goods.Strands));
        Assert.Equal(world.Town.PollTaxPaidStonesTotal, townPaid.Sum(e => e.Stones));
        Assert.Equal(villagePaid.Sum(e => e.Goods.Strands),
            receivedEvents.Where(e => e.CollectorRegion == "临江镇" && e.PayerRegion == "青禾村").Sum(e => e.Goods.Strands));
        Assert.Equal(townPaid.Sum(e => e.Goods.Strands),
            receivedEvents.Where(e => e.CollectorRegion == "云都" && e.PayerRegion == "临江镇").Sum(e => e.Goods.Strands));
        foreach (var e in paidEvents)
        {
            Assert.True(e.Heads >= 1);
            Assert.True(e.Goods.Strands >= 0 && e.Stones >= 0);
            Assert.InRange(e.Goods.Strands, 0, e.Heads * PollTaxRules.Standard.PerHeadStrands);
        }

        // 流水科目「保护费」三区皆落笔
        Assert.True(sawVillageLevyOut, "村账未见保护费出项流水");
        Assert.True(sawTownLevyIn, "镇账未见保护费入项流水（村缴）");
        Assert.True(sawTownLevyOut, "镇账未见保护费出项流水（镇缴）");
        Assert.True(sawCityLevyIn, "市账未见保护费入项流水（镇缴）");
    }

    [Fact]
    public void 权力真空_上级无坐镇者则税断_只断那一跳()
    {
        // 市无修士（PopCap=0）：云都无坐镇者 → 镇→市保护费断；村→镇仍有镇坐镇者，照征
        var baseRules = WorldRulebook.Stage6();
        var rules = baseRules with
        {
            City = baseRules.City with
            {
                Mortals = baseRules.City.Mortals with { PopCap = 0, PopFloor = 0 },
            },
        };
        var world = new World(rules, new SeededRng(7));

        RunTicks(world, 30_000);

        Assert.Null(world.City.SeatedLord());
        Assert.True(world.Village.PollTaxPaidTotal > 0, "村→镇税不该被误断");
        Assert.Equal(world.Village.PollTaxPaidTotal, world.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, world.Town.PollTaxPaidTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedTotal);
    }

    [Fact]
    public void 关闭保护费_一缕不征一枚不缴_账仍两清()
    {
        var baseRules = WorldRulebook.Stage6();
        var rules = baseRules with
        {
            Hierarchy = baseRules.Hierarchy with { Poll = PollTaxRules.Disabled },
        };
        var world = new World(rules, new SeededRng(7));

        RunTicks(world, 10_000);

        Assert.Equal(0L, world.Village.PollTaxPaidTotal);
        Assert.Equal(0L, world.Town.PollTaxPaidTotal);
        Assert.Equal(0L, world.Village.PollTaxPaidStonesTotal);
        Assert.Equal(0L, world.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, world.Town.PollTaxReceivedStonesTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedStonesTotal);
        Assert.DoesNotContain(world.Village.Ledger.Entries, e => e.Op == "保护费");
    }
}
