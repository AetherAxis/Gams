using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 《符道之祖》素材扩展（2026-12-28 拍板「A/B 不全抄，现有＋多加一点小说里的，定势能，最后走到筑基线」）：
///   • A 符道补阶：三张妖兽皮（蛮牛王皮/三纹穿山甲皮/黑羚雷牛皮）＋三符（锐金符/土罡符/雷暴符）——
///     绘符引灵守恒（符含灵气＝符身＋引灵）；失败扣料＋引灵封存耗损；
///   • B 灵药丹方：四仙草/血樱花（野生药材）＋回灵丹（1500 缕·配雷暴符 1500·pillRole=supplement 全额补气）；
///   • 势能：符道阶梯逐符递增（火球→…→雷暴符顶势），筑基线＝顶符净得对标筑基丹价。
/// </summary>
public class StageFudaoEnrichTests
{
    private static SpiritRoot Root(double mult) => new($"测试根×{mult}", mult, 100);

    private static WildsWorld NewWorld(IRng? rng = null)
        => new(WildsRules.Standard, Qi.Of(100_000), rng ?? new SeededRng(91));

    private static Cultivator MakeDrawer(WildsWorld world, ChiefMarket market, string name)
    {
        var drawer = world.BirthMortal(name, null, Root(1.0));
        var donor = world.BirthMortal("捐客", null, Root(1.0));
        world.EndowForTest(donor, 180);
        donor.Spend(Qi.Of(180));
        market.DonateGoodsForTest(Qi.Of(180), "妖筋");
        drawer.MasterCraftForTest(TalismanRules.BrushName); // 造局：跳过器门学习期
        var brush = market.CraftGood(drawer, TalismanRules.BrushName);
        Assert.NotNull(brush);
        world.MintStonesForTest(drawer, 1000);
        var bought = market.BuyPill(drawer, TalismanRules.BrushName);
        Assert.NotNull(bought);
        Assert.True(world.EquipBrush(drawer, bought!));
        Assert.True(drawer.HasBrush);
        return drawer;
    }

    [Fact]
    public void 符道补阶_三符与三皮_引灵守恒_品阶价差_配方对齐()
    {
        (string Product, string Hide, long HideQi, long Drawn, int Grade)[] rows =
        {
            ("锐金符", "蛮牛王皮", 450, 840, 3),
            ("土罡符", "三纹穿山甲皮", 420, 840, 3),
            ("雷暴符", "黑羚雷牛皮", 480, 1500, 4),
        };
        foreach (var row in rows)
        {
            var r = CraftCatalog.Of(row.Product);
            Assert.NotNull(r);
            Assert.True(CraftCatalog.IsTalisman(row.Product));
            Assert.Equal(row.Grade, r!.Grade);
            var ing = Assert.Single(r.Ingredients);
            Assert.Equal(row.Hide, ing.Crop);
            Assert.Equal(1, ing.Units);
            Assert.Equal(row.HideQi, GoodCatalog.QiFor(row.Hide, 1));
            Assert.Equal(row.Drawn, CraftCatalog.DrawnStrandsOf(r));
            Assert.Equal(row.HideQi + row.Drawn, GoodCatalog.QiFor(row.Product, 1));
            Assert.Empty(RecipeTierRules.Validate(row.Product, r.Ingredients));
        }
        Assert.Equal(3, GoodCatalog.Of("锐金符").Tier);
        Assert.Equal(3, GoodCatalog.Of("土罡符").Tier);
        Assert.Equal(4, GoodCatalog.Of("雷暴符").Tier);
        // 品阶价差：三阶 ×2.2、四阶 ×2.6
        Assert.Equal(2838, CraftCatalog.PriceOf(CraftCatalog.Of("锐金符")!, 1290));
        Assert.Equal(2772, CraftCatalog.PriceOf(CraftCatalog.Of("土罡符")!, 1260));
        Assert.Equal(5148, CraftCatalog.PriceOf(CraftCatalog.Of("雷暴符")!, 1980));
        // 三皮入野生兽材表（猎户兽材线）
        Assert.Contains(GoodCatalog.BeastMaterials, u => u.Crop == "蛮牛王皮");
        Assert.Contains(GoodCatalog.BeastMaterials, u => u.Crop == "三纹穿山甲皮");
        Assert.Contains(GoodCatalog.BeastMaterials, u => u.Crop == "黑羚雷牛皮");
    }

    [Fact]
    public void 锐金符_缺符身不成符_成符引灵封存_料主与绘符人分账()
    {
        var world = NewWorld();
        var market = world.OpenMarket("炼制地");
        var drawer = MakeDrawer(world, market, "符师");
        world.EndowForTest(drawer, 900);

        // 缺符身：不成符、不记败、不锁灵、不扣引灵
        Assert.Null(world.CraftTalisman(market, drawer, "锐金符"));
        Assert.Equal(0, drawer.CraftFailsOf("锐金符"));
        Assert.Equal(0, drawer.QiLockedUntil);
        Assert.Equal(900, drawer.Qi.Strands);

        // 供一张蛮牛王皮 → 绘成锐金符：符含 1290＝皮 450＋自身引灵 840
        drawer.MasterCraftForTest("锐金符");
        var hideDonor = world.BirthMortal("皮客", null, Root(1.0));
        world.EndowForTest(hideDonor, 450);
        hideDonor.Spend(Qi.Of(450));
        market.DonateGoodsForTest(Qi.Of(450), "蛮牛王皮");
        var walletBefore = world.WalletBalance.Strands;
        var made = world.CraftTalisman(market, drawer, "锐金符");
        Assert.NotNull(made);
        Assert.Equal(1290, made!.Qi.Strands);
        Assert.Equal(3, made.Grade);
        Assert.Equal(2838, made.AskPrice);
        Assert.Equal(walletBefore, world.WalletBalance.Strands); // 自己引灵——天地钱包一缕未动
        Assert.Equal(60, drawer.Qi.Strands);                     // 900 − 840
        Assert.Equal(0, market.GranaryUnitsOf("蛮牛王皮"));       // 符身扣仓
        Assert.True(drawer.QiLockedUntil > world.Tick);
        Assert.True(drawer.HasBrush);
        Assert.Equal(180, drawer.BrushQi.Strands);               // 成符不磨笔
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 锐金符_未掌握_失败扣符身与引灵封存耗损_不磨笔_不回天地钱包()
    {
        var world = NewWorld(new SeededRng(92));
        var market = world.OpenMarket("炼制地");
        var drawer = MakeDrawer(world, market, "学徒符师");
        world.EndowForTest(drawer, 900);
        var hideDonor = world.BirthMortal("皮客", null, Root(1.0));
        world.EndowForTest(hideDonor, 450);
        hideDonor.Spend(Qi.Of(450));
        market.DonateGoodsForTest(Qi.Of(450), "蛮牛王皮");
        var walletBefore = world.WalletBalance.Strands;

        Assert.Null(world.CraftTalisman(market, drawer, "锐金符")); // mastery 3——首画必败

        Assert.Equal(1, drawer.CraftFailsOf("锐金符"));
        Assert.Equal(60, drawer.Qi.Strands);                    // 引灵 840 照出作废
        Assert.Equal(1290, market.TalismanWasteStrands);        // 整张废符封存耗损（符身 450＋引灵 840·不回天地钱包）
        Assert.Equal(0, market.GranaryUnitsOf("蛮牛王皮"));       // 符身料扣仓
        Assert.Equal(walletBefore, world.WalletBalance.Strands);
        Assert.True(drawer.HasBrush);
        Assert.Equal(180, drawer.BrushQi.Strands);              // 失败亦不磨笔
        Assert.True(drawer.QiLockedUntil > world.Tick);         // 失败亦锁灵 12 息
        Assert.Null(world.CraftTalisman(market, drawer, "锐金符")); // 锁灵期不再画
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 回灵丹_四仙草血樱花灵米六_守恒1500_配雷暴符_全额补气不受层段折扣()
    {
        var recipe = AlchemyRules.Standard.IngredientsOf("回灵丹");
        Assert.Equal(3, recipe.Count);
        Assert.Equal(1500, recipe.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(1500, GoodCatalog.QiFor("回灵丹", 1));
        Assert.Equal(4, GoodCatalog.Of("回灵丹").Grade);
        Assert.Equal(4, ContentPack.MasteryOf("回灵丹"));
        Assert.True(AlchemyRules.IsReplenishPill("回灵丹"));
        Assert.True(AlchemyRules.IsReplenishPill("补气丹"));
        Assert.True(AlchemyRules.IsReplenishPill("聚气丹"));
        Assert.Equal("补气丹", AlchemyRules.Standard.QiReplenishPillName); // 首味补气丹不变
        Assert.Equal(new long[] { 300, 850, 1500 }, AlchemyRules.ReplenishPills.Select(p => p.QiPerUnit).ToArray());
        Assert.Equal(1500, CraftCatalog.DrawnStrandsOf(CraftCatalog.Of("雷暴符")!)); // 一丹回灵 1500＝顶符引灵 1500
        Assert.Empty(RecipeTierRules.Validate("回灵丹", recipe));
        Assert.Contains(GoodCatalog.WildHerbs, u => u.Crop == "四仙草");
        Assert.Contains(GoodCatalog.WildHerbs, u => u.Crop == "血樱花");

        var world = NewWorld();
        var market = world.OpenMarket("炼制地");
        var alchemist = world.BirthMortal("丹师", null, Root(1.0));
        var donor = world.BirthMortal("捐客", null, Root(1.0));
        world.EndowForTest(donor, 1500);
        donor.Spend(Qi.Of(1500));
        market.DonateGoodsForTest(Qi.Of(480), "血樱花");
        market.DonateGoodsForTest(Qi.Of(420), "四仙草");
        market.DonateGoodsForTest(Qi.Of(600), "灵米");
        alchemist.MasterCraftForTest("回灵丹");
        var pill = market.CraftPill(alchemist, "回灵丹");
        Assert.NotNull(pill);
        Assert.Equal(1500, pill!.Qi.Strands);
        Assert.Equal(4, pill.Grade);
        Assert.Equal(2250, ChiefMarket.PriceOfPill(AlchemyRules.Standard, pill)); // 1500×1.5
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 凡人（Tier 0）服四阶回灵丹：错层食闸对补气丹族豁免——全额 1500 入蕴藏、到期全额到账
        world.MintStonesForTest(alchemist, 2250);
        var bought = market.BuyPill(alchemist, "回灵丹");
        Assert.NotNull(bought);
        var (ingested, wasted) = world.EatPill(alchemist, bought!);
        Assert.Equal(1500, ingested.Strands);
        Assert.Equal(0, wasted.Strands);
        Assert.Equal(1500, alchemist.Digesting.Strands);
        for (var i = 0; i < 48; i++) { alchemist.AgeOneTick(); alchemist.TickDigest(); }
        Assert.Equal(1500, alchemist.Qi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 势能_符道阶梯逐符递增_顶符雷暴符_筑基线对标筑基丹()
    {
        var ladder = PathPotentials.TalismanLadder();
        Assert.Equal(10, ladder.Count); // 灵符十张（2026-12-28 拍板增风行符/摄魂符/土遁符）
        Assert.Equal(GoodCatalog.Talismans.Count, ladder.Count);
        Assert.Equal(new[]
        {
            ("风行符", 350L, 29.17), ("火球符", 595L, 49.58), ("土遁符", 630L, 52.5), ("烈焰符", 666L, 55.5),
            ("摄魂符", 810L, 67.5), ("护身符T3", 1440L, 120.0),
            ("土罡符", 1512L, 126.0), ("锐金符", 1548L, 129.0), ("破煞符T4", 2880L, 240.0),
            ("雷暴符", 3168L, 264.0),
        }, ladder.Select(p => (p.Name["符·".Length..], p.QiPerCycle, Math.Round(p.Potential, 2))).ToArray());
        for (var i = 1; i < ladder.Count; i++)
            Assert.True(ladder[i].Potential > ladder[i - 1].Potential, $"{ladder[i].Name} 势须高于前阶");

        var all = PathPotentials.Compute(AlchemyRules.Standard);
        var talismanPath = Assert.Single(all, p => p.Name == "符");
        Assert.Equal(ladder[^1].Potential, talismanPath.Potential); // 符道总势＝顶符
        Assert.Equal(5 * 1980, talismanPath.GateStones);             // 顶符学费 mastery5×1980
        Assert.Equal(10, all.Count(p => p.Name.StartsWith("符·")));  // 逐符势能入表（2026-12-28 十符）

        var line = PathPotentials.ComputeFoundationLine(AlchemyRules.Standard);
        Assert.Equal("筑基丹", line.GatePill);
        Assert.Equal(950, line.GatePillQi);
        Assert.Equal(1425, line.GatePrice);
        Assert.Equal("雷暴符", line.TopTalisman);
        Assert.Equal(3168, line.TopTalismanNet);
        Assert.Equal(3168.0 / 1425.0, line.GatePillsPerTop, 6);
    }
}
