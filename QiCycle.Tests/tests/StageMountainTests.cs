using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Mountains;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v13「灵气争夺」第二阶（DESIGN.md 2.11 第 0、1、10 条）验收：
///   1) 进山遭遇表（空手/灵药/灵兽/山险）、冷却、野兽陨落风险、山险陨落——零凭空灵气；
///   2) 野采一株 vs 药圃一片九株——种植产量拉九倍，环境钱包仍钳总吸灵；
///   3) 妖兽「数人」：人少落单被吃，人聚成村（≥3）兽退避，人散跌破阈值兽又回来。
/// </summary>
public class StageMountainTests
{
    private static Cultivator NewExplorer(long id = 1, double mult = 1.0)
        => new(new CultivatorId(id), $"探索者{id}", new SpiritRoot("凡品灵根", mult, 34), 960);

    [Fact]
    public void 进山遭遇表_冷却_空手灵药灵兽山险都出现_陨落归还_账平()
    {
        var rules = WildernessRules.Standard with { EncounterCooldownTicks = 1, RespawnEveryTicks = 5 };
        var wild = new Wildland(rules, Qi.Of(500_000), new SeededRng(12345));
        var explorer = NewExplorer();
        wild.RegisterExternalWealth(Qi.Of(2_000));
        explorer.Receive(Qi.Of(2_000)); // 给探索者一点随身灵气（检验陨落时全额归还山野钱包）

        // 冷却：进山一次后立刻再进，被脚力冷却挡住
        wild.EvolveOneTick();
        wild.EnterMountain(explorer);
        Assert.Equal(1, wild.ExpeditionsTotal);
        var second = wild.EnterMountain(explorer);
        Assert.Equal(ExpeditionOutcome.Cooldown, second.Outcome);
        Assert.Equal(1, wild.ExpeditionsTotal);

        // 长途反复进山：四种遭遇都要真实出现，逐步核账为零
        for (var t = 0; t < 3_000; t++)
        {
            wild.EvolveOneTick();
            wild.EnterMountain(explorer);
            Assert.True(wild.Audit(explorer).Passed, $"第 {wild.Tick} 息山野账违例：{wild.Audit(explorer)}");
        }

        Assert.True(wild.ExpeditionsTotal > 1_000, $"进山 {wild.ExpeditionsTotal}");
        Assert.True(wild.EmptyTotal > 0, "空手从未出现");
        Assert.True(wild.HerbsGatheredTotal > 0, "灵药从未出现");
        Assert.True(wild.BeastsHuntedTotal > 0, "灵兽从未猎得");
        Assert.True(wild.MishapsTotal > 0, "山险从未出现");
        Assert.True(wild.HunterDeathsTotal + wild.MishapDeathsTotal > 0, "陨落从未出现（应有死亡风险）");
        Assert.Equal(wild.ExpeditionsTotal,
            wild.EmptyTotal + wild.HerbsGatheredTotal + wild.BeastsHuntedTotal
            + wild.HunterDeathsTotal + wild.MishapsTotal); // 恒等：每次进山恰归一类遭遇
        // 山野没有凭空生出一缕灵气：所有获得都有 Draw 来源（藏于灵植灵兽），陨落全额走 Deposit
        Assert.True(wild.Ledger.DrawnTotal >= wild.HarvestedQiTotal.Strands);
        Assert.True(wild.Ledger.DepositedTotal > 0, "陨落应归还山野钱包");
        Assert.True(wild.Audit(explorer).Passed);
    }

    [Fact]
    public void 野采单株_对比药圃一片九株_快在一手收一片_环境钳总吸灵()
    {
        // 野采：一株灵植，同一时间只吸到单株上限 1000
        var wildRules = WildernessRules.Standard with { HerbSlots = 1, BeastSlots = 0, RespawnEveryTicks = 999_999 };
        var wild = new Wildland(wildRules, Qi.Of(100_000), new SeededRng(7));
        var nobody = NewExplorer(9);
        for (var t = 0; t < 300; t++)
        {
            wild.EvolveOneTick();
            Assert.True(wild.Audit(nobody).Passed);
        }
        Assert.Equal(1_000, wild.Herbs[0].Stored.Strands); // 一株之顶＝下品上限 1000

        // 种植：一片九株，同一口钱包同样 300 息——整片上限 9×1000 = 9000
        var garden = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        for (var t = 0; t < 300; t++)
        {
            garden.EvolveOneTick();
            Assert.True(garden.Audit().Passed, $"第 {garden.Tick} 息药圃账违例：{garden.Audit()}");
        }
        var harvest = garden.HarvestPatch();
        Assert.Equal(9_000, harvest.Strands);
        Assert.Equal(9_000, garden.OwnerHarvested.Strands);
        Assert.True(harvest.Strands >= wild.Herbs[0].Stored.Strands * 9, "一片没有拉出九倍");

        // 品阶＝吸灵上限：中品 2000/株、上品 3000/株（灵肥改土只改上限，不添灵气）
        var midGarden = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        Assert.True(midGarden.SetGrade(1));
        for (var t = 0; t < 300; t++) midGarden.EvolveOneTick();
        Assert.Equal(18_000, midGarden.TotalStored.Strands);
        Assert.True(midGarden.Audit().Passed);
        var highGarden = new HerbGarden(GardenRules.Standard, Qi.Of(100_000));
        highGarden.SetGrade(2);
        for (var t = 0; t < 400; t++) highGarden.EvolveOneTick();
        Assert.Equal(27_000, highGarden.TotalStored.Strands);
        Assert.True(highGarden.Audit().Passed);

        // 环境钱包钳着总吸灵：钱包只有 3000 缕时，九株再能吸也只吸得到 3000
        var poor = new HerbGarden(GardenRules.Standard, Qi.Of(3_000));
        for (var t = 0; t < 300; t++)
        {
            poor.EvolveOneTick();
            Assert.True(poor.Audit().Passed);
        }
        Assert.Equal(3_000, poor.TotalStored.Strands);
        Assert.Equal(3_000, poor.Ledger.DrawnTotal);
        Assert.Equal(0, poor.WalletBalance.Strands);
    }

    [Fact]
    public void 村落自然形成_妖兽数人_人少被吃_人聚过线兽退避_人散兽又回()
    {
        var settlement = new Settlement(SettlementRules.Standard, Qi.Of(100_000));
        var beast = settlement.SettleBeast(0, Qi.Of(300));
        var lone = settlement.SettleMember("孤修", Qi.Of(100));
        Assert.Single(settlement.Members);

        // 落单：妖兽数人——1 人、总实力 100 < 妖兽 310 → 袭杀吃掉
        settlement.EvolveOneTick();
        Assert.False(settlement.IsSafe);
        Assert.Equal(1, settlement.AttacksTotal);
        Assert.Equal(1, settlement.MembersEatenTotal);
        Assert.Empty(settlement.Members);
        Assert.Equal(410, beast.Stored.Strands); // 妖兽吸 10 + 吃人 100
        Assert.True(settlement.Audit().Passed, $"落单被吃后账不平：{settlement.Audit()}");

        // 幸存者聚拢：三人成村（≥3）——妖兽啃不动，退避不犯
        settlement.SettleMember("甲", Qi.Of(80));
        settlement.SettleMember("乙", Qi.Of(70));
        settlement.SettleMember("丙", Qi.Of(60));
        for (var t = 0; t < 10; t++)
        {
            settlement.EvolveOneTick();
            Assert.True(settlement.Audit().Passed, $"成村后第 {settlement.Tick} 息账违例：{settlement.Audit()}");
        }
        Assert.True(settlement.IsSafe);
        Assert.Equal(1, settlement.AttacksTotal); // 村中安全：妖兽再未下手
        Assert.Equal(3, settlement.Members.Count);

        // 人散：两人坐化归环境，人口跌破 3 —— 妖兽又回来了，但饱食消化期内先不连吃绝户
        settlement.RemoveMemberToEnvironment(settlement.Members[0]);
        settlement.RemoveMemberToEnvironment(settlement.Members[0]);
        Assert.Single(settlement.Members);
        settlement.EvolveOneTick();
        Assert.False(settlement.IsSafe);
        Assert.Equal(1, settlement.AttacksTotal); // 消化期未过：幸存者尚在
        Assert.Single(settlement.Members);
        for (var t = 0; t < 100; t++)
        {
            settlement.EvolveOneTick();
            Assert.True(settlement.Audit().Passed, $"消化期第 {settlement.Tick} 息账违例：{settlement.Audit()}");
        }
        Assert.False(settlement.IsSafe);
        Assert.Equal(2, settlement.AttacksTotal);
        Assert.Equal(2, settlement.MembersEatenTotal);
        Assert.Empty(settlement.Members);
        Assert.True(settlement.Audit().Passed, $"人散兽回后账不平：{settlement.Audit()}");

        // 实力压过妖兽的孤修同样安全：人数不够，但总实力 ≥ 妖兽 → 兽不敢犯
        var strong = settlement.SettleMember("强修", Qi.Of(2_000));
        settlement.EvolveOneTick();
        Assert.True(settlement.IsSafe);
        Assert.Equal(2, settlement.AttacksTotal);
        Assert.Contains(strong, settlement.Members);
        Assert.True(settlement.Audit().Passed);
    }
}
