using QiCycle.Domain.Commerce;
using QiCycle.Domain.Common;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Industry;
using QiCycle.Domain.Knowledge;
using QiCycle.Domain.Labor;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Mountains;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v14「技艺与分工」验收（DESIGN.md 2.12）：
///   1) 技艺三阶：灵农/炼丹/画符经验是知识，不入灵气账；阈值 0/5000/20000/60000，三技独立；
///   2) 灵农技艺与群体加成：药圃只提速不逾品阶上限，环境钱包不足时仍被钳制，恒等式逐息为零；
///   3) 群体低阶修士职业加成：灵农/矿工/猎户各 +8%/人、封顶 +40%；灵农雇工按品阶 8/12/16%、封顶 +64%；
///      只改速度不改上限（野采降权后槽位与速率同步验证）；
///   4) 丹符技艺档位：L0–L3 成品上限/最低投入/售价逐档提升，加工守恒（成品+余料==原料），
///      售货灵石只自坊市库存换手（枚数守恒），实践获得与成品等量的技艺经验。
/// </summary>
public class StageSkillTests
{
    private static Cultivator NewCultivator(long id, string name)
        => new(new CultivatorId(id), name, new SpiritRoot("凡品灵根", 1.0, 34), 960);

    [Fact]
    public void 技艺经验是知识_阈值与封顶_三技独立()
    {
        var skills = new SkillSet();
        Assert.Equal(0, skills.Level(SkillKind.SpiritFarming));
        Assert.Equal(0, skills.Level(SkillKind.Alchemy));
        Assert.Equal(0, skills.Level(SkillKind.Talisman));
        Assert.Equal(0, skills.AddXp(SkillKind.SpiritFarming, -100));
        Assert.Equal(0, skills.Xp(SkillKind.SpiritFarming));

        // 差 1 点不升级；跨过 5000 升 1 级；20000 升 2 级；60000 升 3 级并封顶
        Assert.Equal(0, skills.AddXp(SkillKind.SpiritFarming, 4_999));
        Assert.Equal(0, skills.Level(SkillKind.SpiritFarming));
        Assert.Equal(1, skills.AddXp(SkillKind.SpiritFarming, 1));
        Assert.Equal(1, skills.Level(SkillKind.SpiritFarming));
        Assert.Equal(1, skills.AddXp(SkillKind.SpiritFarming, 15_000));
        Assert.Equal(2, skills.Level(SkillKind.SpiritFarming));
        Assert.Equal(1, skills.AddXp(SkillKind.SpiritFarming, 40_000));
        Assert.Equal(3, skills.Level(SkillKind.SpiritFarming));
        Assert.Equal(60_000, skills.Xp(SkillKind.SpiritFarming));
        Assert.Equal(0, skills.AddXp(SkillKind.SpiritFarming, 10_000)); // 宗师封顶
        Assert.Equal(60_000, skills.Xp(SkillKind.SpiritFarming));

        // 三技独立：灵农升级不带动炼丹/画符
        Assert.Equal(0, skills.Level(SkillKind.Alchemy));
        Assert.Equal(0, skills.Level(SkillKind.Talisman));
        Assert.Equal(1, skills.AddXp(SkillKind.Alchemy, 5_000));
        Assert.Equal(0, skills.Level(SkillKind.Talisman));
        Assert.Equal(1, skills.Level(SkillKind.Alchemy));
        Assert.Equal(2, skills.AddXp(SkillKind.Talisman, 20_000)); // 0→2：跨过 5000 与 20000 两档
        Assert.Equal(2, skills.Level(SkillKind.Talisman));
        Assert.Equal(1, skills.Level(SkillKind.Alchemy));

        // 规则表核对：灵农加成与炼制档位
        Assert.Equal(new[] { 0, 25, 50, 75 }, SkillRules.FarmRateBonusPercent);
        Assert.Equal(new long[] { 0, 5_000, 20_000, 60_000 }, SkillRules.LevelXp);
        var pill = RecipeCatalog.QiPill;
        Assert.Equal(new CraftTier(400, 500, 8), SkillRules.TierFor(pill, 0));
        Assert.Equal(new CraftTier(1_000, 1_100, 20), SkillRules.TierFor(pill, 3));
        var talisman = RecipeCatalog.SpiritTalisman;
        Assert.Equal(new CraftTier(900, 1_000, 18), SkillRules.TierFor(talisman, 0));
        Assert.Equal(new CraftTier(2_000, 2_200, 40), SkillRules.TierFor(talisman, 3));
    }

    [Fact]
    public void 灵农技艺_药圃只提速不越上限_环境钳制守恒()
    {
        // 同池 40 息：L0 每株 12×40=480，整片 9×480=4320；L3 +75% 每株 21×40=840，整片 7560
        var plain = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        var master = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        for (var t = 0; t < 40; t++)
        {
            plain.EvolveOneTick();
            master.EvolveOneTick(farmLevel: 3);
            Assert.True(plain.Audit().Passed);
            Assert.True(master.Audit().Passed);
        }
        Assert.Equal(9 * 480, plain.TotalStored.Strands);
        Assert.Equal(9 * 840, master.TotalStored.Strands);
        Assert.Equal(9 * 480, plain.Ledger.DrawnTotal);
        Assert.Equal(9 * 840, master.Ledger.DrawnTotal);

        // 再跑够长：二者都止步于品阶上限（9×1000=9000）——提速不增量
        for (var t = 0; t < 200; t++)
        {
            plain.EvolveOneTick(farmLevel: 3);
            master.EvolveOneTick(farmLevel: 3);
            Assert.True(master.Audit().Passed);
        }
        Assert.Equal(9_000, master.TotalStored.Strands);
        Assert.Equal(9_000, plain.TotalStored.Strands);
        Assert.Equal(9_000, master.Ledger.DrawnTotal);

        // 环境钱包只有 3000：再高的灵农也只能吸到 3000，钱包归零、账平
        var poor = new HerbGarden(GardenRules.Standard, Qi.Of(3_000));
        for (var t = 0; t < 200; t++)
        {
            poor.EvolveOneTick(farmLevel: 3);
            Assert.True(poor.Audit().Passed, $"第 {poor.Tick} 息账违例：{poor.Audit()}");
        }
        Assert.Equal(3_000, poor.TotalStored.Strands);
        Assert.Equal(3_000, poor.Ledger.DrawnTotal);
        Assert.Equal(0, poor.WalletBalance.Strands);
        Assert.Equal(3_000, poor.HarvestPatch().Strands);
        Assert.True(poor.Audit().Passed);
    }

    [Fact]
    public void 群体低阶修士_职业加成封顶_灵农雇工与技艺相加只提速_守恒()
    {
        // 职业加成：1 人 8%，封顶 40%；灵农/矿工/猎户各自独立
        var crew = new LaborCrew();
        Assert.Equal(0, crew.BonusPercent(LaborProfession.SpiritFarmer));
        for (var i = 0; i < 3; i++) crew.Add(LaborProfession.SpiritFarmer);
        Assert.Equal(24, crew.BonusPercent(LaborProfession.SpiritFarmer));
        Assert.Equal(0, crew.BonusPercent(LaborProfession.Miner));
        for (var i = 0; i < 10; i++) crew.Add(LaborProfession.SpiritFarmer);
        Assert.Equal(40, crew.BonusPercent(LaborProfession.SpiritFarmer)); // 13×8=104 封顶 40
        crew.Add(LaborProfession.Miner);
        crew.Add(LaborProfession.Hunter);
        Assert.Equal(8, crew.BonusPercent(LaborProfession.Miner));
        Assert.Equal(8, crew.BonusPercent(LaborProfession.Hunter));
        Assert.True(crew.Remove(LaborProfession.Hunter));
        Assert.Equal(0, crew.BonusPercent(LaborProfession.Hunter));
        Assert.False(crew.Remove(LaborProfession.Hunter));

        // 灵农雇工：下/中/上品各 8/12/16%，总计封顶 64%；非 Field 岗不计
        var workers = new[]
        {
            new WorkerCultivator(1, "灵农下", 0, 240, WorkerJob.Field),
            new WorkerCultivator(2, "灵农中", 1, 240, WorkerJob.Field),
            new WorkerCultivator(3, "灵农上", 2, 240, WorkerJob.Field),
            new WorkerCultivator(4, "矿工", 2, 240, WorkerJob.Mine),
        };
        Assert.Equal(8 + 12 + 16, crew.FieldWorkerBonusPercent(workers));
        var manyField = new[]
        {
            new WorkerCultivator(11, "灵农甲", 2, 240, WorkerJob.Field),
            new WorkerCultivator(12, "灵农乙", 2, 240, WorkerJob.Field),
            new WorkerCultivator(13, "灵农丙", 2, 240, WorkerJob.Field),
            new WorkerCultivator(14, "灵农丁", 2, 240, WorkerJob.Field),
        };
        Assert.Equal(64, crew.FieldWorkerBonusPercent(manyField)); // 4×16=64 封顶
        manyField[0].Die(new QiCycle.Domain.Wallet.GenesisWallet(Qi.Of(1_000)),
            new QiCycle.Domain.Accounting.Ledger());
        Assert.Equal(48, crew.FieldWorkerBonusPercent(manyField)); // 死者不再出力

        // 技艺 L1(+25%) + 灵农雇工加成(+16%) = +41%：40 息每株 floor(12×1.41×40)=676，整片 6084
        var garden = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        for (var t = 0; t < 40; t++)
        {
            garden.EvolveOneTick(farmLevel: 1, laborBonusPercent: 16);
            Assert.True(garden.Audit().Passed);
        }
        Assert.Equal(9 * 676, garden.TotalStored.Strands);
        var envLeft = garden.WalletBalance.Strands;
        var harvest = garden.HarvestPatch().Strands;
        Assert.Equal(9 * 676, harvest);
        Assert.Equal(100_000, envLeft + harvest); // 环境余额 + 收成 == 立账之盘
        Assert.True(garden.Audit().Passed);

        // 野采降权 + 猎户群体加成：Standard 2 药槽×8/息 + 1 兽槽×6/息
        var std = WildernessRules.Standard;
        Assert.Equal(2, std.HerbSlots);
        Assert.Equal(1, std.BeastSlots);
        Assert.Equal(8, std.HerbIntakePerTick);
        Assert.Equal(6, std.BeastIntakePerTick);
        var rules = std with { RespawnEveryTicks = 999_999 };
        var baseWild = new Wildland(rules, Qi.Of(100_000), new QiCycle.Application.Rng.SeededRng(7));
        var crewWild = new Wildland(rules, Qi.Of(100_000), new QiCycle.Application.Rng.SeededRng(7));
        var nobody = NewCultivator(9, "路人");
        var hunterBonus = crew.BonusPercent(LaborProfession.Hunter) + 16; // 群体 +8% + 测试用 +16% = 24%
        for (var t = 0; t < 100; t++)
        {
            baseWild.EvolveOneTick();
            crewWild.EvolveOneTick(hunterBonus);
            Assert.True(baseWild.Audit(nobody).Passed);
            Assert.True(crewWild.Audit(nobody).Passed);
        }
        long baseHold = 0, crewHold = 0;
        foreach (var h in baseWild.Herbs) baseHold += h.Stored.Strands;
        foreach (var b in baseWild.Beasts) baseHold += b.Stored.Strands;
        foreach (var h in crewWild.Herbs) crewHold += h.Stored.Strands;
        foreach (var b in crewWild.Beasts) crewHold += b.Stored.Strands;
        Assert.Equal(2 * 8 * 100 + 6 * 100, baseHold); // 1600 + 600
        Assert.True(crewHold > baseHold, "猎户加成未提速山野吸灵");
        // 跑够长：都止于各自品阶上限，猎户加成不增量、不破账
        for (var t = 0; t < 400; t++)
        {
            crewWild.EvolveOneTick(hunterBonus);
            Assert.True(crewWild.Audit(nobody).Passed);
        }
        long capSum = 0;
        foreach (var h in crewWild.Herbs) capSum += h.Cap.Strands;
        foreach (var b in crewWild.Beasts) capSum += b.Cap.Strands;
        long storedSum = 0;
        foreach (var h in crewWild.Herbs) storedSum += h.Stored.Strands;
        foreach (var b in crewWild.Beasts) storedSum += b.Stored.Strands;
        Assert.Equal(capSum, storedSum);
        Assert.True(crewWild.Audit(nobody).Passed);
    }

    [Fact]
    public void 丹符技艺档位_加工守恒_售货灵石只换手_实践得经验()
    {
        var market = new Market();
        market.Open();
        market.ReceiveStones(200); // 坊市库存 200 枚
        var tradition = new HeritageTradition();
        Assert.True(tradition.LearnFromSecretRealm(RecipeCatalog.PillKnowledge));
        Assert.True(tradition.LearnFromSecretRealm(RecipeCatalog.TalismanKnowledge));
        var workshop = new Workshop();
        var skills = new SkillSet();
        var seller = NewCultivator(1, "炼丹师");
        var pill = RecipeCatalog.QiPill;

        // L0：最低投入 500，成品 400 + 余料 100 == 500，售价 8；实践得 400 炼丹经验
        Assert.Null(workshop.Practice(pill, tradition, Qi.Of(499), skills));
        var good0 = workshop.Practice(pill, tradition, Qi.Of(500), skills);
        Assert.NotNull(good0);
        Assert.Equal(400, good0!.ProductQi.Strands);
        Assert.Equal(100, good0.ResidueQi.Strands);
        Assert.Equal(500, good0.ProductQi.Strands + good0.ResidueQi.Strands);
        Assert.Equal(8, good0.Recipe.StonePrice);
        Assert.Equal(400, skills.Xp(SkillKind.Alchemy));
        Assert.Equal(0, skills.Level(SkillKind.Alchemy));
        Assert.Equal(0, workshop.Ledger.DrawnTotal);
        Assert.Equal(0, workshop.Ledger.DepositedTotal);
        var sold0 = workshop.Sell(good0, market, seller);
        Assert.Equal(8, sold0);
        Assert.Equal(192, market.StoneStock);
        Assert.Equal(8, seller.Stones);
        Assert.Equal(400, market.Granary.Strands);
        Assert.Equal(200, market.StoneStock + seller.Stones); // 灵石枚数守恒

        // L1：最低投入 700，成品 600 + 余料 100，售价 12
        Assert.Equal(1, skills.AddXp(SkillKind.Alchemy, 5_000 - 400));
        Assert.Equal(1, skills.Level(SkillKind.Alchemy));
        Assert.Null(workshop.Practice(pill, tradition, Qi.Of(699), skills)); // 低阶原料炼不出
        var good1 = workshop.Practice(pill, tradition, Qi.Of(700), skills);
        Assert.NotNull(good1);
        Assert.Equal(600, good1!.ProductQi.Strands);
        Assert.Equal(100, good1.ResidueQi.Strands);
        Assert.Equal(12, good1.Recipe.StonePrice);
        Assert.Equal(12, workshop.Sell(good1, market, seller));
        Assert.Equal(20, seller.Stones);
        Assert.Equal(180, market.StoneStock);
        Assert.Equal(1_000, market.Granary.Strands);
        Assert.Equal(200, market.StoneStock + seller.Stones);

        // L2：最低投入 900，成品 800 + 余料 100，售价 16
        skills.AddXp(SkillKind.Alchemy, 20_000);
        Assert.Equal(2, skills.Level(SkillKind.Alchemy));
        var good2 = workshop.Practice(pill, tradition, Qi.Of(900), skills);
        Assert.NotNull(good2);
        Assert.Equal(800, good2!.ProductQi.Strands);
        Assert.Equal(100, good2.ResidueQi.Strands);
        Assert.Equal(16, workshop.Sell(good2, market, seller));
        Assert.Equal(164, market.StoneStock);
        Assert.Equal(36, seller.Stones);

        // L3：最低投入 1100，成品 1000 + 余料 100，售价 20；原料更多则余料承接，总和守恒
        skills.AddXp(SkillKind.Alchemy, 60_000);
        Assert.Equal(3, skills.Level(SkillKind.Alchemy));
        Assert.Null(workshop.Practice(pill, tradition, Qi.Of(1_099), skills));
        var good3 = workshop.Practice(pill, tradition, Qi.Of(1_500), skills);
        Assert.NotNull(good3);
        Assert.Equal(1_000, good3!.ProductQi.Strands);
        Assert.Equal(500, good3.ResidueQi.Strands);
        Assert.Equal(1_500, good3.ProductQi.Strands + good3.ResidueQi.Strands);
        Assert.Equal(20, workshop.Sell(good3, market, seller));
        Assert.Equal(144, market.StoneStock);
        Assert.Equal(56, seller.Stones);
        var good3b = workshop.Practice(pill, tradition, Qi.Of(1_100), skills);
        Assert.NotNull(good3b);
        Assert.Equal(1_000, good3b!.ProductQi.Strands);
        Assert.Equal(100, good3b.ResidueQi.Strands);
        Assert.Equal(20, workshop.Sell(good3b, market, seller));
        Assert.Equal(76, seller.Stones);
        Assert.Equal(124, market.StoneStock);

        // 画符：L0 900/1000/18；L3 最低 2200 得成品 2000 + 余料 200、售价 40
        var talisman = RecipeCatalog.SpiritTalisman;
        var t0 = workshop.Practice(talisman, tradition, Qi.Of(1_000), skills);
        Assert.NotNull(t0);
        Assert.Equal(900, t0!.ProductQi.Strands);
        Assert.Equal(100, t0.ResidueQi.Strands);
        Assert.Equal(18, t0.Recipe.StonePrice);
        Assert.Equal(900, skills.Xp(SkillKind.Talisman));
        Assert.Equal(18, workshop.Sell(t0, market, seller));
        Assert.Equal(94, seller.Stones);
        Assert.Equal(106, market.StoneStock);

        skills.AddXp(SkillKind.Talisman, 60_000);
        Assert.Equal(3, skills.Level(SkillKind.Talisman));
        Assert.Null(workshop.Practice(talisman, tradition, Qi.Of(2_199), skills));
        var t3 = workshop.Practice(talisman, tradition, Qi.Of(2_200), skills);
        Assert.NotNull(t3);
        Assert.Equal(2_000, t3!.ProductQi.Strands);
        Assert.Equal(200, t3.ResidueQi.Strands);
        Assert.Equal(2_200, t3.ProductQi.Strands + t3.ResidueQi.Strands);
        Assert.Equal(40, t3.Recipe.StonePrice);
        Assert.Equal(40, workshop.Sell(t3, market, seller));
        Assert.Equal(134, seller.Stones);
        Assert.Equal(66, market.StoneStock);

        // 全程未 draw/deposit 一缕灵气；灵石枚数始终 200 == 库存 + 卖家持石
        Assert.Equal(0, workshop.Ledger.DrawnTotal);
        Assert.Equal(0, workshop.Ledger.DepositedTotal);
        Assert.Equal(200, market.StoneStock + seller.Stones);

        // 旧接口（L0 基准）保持兼容
        var legacy = workshop.Process(pill, tradition, Qi.Of(500));
        Assert.NotNull(legacy);
        Assert.Equal(400, legacy!.ProductQi.Strands);
        Assert.Equal(8, legacy.Recipe.StonePrice);
    }
}
