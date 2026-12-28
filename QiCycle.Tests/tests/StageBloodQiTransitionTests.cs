using QiCycle.Application.Rng;
using QiCycle.Application.Sim;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 第一门两段式验收（2026-12-28 拍板「引气丹前，可以加一个气血丹过渡啊。气血丹更容易。这样可以引气丹更难。
/// 这样第一门可以多积累点人数」＋当场更正「我说错名字了，不需要新丹……让血气丹过渡一下」）：
///   • 血气丹重定位凡人过渡丹：妖兽血 2 瓶方（200 缕＝300 石）退役 → 野粟 3 份方（3 缕＝1 粒·价 4 石）——
///     服后凡体血气 5→10（半档）·凡人可服·丹力归天守恒；价序 4＜引气丹 6——过渡便宜于门；
///   • 引气丹加难：野粟 1 份（1 缕·2 石）→ 4 份（4 缕·6 石）·试错 2 败→3 败——等待期真实出现；
///   • 未开脉者消费兜底：门丹无货/买不起 → 买服血气丹淬体（等待引气丹的中间站·正典规则）。
/// </summary>
public class StageBloodQiTransitionTests
{
    private static WildsWorld NewWorld(ulong seed)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    private static void Donate(WildsWorld world, ChiefMarket market, Cultivator donor, string crop, long qi)
    {
        world.EndowForTest(donor, qi);
        donor.Spend(Qi.Of(qi));
        market.DonateGoodsForTest(Qi.Of(qi), crop); // 货白送入仓——成交时该部分对价归天（无主对价）
    }

    [Fact]
    public void 内容包_血气丹野粟方守恒价四石_引气丹四缕六石三败()
    {
        // 血气丹：野粟 3 份＝3 缕守恒——凡人过渡丹（quench 半档引子）；丹价＝3×1.5＝4 石
        Assert.Equal(("血气丹", "粒", 3, 0, GoodKind.Processed, "丹药"),
            (GoodCatalog.Of("血气丹").Crop, GoodCatalog.Of("血气丹").Unit, GoodCatalog.Of("血气丹").QiPerUnit,
             GoodCatalog.Of("血气丹").Grade, GoodCatalog.Of("血气丹").Kind, GoodCatalog.Of("血气丹").Family));
        var bloodQi = AlchemyRules.Standard.IngredientsOf("血气丹");
        var ing = Assert.Single(bloodQi);
        Assert.Equal(("野粟", 3), (ing.Crop, ing.Units));
        Assert.Equal(3, bloodQi.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(2, ContentPack.MasteryOf("血气丹"));
        Assert.Empty(RecipeTierRules.Validate("血气丹", bloodQi)); // 配方对齐律——野粟 T0＝方段 T0
        Assert.Equal("血气丹", AlchemyRules.BloodQiPillName);      // quench 族半档引子查名（不靠文件序）
        Assert.Equal(4, ChiefMarket.PriceOfPill(AlchemyRules.Standard, new Pill("血气丹", Qi.Of(3), 0)));

        // 引气丹：野粟 4 份＝4 缕——门加难（1 缕 2 石→4 缕 6 石·试错 3 败方成）
        Assert.Equal(4, GoodCatalog.Of("引气丹").QiPerUnit);
        var ignition = AlchemyRules.Standard.IngredientsOf("引气丹");
        var ignitionIng = Assert.Single(ignition);
        Assert.Equal(("野粟", 4), (ignitionIng.Crop, ignitionIng.Units));
        Assert.Equal(4, ignition.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(3, ContentPack.MasteryOf("引气丹"));
        Assert.Equal(6, ChiefMarket.PriceOfPill(AlchemyRules.Standard, new Pill("引气丹", Qi.Of(4), 0)));
    }

    [Fact]
    public void 凡人服血气丹_血气五到十_丹力归天守恒_账平()
    {
        var world = NewWorld(22);
        var market = world.OpenMarket("聚居地");
        var alchemist = world.BirthMortal("丹师");
        var donor = world.BirthMortal("捐客");
        alchemist.MasterCraftForTest("血气丹");
        Donate(world, market, donor, "野粟", 3 * GoodCatalog.QiFor("野粟", 1));

        var mortal = world.BirthMortal("凡人");
        Assert.Equal(5, mortal.BloodPower);                  // 凡体血气 5（未淬体）
        Assert.False(mortal.HasStartedCultivation);

        var pill = market.CraftPill(alchemist, "血气丹");
        Assert.NotNull(pill);
        Assert.Equal(3, pill!.Qi.Strands);                   // 野粟 3 份（3 缕）＝血气丹 1 粒（3 缕）
        Assert.Equal(4, ChiefMarket.PriceOfPill(AlchemyRules.Standard, pill));

        world.MintStonesForTest(mortal, 10);
        var bought = market.BuyPill(mortal, "血气丹");
        Assert.NotNull(bought);
        Assert.Equal(6, mortal.Stones);                      // 10 − 丹价 4
        var (ingested, wasted) = world.EatPill(mortal, bought!);
        Assert.Equal(0, ingested.Strands);                   // 炼体不摄入体——丹力全入血气
        Assert.Equal(3, wasted.Strands);                     // 丹身 3 缕做功归天（守恒走账）
        Assert.Equal(1, mortal.LianTiHalf);                  // 半档 0.5
        Assert.Equal(10, mortal.BloodPower);                 // 血气 5→10
        Assert.False(mortal.HasStartedCultivation);          // 淬体不开脉——门丹另有其丹
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 凡人过渡_门丹断供兜底买血气丹_不白吃_门丹在架则门丹优先()
    {
        var world = NewWorld(23);
        var market = world.OpenMarket("聚居地");
        var alchemist = world.BirthMortal("丹师");
        var donor = world.BirthMortal("捐客");
        alchemist.MasterCraftForTest("血气丹");
        alchemist.MasterCraftForTest("引气丹");
        long talismanBought = 0;

        // 场 A：门丹断供（架上只有血气丹）——未开脉者兜底买服淬体（等待引气丹的中间站）
        Donate(world, market, donor, "野粟", 6 * GoodCatalog.QiFor("野粟", 1)); // 血气丹两炉料
        var mortal = world.BirthMortal("凡人甲");
        world.MintStonesForTest(mortal, 6);
        Assert.NotNull(market.CraftPill(alchemist, "血气丹")); // 第一粒上架（耗 3 份）
        WildsSteadySim.ConsumePills(world, market, mortal, ref talismanBought, WildsSteadySim.Endeavor.Forager);
        Assert.Equal(1, mortal.LianTiHalf);                  // 半档——凡人过渡
        Assert.Equal(2, mortal.Stones);                      // 6 − 血气丹价 4
        Assert.False(mortal.HasStartedCultivation);          // 淬体不开脉
        Assert.DoesNotContain(market.PillShelf, p => p.Name == "血气丹"); // 买走

        // 不白吃（炼体不叠）：再上一粒血气丹，消费分支不再买服
        Assert.NotNull(market.CraftPill(alchemist, "血气丹")); // 耗余下 3 份
        WildsSteadySim.ConsumePills(world, market, mortal, ref talismanBought, WildsSteadySim.Endeavor.Forager);
        Assert.Equal(2, mortal.Stones);                      // 石纹丝不动——已有半档不白吃
        Assert.Contains(market.PillShelf, p => p.Name == "血气丹");

        // 场 B：门丹在架——门丹优先（引气丹 6 石买服开脉，血气丹不碰）
        Donate(world, market, donor, "野粟", 4 * GoodCatalog.QiFor("野粟", 1)); // 引气丹一炉料 4 份
        var mortalB = world.BirthMortal("凡人乙");
        world.MintStonesForTest(mortalB, 10);
        Assert.NotNull(market.CraftPill(alchemist, "引气丹"));
        WildsSteadySim.ConsumePills(world, market, mortalB, ref talismanBought, WildsSteadySim.Endeavor.Forager);
        Assert.True(mortalB.HasStartedCultivation);          // 一服开脉——修行之门
        Assert.Equal(0, mortalB.LianTiHalf);                 // 血气丹没碰
        Assert.Equal(4, mortalB.Stones);                     // 10 − 引气丹价 6
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
