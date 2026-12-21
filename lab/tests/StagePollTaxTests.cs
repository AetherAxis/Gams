using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v15「人口税」验收（DESIGN.md 2.13）：
///   1) 受庇护判定（数人成村 / 合力压兽）与按人头征收规则：只取随身灵气、不动已炼修为，
///      不足按实有缴、零缕不缴——税只是一笔转移，总持有守恒；
///   2) 世界局两跳（村→镇、镇→市）：受庇护居民纳税、上级坐镇者收讫，两区跨区账互为镜像，
///      逐息三区与全图恒等式为零；
///   3) 权力真空（上级无坐镇者）税断——只停在无人坐镇的那一跳，下一跳不征；
///   4) 关闭开关（PollTaxRules.Disabled）下一缕不征。
/// </summary>
public class StagePollTaxTests
{
    private static Cultivator NewCultivator(long id, string name, long qi, long invested = 0)
    {
        var c = new Cultivator(new CultivatorId(id), name, new SpiritRoot("凡品灵根", 1.0, 34), 960);
        if (qi + invested > 0) c.Receive(Qi.Of(qi + invested));
        if (invested > 0) c.Refine(Qi.Of(invested));
        return c;
    }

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
    public void 人口税规则_受庇护判定_按人头取随身灵气_不动修为_守恒()
    {
        var rules = PollTaxRules.Standard;
        Assert.True(rules.Enabled);
        Assert.Equal(10, rules.PerHeadStrands);
        Assert.Equal(60, rules.EveryTicks);
        Assert.Equal(3, rules.ProtectedCultivatorCount);
        Assert.False(PollTaxRules.Disabled.Enabled);

        // 受庇护：无妖兽天然安全；有妖兽则人数过线（≥3）或合力（灵气＋修为）压过最强妖兽
        Assert.True(PollTax.IsSheltered(hasBeasts: false, 0, 0, 0, 3));
        Assert.False(PollTax.IsSheltered(hasBeasts: true, 2, 100, 300, 3)); // 人少力弱：不受庇护，无税基
        Assert.True(PollTax.IsSheltered(hasBeasts: true, 3, 90, 300, 3));   // 三人成村：兽退避
        Assert.True(PollTax.IsSheltered(hasBeasts: true, 1, 300, 300, 3));  // 孤修实力压过妖兽：同样安全
        Assert.False(PollTax.IsSheltered(hasBeasts: true, 2, 299, 300, 3));

        // 按人头征收：甲有 25 随身 + 10 修为 → 缴 10；乙只有 3 → 缴 3；丙 0 → 不缴
        var a = NewCultivator(1, "甲", qi: 25, invested: 10);
        var b = NewCultivator(2, "乙", qi: 3);
        var c = NewCultivator(3, "丙", qi: 0);
        var lord = NewCultivator(99, "坐镇者", qi: 0);
        var residents = new[] { a, b, c };
        var before = residents.Sum(x => x.Qi.Strands + x.Invested.Strands);

        var outcome = PollTax.Levy(residents, 10, (payer, paid) => lord.Receive(paid));

        Assert.Equal(13, outcome.Amount.Strands);
        Assert.Equal(2, outcome.Payers);
        Assert.Equal(15, a.Qi.Strands);
        Assert.Equal(10, a.Invested.Strands); // 已炼修为分毫未动
        Assert.Equal(0, b.Qi.Strands);
        Assert.Equal(0, c.Qi.Strands);
        Assert.Equal(13, lord.Qi.Strands);
        // 守恒：居民持有 + 坐镇者所得 == 缴税前总额
        Assert.Equal(before, residents.Sum(x => x.Qi.Strands + x.Invested.Strands) + lord.Qi.Strands);

        // 每人税额为负/零：一缕不征；零缕居民再多也不强扣（不透支、不碰修为）
        var noop = PollTax.Levy(new[] { c }, 0);
        Assert.Equal(0, noop.Amount.Strands);
        Assert.Equal(0, noop.Payers);
        var broke = NewCultivator(4, "丁", qi: 0, invested: 50);
        var brokeOutcome = PollTax.Levy(new[] { broke }, 10);
        Assert.Equal(0, brokeOutcome.Amount.Strands);
        Assert.Equal(0, brokeOutcome.Payers);
        Assert.Equal(50, broke.Invested.Strands);
    }

    [Fact]
    public void 世界局_人口税两跳上行_受庇护者缴_坐镇者收_两头镜像且逐息守恒()
    {
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        var paidEvents = new List<PollTaxPaid>();
        var receivedEvents = new List<PollTaxReceived>();
        var sawVillageTaxOut = false;
        var sawTownTaxIn = false;
        var sawTownTaxOut = false;
        var sawCityTaxIn = false;

        RunTicks(world, 20_000, events =>
        {
            foreach (var e in events)
                switch (e)
                {
                    case PollTaxPaid paid: paidEvents.Add(paid); break;
                    case PollTaxReceived recv: receivedEvents.Add(recv); break;
                }
            // 流水是 256 笔滚动窗口：在税笔入窗的当下核对科目与落款
            if (!sawVillageTaxOut)
                sawVillageTaxOut = world.Village.Ledger.Entries.Any(e => e.Op == "人口税" && e.To.StartsWith("→临江镇"));
            if (!sawTownTaxIn)
                sawTownTaxIn = world.Town.Ledger.Entries.Any(e => e.Op == "人口税" && e.From.StartsWith("←青禾村"));
            if (!sawTownTaxOut)
                sawTownTaxOut = world.Town.Ledger.Entries.Any(e => e.Op == "人口税" && e.To.StartsWith("→云都"));
            if (!sawCityTaxIn)
                sawCityTaxIn = world.City.Ledger.Entries.Any(e => e.Op == "人口税" && e.From.StartsWith("←临江镇"));
        });

        // 两跳都真实开征：村→镇、镇→市
        Assert.True(world.Village.PollTaxPaidTotal > 0, "村→镇人口税断流");
        Assert.True(world.Town.PollTaxPaidTotal > 0, "镇→市人口税断流");
        Assert.Equal(world.Village.PollTaxPaidTotal, world.Town.PollTaxReceivedTotal);
        Assert.Equal(world.Town.PollTaxPaidTotal, world.City.PollTaxReceivedTotal);
        Assert.True(world.Village.PollTaxPayersTotal > 0);
        Assert.True(world.Town.PollTaxPayersTotal > 0);
        Assert.True(world.Village.PollTaxLeviesTotal > 0 && world.Town.PollTaxLeviesTotal > 0);

        // 事件与累计数对账：每一笔缴出都有同额收讫，金额 == 人数×每头税额（或实有不足）
        var villagePaid = paidEvents.Where(e => e.PayerRegion == "青禾村" && e.CollectorRegion == "临江镇").ToList();
        var townPaid = paidEvents.Where(e => e.PayerRegion == "临江镇" && e.CollectorRegion == "云都").ToList();
        Assert.NotEmpty(villagePaid);
        Assert.NotEmpty(townPaid);
        Assert.Equal(world.Village.PollTaxPaidTotal, villagePaid.Sum(e => e.Amount.Strands));
        Assert.Equal(world.Town.PollTaxPaidTotal, townPaid.Sum(e => e.Amount.Strands));
        Assert.Equal(villagePaid.Sum(e => e.Amount.Strands), receivedEvents.Where(e => e.CollectorRegion == "临江镇").Sum(e => e.Amount.Strands));
        Assert.Equal(townPaid.Sum(e => e.Amount.Strands), receivedEvents.Where(e => e.CollectorRegion == "云都").Sum(e => e.Amount.Strands));
        foreach (var e in paidEvents)
        {
            Assert.True(e.Payers >= 1);
            Assert.InRange(e.Amount.Strands, 1, e.Payers * PollTaxRules.Standard.PerHeadStrands);
        }
        foreach (var e in receivedEvents)
            Assert.False(string.IsNullOrEmpty(e.LordLedgerName));

        // 流水科目「人口税」三区皆落笔
        Assert.True(sawVillageTaxOut, "村账未见人口税出项流水");
        Assert.True(sawTownTaxIn, "镇账未见人口税入项流水（村缴）");
        Assert.True(sawTownTaxOut, "镇账未见人口税出项流水（镇缴）");
        Assert.True(sawCityTaxIn, "市账未见人口税入项流水（镇缴）");
    }

    [Fact]
    public void 权力真空_上级无坐镇者则税断_只断那一跳()
    {
        // 市无修士（PopCap=0）：云都无坐镇者 → 镇→市人口税断；村→镇仍有镇坐镇者，照征
        var baseRules = WorldRulebook.Stage6();
        var rules = baseRules with
        {
            City = baseRules.City with
            {
                Mortals = baseRules.City.Mortals with { PopCap = 0, PopFloor = 0 },
            },
        };
        var world = new World(rules, new SeededRng(7));

        RunTicks(world, 20_000);

        Assert.Null(world.City.SeatedLord());
        Assert.True(world.Village.PollTaxPaidTotal > 0, "村→镇税不该被误断");
        Assert.Equal(world.Village.PollTaxPaidTotal, world.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, world.Town.PollTaxPaidTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedTotal);
    }

    [Fact]
    public void 关闭人口税_一缕不征_账仍两清()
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
        Assert.Equal(0L, world.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, world.City.PollTaxReceivedTotal);
        Assert.DoesNotContain(world.Village.Ledger.Entries, e => e.Op == "人口税");
    }
}
