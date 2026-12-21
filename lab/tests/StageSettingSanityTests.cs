using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Industry;
using QiCycle.Domain.Labor;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 设定合理性守护（v14 技艺/分工 + v15 人口税）：
///   1) 数值表单调、有界、有溢价但不离谱：技艺档位越高产出/门槛/售价越高，加工不增灵，
///      售价能覆盖原料且有上限；分工加成封顶，不因人数无限膨胀；
///   2) 底层雇工只拿活命工钱：矿脉产出的大头归雇主/上层，工钱占产出比例很低；
///   3) 人口税性质测试：任意居民组合下只取 min(每人税额, 随身灵气)，不透支、不碰修为、总额守恒；
///   4) 世界局多种子：上行四道（人、药、石、人口税）两跳皆通；人口税逐区镜像、逐息守恒；
///      税负不伤生产根本（税额远低于居民累计采集所得与跨区出项），且不是象征性空转；
///   5) 开税与免税对照：两局都活、都过审计，税只是一笔转移；
///   6) 人口税事件逐笔合规：纳期固定在 60 息的整数倍，金额介于纳税人数与人数×每头税额之间。
/// </summary>
public class StageSettingSanityTests
{
    private static Cultivator NewCultivator(long id, string name, long qi = 0)
    {
        var c = new Cultivator(new CultivatorId(id), name, new SpiritRoot("凡品灵根", 1.0, 34), 960);
        if (qi > 0) c.Receive(Qi.Of(qi));
        return c;
    }

    private static void AuditAll(World world)
    {
        foreach (var region in new[] { world.Village, world.Town, world.City })
        {
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {world.Tick} 息 {region.Name} 违例：{audit}");
        }
        var (globalError, globalStoneError) = world.GlobalAudit();
        Assert.Equal(0L, globalError);
        Assert.Equal(0L, globalStoneError);
    }

    [Fact]
    public void 规则表比例_技艺档位单调有界_分工加成封顶不膨胀()
    {
        // 技艺三档（炼气回气丹 / 聚灵符）：产出上限、最低投入、售价逐档严格上升
        for (var row = 0; row < 2; row++)
        {
            long prevOutput = -1, prevMin = -1;
            var prevPrice = -1;
            for (var level = 0; level <= SkillRules.MaxLevel; level++)
            {
                var output = SkillRules.CraftOutputQi[row][level];
                var minInput = SkillRules.CraftMinInputQi[row][level];
                var price = SkillRules.CraftStonePrice[row][level];
                Assert.True(output > prevOutput, $"配方 {row} L{level} 产出未递增");
                Assert.True(minInput > prevMin, $"配方 {row} L{level} 最低投入未递增");
                Assert.True(price > prevPrice, $"配方 {row} L{level} 售价未递增");
                Assert.True(output < minInput, $"配方 {row} L{level} 成品不可超过原料（加工守恒不增灵）");

                // 灵石封灵 100/枚：售价折灵必须高于最低投入（有附加值），但不得高于成品灵气 3 倍（不宰客/不套利失控）
                var priceInQi = (long)price * 100;
                Assert.True(priceInQi > minInput, $"配方 {row} L{level} 售价 {priceInQi} 未覆盖最低投入 {minInput}");
                Assert.True(priceInQi >= output && priceInQi <= output * 3,
                    $"配方 {row} L{level} 售价 {priceInQi} 与成品 {output} 比例失衡");
                prevOutput = output;
                prevMin = minInput;
                prevPrice = price;
            }
        }

        // 经验阈值与灵农提速均单调；阈值封顶 60000，提速 L3 为 75%
        for (var i = 1; i < SkillRules.LevelXp.Length; i++)
            Assert.True(SkillRules.LevelXp[i] > SkillRules.LevelXp[i - 1], "技艺经验阈值未递增");
        Assert.Equal(60_000, SkillRules.MaxXp);
        Assert.Equal(0, SkillRules.FarmRateBonusPercent[0]);
        for (var i = 1; i < SkillRules.FarmRateBonusPercent.Length; i++)
            Assert.True(SkillRules.FarmRateBonusPercent[i] > SkillRules.FarmRateBonusPercent[i - 1], "灵农提速未递增");

        // 分工：每人 +8%、封顶 +40%；人数再多也不许无限加成
        var rules = LaborRules.Standard;
        Assert.True(rules.BonusPerMemberPercent > 0 && rules.MaxProfessionBonusPercent > 0);
        Assert.True(rules.MaxProfessionBonusPercent <= 100, "职业加成封顶不应超过 100%");
        for (var n = 0; n <= 20; n++)
        {
            var crew = new LaborCrew();
            for (var i = 0; i < n; i++) crew.Add(LaborProfession.SpiritFarmer);
            var bonus = crew.BonusPercent(LaborProfession.SpiritFarmer);
            Assert.Equal(Math.Min(n * rules.BonusPerMemberPercent, rules.MaxProfessionBonusPercent), bonus);
            Assert.InRange(bonus, 0, rules.MaxProfessionBonusPercent);
        }
        Assert.True(rules.MaxFieldWorkerBonusPercent <= 100, "灵农雇工加成封顶不应超过 100%");
        Assert.True(rules.FieldWorkerBonusLowGradePercent > 0
                    && rules.FieldWorkerBonusLowGradePercent < rules.FieldWorkerBonusMidGradePercent
                    && rules.FieldWorkerBonusMidGradePercent < rules.FieldWorkerBonusHighGradePercent,
            "灵农雇工按品阶 8/12/16% 应递增");
    }

    [Fact]
    public void 雇工工钱与产出比例_大头归雇主_底层只拿活命灵气()
    {
        var vein = new MineVein(MineVeinRules.Mid, Qi.Of(100_000));
        vein.Discover(guardianGrade: 1, guardianStored: Qi.Of(1_500));
        var owner = NewCultivator(1, "矿主", 5_000);
        Assert.True(vein.AttackGuardian(owner));

        var worker = new WorkerCultivator(2, "上品矿工", grade: 2, lifespanTicks: 5_000, WorkerJob.Mine);
        vein.HireWorker(worker);
        var ownerQi0 = owner.Qi.Strands;
        var ownerStones0 = owner.Stones;
        for (var t = 0; t < 100; t++)
        {
            vein.EvolveOneTick();
            vein.WorkOneTick();
            Assert.True(vein.Audit().Passed, $"第 {t} 工账违例：{vein.Audit()}");
        }

        // 100 息：矿脉每 20 息凝一枚 → 5 枚被雇工采出（封灵 500 缕）；上品雇工工钱 1 缕/息 → 100 缕
        var extractedStones = owner.Stones - ownerStones0;
        var extractedValue = (long)extractedStones * MineVeinRules.Mid.SealedQi;
        var wages = worker.WagesPaidTotal.Strands;
        Assert.Equal(5, extractedStones);
        Assert.Equal(500, extractedValue);
        Assert.True(wages > 0, "雇工未得工钱");
        Assert.Equal(wages, ownerQi0 - owner.Qi.Strands);
        // 工钱恰占矿脉产出的 20%（100/500）：大头 80% 归雇主/上层，底层只拿活命灵气
        Assert.True(wages <= 100, $"雇工工钱 {wages} 超出 1 缕/息上限");
        Assert.Equal(extractedValue, wages * 5);
        Assert.True(worker.Qi.Strands > 0);
    }

    [Fact]
    public void 人口税性质_任意居民组合_取min不超额_不透支不碰修为_总额守恒()
    {
        var rng = new Random(20261222);
        long[] headCaps = { -5, 0, 1, 5, 10, 20, 100, 1_000_000 };
        for (var trial = 0; trial < 60; trial++)
        {
            var count = rng.Next(0, 36);
            var residents = new List<Cultivator>();
            var beforeQi = new List<long>();
            var beforeInvested = new List<long>();
            for (var i = 0; i < count; i++)
            {
                var qi = rng.Next(0, 60);
                var invested = rng.Next(0, 250);
                var c = NewCultivator(i + 1, $"民{i}", qi + invested);
                if (invested > 0) c.Refine(Qi.Of(invested));
                Assert.Equal(qi, c.Qi.Strands);
                Assert.Equal(invested, c.Invested.Strands);
                residents.Add(c);
                beforeQi.Add(c.Qi.Strands);
                beforeInvested.Add(c.Invested.Strands);
            }
            var perHead = headCaps[trial % headCaps.Length];
            var lord = NewCultivator(999, "坐镇者");
            long callbackTotal = 0;
            var callbackPayers = 0;

            var outcome = PollTax.Levy(residents, perHead, (payer, paid) =>
            {
                callbackTotal += paid.Strands;
                callbackPayers++;
                Assert.True(paid.Strands > 0);
                Assert.True(paid.Strands <= Math.Max(perHead, 0));
                lord.Receive(paid);
            });

            long expected = 0, expectedPayers = 0;
            for (var i = 0; i < count; i++)
            {
                var take = perHead <= 0 ? 0 : Math.Min(perHead, beforeQi[i]);
                if (take > 0) { expected += take; expectedPayers++; }
                Assert.Equal(beforeQi[i] - take, residents[i].Qi.Strands);
                Assert.Equal(beforeInvested[i], residents[i].Invested.Strands);
                Assert.True(residents[i].Qi.Strands >= 0, "人口税不可透支");
            }
            Assert.Equal(expected, outcome.Amount.Strands);
            Assert.Equal(expectedPayers, outcome.Payers);
            Assert.Equal(callbackTotal, outcome.Amount.Strands);
            Assert.Equal(callbackPayers, outcome.Payers);
            Assert.Equal(outcome.Amount.Strands, lord.Qi.Strands);
            // 总额守恒：征税前后所有持有之和不变
            Assert.Equal(beforeQi.Sum() + beforeInvested.Sum(),
                residents.Sum(x => x.Qi.Strands + x.Invested.Strands) + lord.Qi.Strands);
        }
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    [InlineData(42UL)]
    [InlineData(2026UL)]
    public void 世界局多种子_上行四道两跳皆通_人口税负合理且逐息守恒(ulong seed)
    {
        var world = new World(WorldRulebook.Stage6(), new SeededRng(seed));
        for (var t = 0L; t < 100_000; t++)
        {
            world.EvolveOneTick();
            AuditAll(world);
        }

        var v = world.Village;
        var town = world.Town;
        var city = world.City;

        // 上行四道：人（徙出）、药（商运熟药）、石（商运余石）、税（人口税）——两跳皆通
        Assert.True(v.EmigratedTotal >= 1 && town.ImmigratedTotal >= 1, $"种子 {seed} 村→镇人断流");
        Assert.True(town.EmigratedTotal >= 1 && city.ImmigratedTotal >= 1, $"种子 {seed} 镇→市人断流");
        Assert.True(v.CaravanStrandsOutTotal >= 1 && town.CaravanStrandsInTotal == v.CaravanStrandsOutTotal,
            $"种子 {seed} 村→镇药运断流或两头不平");
        Assert.True(town.CaravanStrandsOutTotal >= 1 && city.CaravanStrandsInTotal == town.CaravanStrandsOutTotal,
            $"种子 {seed} 镇→市药运断流或两头不平");
        Assert.True(v.StoneXferOutTotal >= 1 && town.StoneXferInTotal == v.StoneXferOutTotal,
            $"种子 {seed} 村→镇石运断流或两头不平");
        Assert.True(town.StoneXferOutTotal >= 1 && city.StoneXferInTotal == town.StoneXferOutTotal,
            $"种子 {seed} 镇→市石运断流或两头不平");
        Assert.True(v.PollTaxPaidTotal >= 1 && town.PollTaxPaidTotal >= 1, $"种子 {seed} 人口税断流");
        Assert.Equal(v.PollTaxPaidTotal, town.PollTaxReceivedTotal);
        Assert.Equal(town.PollTaxPaidTotal, city.PollTaxReceivedTotal);

        // 两跳跨区账总额彼此对得上：镇收到多少，正是村付出多少（含人货税总和）
        Assert.Equal(v.XferOutTotal, town.XferInTotal);
        Assert.Equal(town.XferOutTotal, city.XferInTotal);

        // 税负合理：不是空转（人均每期缴纳 ≥ 7/10 每头税额），也不是苛税（≤ 5% 累计采集、≤ 10% 跨区出项）
        var vPayers = v.PollTaxPayersTotal;
        var tPayers = town.PollTaxPayersTotal;
        Assert.True(v.PollTaxLeviesTotal >= 1 && tPayers > 0 && town.PollTaxLeviesTotal >= 1);
        Assert.True(v.PollTaxPayersTotal >= v.PollTaxLeviesTotal, "村每期平均不足一名纳税人");
        Assert.True(town.PollTaxPayersTotal >= town.PollTaxLeviesTotal, "镇每期平均不足一名纳税人");
        Assert.InRange((double)v.PollTaxPaidTotal / vPayers, 7.0, 10.0);
        Assert.InRange((double)town.PollTaxPaidTotal / tPayers, 7.0, 10.0);
        Assert.True(v.PollTaxPaidTotal * 20 <= v.HarvestedStrandsTotal,
            $"种子 {seed} 村人口税 {v.PollTaxPaidTotal} 超过累计采集 {v.HarvestedStrandsTotal} 的 5%");
        Assert.True(town.PollTaxPaidTotal * 20 <= town.HarvestedStrandsTotal,
            $"种子 {seed} 镇人口税 {town.PollTaxPaidTotal} 超过累计采集 {town.HarvestedStrandsTotal} 的 5%");
        Assert.True(v.PollTaxPaidTotal * 10 <= v.XferOutTotal,
            $"种子 {seed} 村人口税占跨区出项过高");
        Assert.True(town.PollTaxPaidTotal * 10 <= town.XferOutTotal,
            $"种子 {seed} 镇人口税占跨区出项过高");

        // 劳动是经济底座：三区居民都真实采集、人口不为零（税没有把哪个区抽空灭绝）
        Assert.True(v.HarvestedStrandsTotal > 0 && town.HarvestedStrandsTotal > 0 && city.HarvestedStrandsTotal > 0);
        Assert.True(v.Cultivators.Count > 0 && town.Cultivators.Count > 0 && city.Cultivators.Count > 0);
        Assert.True(v.AwakenedTotal > 0 && town.AwakenedTotal > 0 && city.AwakenedTotal > 0);
    }

    [Fact]
    public void 世界局_开税与免税对照_两局皆活且税只是一笔转移()
    {
        var baseRules = WorldRulebook.Stage6();
        var offRules = baseRules with
        {
            Hierarchy = baseRules.Hierarchy with { Poll = PollTaxRules.Disabled },
        };
        var taxed = new World(baseRules, new SeededRng(7));
        var untaxed = new World(offRules, new SeededRng(7));

        for (var t = 0L; t < 100_000; t++)
        {
            taxed.EvolveOneTick();
            untaxed.EvolveOneTick();
            AuditAll(taxed);
            AuditAll(untaxed);
        }

        // 免税局：一缕不征，且三条环与跨区链仍活着
        Assert.Equal(0L, untaxed.Village.PollTaxPaidTotal);
        Assert.Equal(0L, untaxed.Town.PollTaxPaidTotal);
        Assert.Equal(0L, untaxed.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, untaxed.City.PollTaxReceivedTotal);
        Assert.True(untaxed.Village.EmigratedTotal >= 1 && untaxed.Town.EmigratedTotal >= 1);
        Assert.True(untaxed.Village.HarvestedStrandsTotal > 0 && untaxed.Town.HarvestedStrandsTotal > 0
                    && untaxed.City.HarvestedStrandsTotal > 0);
        Assert.True(untaxed.Village.Cultivators.Count > 0 && untaxed.Town.Cultivators.Count > 0
                    && untaxed.City.Cultivators.Count > 0);

        // 开税局：两跳都真实收讫、两头镜像；三区仍人丁与产出不绝
        Assert.True(taxed.Village.PollTaxPaidTotal > 0 && taxed.Town.PollTaxPaidTotal > 0);
        Assert.Equal(taxed.Village.PollTaxPaidTotal, taxed.Town.PollTaxReceivedTotal);
        Assert.Equal(taxed.Town.PollTaxPaidTotal, taxed.City.PollTaxReceivedTotal);
        Assert.True(taxed.Village.EmigratedTotal >= 1 && taxed.Town.EmigratedTotal >= 1);
        Assert.True(taxed.Village.HarvestedStrandsTotal > 0 && taxed.Town.HarvestedStrandsTotal > 0
                    && taxed.City.HarvestedStrandsTotal > 0);
        Assert.True(taxed.Village.Cultivators.Count > 0 && taxed.Town.Cultivators.Count > 0
                    && taxed.City.Cultivators.Count > 0);
    }

    [Fact]
    public void 人口税事件逐笔合规_纳期固定在六十息整数倍_金额在人数限额内()
    {
        var world = new World(WorldRulebook.Stage6(), new SeededRng(7));
        var paid = new List<PollTaxPaid>();
        var received = new List<PollTaxReceived>();
        for (var t = 0L; t < 20_000; t++)
        {
            world.EvolveOneTick();
            foreach (var region in new[] { world.Village, world.Town, world.City })
            {
                Assert.True(region.Audit().Passed);
                foreach (var e in region.DequeueEvents())
                    switch (e)
                    {
                        case PollTaxPaid p: paid.Add(p); break;
                        case PollTaxReceived r: received.Add(r); break;
                    }
            }
            var (globalError, globalStoneError) = world.GlobalAudit();
            Assert.Equal(0L, globalError);
            Assert.Equal(0L, globalStoneError);
        }

        Assert.NotEmpty(paid);
        Assert.NotEmpty(received);
        Assert.Equal(paid.Count, received.Count);
        var perHead = PollTaxRules.Standard.PerHeadStrands;
        var every = PollTaxRules.Standard.EveryTicks;
        foreach (var p in paid)
        {
            Assert.Equal(0, p.Tick % every);
            Assert.True(p.Payers >= 1);
            Assert.InRange(p.Amount.Strands, p.Payers, p.Payers * perHead);
            Assert.True(p.PayerRegion == "青禾村" || p.PayerRegion == "临江镇");
            var mirror = received.SingleOrDefault(r => r.Tick == p.Tick
                && r.PayerRegion == p.PayerRegion && r.CollectorRegion == p.CollectorRegion);
            Assert.NotNull(mirror);
            Assert.Equal(p.Amount.Strands, mirror!.Amount.Strands);
            Assert.False(string.IsNullOrEmpty(mirror.LordLedgerName));
        }
        Assert.DoesNotContain(paid, p => p.PayerRegion == "云都");

        // 同一付款区的实收期次刻度全部落在 60 息整数倍，且间隔为 60 的整数倍（纳期不漂移）
        foreach (var group in paid.GroupBy(p => p.PayerRegion))
        {
            var ticks = group.Select(p => p.Tick).OrderBy(x => x).ToArray();
            Assert.Equal(ticks.Length, ticks.Distinct().Count());
            for (var i = 1; i < ticks.Length; i++)
                Assert.True((ticks[i] - ticks[i - 1]) % every == 0, $"{group.Key} 纳期漂移：{ticks[i - 1]} → {ticks[i]}");
        }
        Assert.Equal(world.Village.PollTaxPaidTotal, paid.Where(p => p.PayerRegion == "青禾村").Sum(p => p.Amount.Strands));
        Assert.Equal(world.Town.PollTaxPaidTotal, paid.Where(p => p.PayerRegion == "临江镇").Sum(p => p.Amount.Strands));
    }
}
