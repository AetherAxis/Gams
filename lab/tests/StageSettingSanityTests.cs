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
/// 设定合理性守护（v14 技艺/分工 + v18 实物保护费）：
///   1) 数值表单调、有界、有溢价但不离谱：技艺档位越高产出/门槛/售价越高，加工不增灵，
///      售价能覆盖原料且有上限；分工加成封顶，不因人数无限膨胀；
///   2) 底层雇工只拿活命工钱：矿脉产出的大头归雇主/上层，工钱占产出比例很低；
///   3) 保护费性质测试：任意配额下只动公产（田/林/库存），不透支、不碰修为不动随身；
///   4) 世界局多种子：上行链（人、药、税粮税石、钱下行）两跳皆通；保护费逐区镜像、逐息守恒；
///      税负不伤生产根本（≤ 累计采集 30%），且不是象征性空转；v18 强版：镇市不出自钱包；
///   5) 开税与免税对照：税是镇的命脉——断税即断粮（免税局镇市放粮为零、饿而不灭）；
///   6) 保护费事件逐笔合规：纳期固定在 60 息的整数倍，金额在人头限额内（兽段整头溢出除外）。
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
    public void 保护费性质_任意配额_只动公产不动修为随身_跨区账平_守恒()
    {
        // v18 铁则：保护费不缴灵气、缴灵物——只动村社公产（田/林/坊市库存），
        // 修为与随身灵气分毫不动；跨区账两本（缕与枚）皆平
        long[] headCaps = { -5, 0, 1, 5, 10, 20, 100, 1_000_000 };
        for (var trial = 0; trial < 24; trial++)
        {
            var village = new Region(Rulebook.StageWars(), new SeededRng((ulong)(trial + 1)));
            for (var t = 0L; t < 1_500; t++) village.EvolveOneTick();
            if (village.Cultivators.Count < 3) continue; // 未成村：无税基，此局不验

            var heads = village.Cultivators.Count;
            var pocketsBefore = village.Cultivators.Sum(m => m.Qi.Strands + m.Invested.Strands);
            var xferOut0 = village.XferOutTotal;
            var stoneXferOut0 = village.StoneXferOutTotal;
            var stockBefore = village.Market.StoneStock;
            var perHead = headCaps[trial % headCaps.Length];
            var flat = trial % 3; // 0..2 枚

            var (goods, stones) = village.PayLevyInKind(perHead, flat, 3, "临江镇");

            // 只动公产：修为与随身灵气分毫不动
            Assert.Equal(pocketsBefore, village.Cultivators.Sum(m => m.Qi.Strands + m.Invested.Strands));
            // 配额上限：药 ≤ 配额（浅采线为顶），兽至多一头（整头溢出 ≤ 3000 缕蕴灵上限）
            var quota = perHead <= 0 ? 0 : perHead * heads;
            Assert.True(goods.Strands >= 0);
            Assert.True(goods.Strands <= quota + 3_000,
                $"种子 {trial} 实征 {goods.Strands} 超过配额 {quota}＋一头兽上限");
            if (quota == 0) Assert.Equal(0, goods.Strands);
            // 石：不足按实缴、不透支库存
            Assert.Equal(Math.Min(flat, stockBefore), stones);
            Assert.Equal(stockBefore - stones, village.Market.StoneStock);
            Assert.True(village.Market.StoneStock >= 0, "保护费不可透支坊市库存");
            // 跨区账两本：缕账含枚数折缕，枚账单记
            Assert.Equal(xferOut0 + goods.Strands + (long)stones * 100, village.XferOutTotal);
            Assert.Equal(stoneXferOut0 + stones, village.StoneXferOutTotal);
            var (error, stoneError) = village.CheckInvariant();
            Assert.Equal(0L, error);
            Assert.Equal(0L, stoneError);
        }
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    [InlineData(42UL)]
    [InlineData(2026UL)]
    public void 世界局多种子_上行链两跳皆通_税负合理且逐息守恒(ulong seed)
    {
        // 现实镇型局（10 村 1 镇 1 市）：镇辖 10 村的正典形状——消费者的存续取决于下辖生产者数
        var world = new World(WorldRulebook.Stage6Full(10, 1), new SeededRng(seed));
        for (var t = 0L; t < 100_000; t++)
        {
            world.EvolveOneTick();
            AuditAll(world);
        }

        var v = world.Village;
        var town = world.Town;
        var city = world.City;
        var villagesCaravanOut = world.Villages.Sum(x => x.CaravanStrandsOutTotal);
        var villagesCaravanStonesIn = world.Villages.Sum(x => x.CaravanStonesInTotal);
        var villagesPaid = world.Villages.Sum(x => x.PollTaxPaidTotal);
        var villagesPaidStones = world.Villages.Sum(x => x.PollTaxPaidStonesTotal);

        // 上行链（v18 灵物经济）：人（两跳徙出）、药（商队平价收购·村→镇）、
        // 税粮与税石（保护费·两跳）、钱下行（商队货款入村）——两跳皆通
        // 多村镜像一律聚合诸村（镇收的是 10 个村的，代表村只是 1/10）
        Assert.True(v.EmigratedTotal >= 1 && town.ImmigratedTotal >= 1, $"种子 {seed} 村→镇人断流");
        Assert.True(town.EmigratedTotal >= 1 && city.ImmigratedTotal >= 1, $"种子 {seed} 镇→市人断流");
        Assert.True(villagesCaravanOut >= 1 && town.CaravanStrandsInTotal == villagesCaravanOut,
            $"种子 {seed} 村→镇药运断流或两头不平");
        Assert.True(villagesPaid >= 1 && town.PollTaxPaidTotal >= 1, $"种子 {seed} 保护费断流");
        Assert.Equal(villagesPaid, town.PollTaxReceivedTotal);
        Assert.Equal(town.PollTaxPaidTotal, city.PollTaxReceivedTotal);
        Assert.Equal(villagesPaidStones, town.PollTaxReceivedStonesTotal);
        Assert.Equal(town.PollTaxPaidStonesTotal, city.PollTaxReceivedStonesTotal);
        // 商队有对价：镇真的付过钱、村真的收到过钱
        Assert.True(town.CaravanStonesOutTotal >= 1, $"种子 {seed} 商队没付过货款");
        Assert.Equal(town.CaravanStonesOutTotal, villagesCaravanStonesIn);
        // v18 强版：镇市的账不出自钱包一丝一缕（抽在诸村）
        Assert.Equal(0L, town.Ledger.DrawnTotal);
        Assert.Equal(0L, city.Ledger.DrawnTotal);
        Assert.True(v.Ledger.DrawnTotal > 0);

        // 税负合理：村税 ≤ 人头×每头×期数＋兽溢出、不苛（≤ 累计采集 30%）；
        // 镇缴税粮 ≤ 吃进来的（税粮缴出不得多于税粮加商运的入项）
        Assert.True(villagesPaid <= world.Villages.Sum(x => x.PollTaxPayersTotal) * PollTaxRules.Standard.PerHeadStrands
                    + world.Villages.Sum(x => x.PollTaxLeviesTotal) * 3_000,
            $"种子 {seed} 村保护费超出人头×配额＋兽溢出");
        Assert.True(v.PollTaxPaidTotal * 3 <= v.HarvestedStrandsTotal + v.CaravanStrandsOutTotal + 1,
            $"种子 {seed} 村保护费 {v.PollTaxPaidTotal} 超过累计采集 {v.HarvestedStrandsTotal} 的 30%");
        Assert.True(town.PollTaxPaidTotal <= town.PollTaxReceivedTotal + town.CaravanStrandsInTotal,
            $"种子 {seed} 镇缴出税粮 {town.PollTaxPaidTotal} 多于吃进来的（税粮入 {town.PollTaxReceivedTotal} + 商运 {town.CaravanStrandsInTotal}）");

        // 经济底座（v18 口径）：村劳动（采集）、镇市吃粮（放粮）——三区人口不为零
        Assert.True(v.HarvestedStrandsTotal > 0);
        Assert.True(town.GrainFedStrandsTotal > 0 && city.GrainFedStrandsTotal > 0,
            $"种子 {seed} 镇/市放粮为零（消费者层级没吃到饭）");
        Assert.True(v.Cultivators.Count > 0 && town.Cultivators.Count > 0 && city.Cultivators.Count > 0);
        Assert.True(v.AwakenedTotal > 0 && town.AwakenedTotal > 0 && city.AwakenedTotal > 0);
    }

    [Fact]
    public void 世界局_开税与免税对照_税是镇的命脉_断税即断粮()
    {
        // 现实镇型局（10 村 1 镇 1 市）上的 A/B：税开则镇市活，税关则镇市断粮
        var baseRules = WorldRulebook.Stage6Full(10, 1);
        var offRules = baseRules with
        {
            Hierarchy = baseRules.Hierarchy with { Poll = PollTaxRules.Disabled },
        };
        var taxed = new World(baseRules, new SeededRng(7));
        var untaxed = new World(offRules, new SeededRng(7));

        for (var t = 0L; t < 60_000; t++)
        {
            taxed.EvolveOneTick();
            untaxed.EvolveOneTick();
            AuditAll(taxed);
            AuditAll(untaxed);
        }

        // 免税局：一缕不征一枚不缴；村照常劳动、村人照走（生产者自给自足）——但镇市断粮
        // （税是消费者层级的命脉：镇无税石则商队无预算〔商运入 0〕、无税粮则粮仓空
        // 〔放粮 0〕——镇养不出金丹，镇→市上行也断；保底新血仍醒〔饿而不灭〕）
        Assert.Equal(0L, untaxed.Village.PollTaxPaidTotal);
        Assert.Equal(0L, untaxed.Town.PollTaxPaidTotal);
        Assert.Equal(0L, untaxed.Town.PollTaxReceivedTotal);
        Assert.Equal(0L, untaxed.City.PollTaxReceivedTotal);
        Assert.True(untaxed.Village.EmigratedTotal >= 1, "免税局村徙出为零——生产者上行不该被税闸卡住");
        Assert.Equal(0L, untaxed.Town.EmigratedTotal); // 断税 → 镇无食养不出金丹 → 无人登顶上行
        Assert.Equal(0L, untaxed.Town.CaravanStrandsInTotal); // 无税石则商队预算为零（一趟白跑都不发车）
        Assert.True(untaxed.Village.HarvestedStrandsTotal > 0);
        Assert.Equal(0L, untaxed.Town.GrainFedStrandsTotal);
        Assert.Equal(0L, untaxed.City.GrainFedStrandsTotal);
        Assert.True(untaxed.Village.Cultivators.Count > 0 && untaxed.Town.Cultivators.Count > 0
                    && untaxed.City.Cultivators.Count > 0);

        // 开税局：两跳都真实收讫、两头镜像（多村聚合——镇收的是 10 个村的税）；
        // 镇市吃到粮（税粮变口粮），三区人丁不绝
        Assert.True(taxed.Village.PollTaxPaidTotal > 0 && taxed.Town.PollTaxPaidTotal > 0);
        Assert.Equal(taxed.Villages.Sum(x => x.PollTaxPaidTotal), taxed.Town.PollTaxReceivedTotal);
        Assert.Equal(taxed.Town.PollTaxPaidTotal, taxed.City.PollTaxReceivedTotal);
        Assert.True(taxed.Village.EmigratedTotal >= 1 && taxed.Town.EmigratedTotal >= 1);
        Assert.True(taxed.Town.GrainFedStrandsTotal > 0 && taxed.City.GrainFedStrandsTotal > 0);
        Assert.True(taxed.Village.Cultivators.Count > 0 && taxed.Town.Cultivators.Count > 0
                    && taxed.City.Cultivators.Count > 0);
    }

    [Fact]
    public void 保护费事件逐笔合规_纳期固定在六十息整数倍_金额在人头限额内()
    {
        var world = new World(WorldRulebook.Stage6Full(10, 1), new SeededRng(7));
        var paid = new List<LevyPaid>();
        var received = new List<LevyReceived>();
        for (var t = 0L; t < 30_000; t++)
        {
            world.EvolveOneTick();
            foreach (var region in new[] { world.Village, world.Town, world.City })
            {
                Assert.True(region.Audit().Passed);
                foreach (var e in region.DequeueEvents())
                    switch (e)
                    {
                        case LevyPaid p: paid.Add(p); break;
                        case LevyReceived r: received.Add(r); break;
                    }
            }
            var (globalError, globalStoneError) = world.GlobalAudit();
            Assert.Equal(0L, globalError);
            Assert.Equal(0L, globalStoneError);
        }

        Assert.NotEmpty(paid);
        Assert.NotEmpty(received);
        // 镜像只对同源事件：镇收的是 10 个村的税，本测只采代表三区的事件——
        // 收讫里来自受跟踪付款区（青禾村、临江镇）的笔数与缴出一一对应
        var receivedTracked = received.Where(r => r.PayerRegion is "青禾村" or "临江镇").ToList();
        Assert.Equal(paid.Count, receivedTracked.Count);
        var perHead = PollTaxRules.Standard.PerHeadStrands;
        var flat = PollTaxRules.Standard.FlatStonesPerPeriod;
        var every = PollTaxRules.Standard.EveryTicks;
        foreach (var p in paid)
        {
            Assert.Equal(0, p.Tick % every);
            Assert.True(p.Heads >= 1);
            Assert.InRange(p.Goods.Strands, 0, p.Heads * perHead + 3_000); // 兽段整头溢出
            Assert.InRange(p.Stones, 0, flat);
            Assert.True(p.PayerRegion == "青禾村" || p.PayerRegion == "临江镇");
            var mirror = received.SingleOrDefault(r => r.Tick == p.Tick
                && r.PayerRegion == p.PayerRegion && r.CollectorRegion == p.CollectorRegion);
            Assert.NotNull(mirror);
            Assert.Equal(p.Goods.Strands, mirror!.Goods.Strands);
            Assert.Equal(p.Stones, mirror.Stones);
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
        Assert.Equal(world.Village.PollTaxPaidTotal, paid.Where(p => p.PayerRegion == "青禾村").Sum(p => p.Goods.Strands));
        Assert.Equal(world.Town.PollTaxPaidTotal, paid.Where(p => p.PayerRegion == "临江镇").Sum(p => p.Goods.Strands));
        Assert.Equal(world.Village.PollTaxPaidStonesTotal, paid.Where(p => p.PayerRegion == "青禾村").Sum(p => p.Stones));
        Assert.Equal(world.Town.PollTaxPaidStonesTotal, paid.Where(p => p.PayerRegion == "临江镇").Sum(p => p.Stones));
    }
}
