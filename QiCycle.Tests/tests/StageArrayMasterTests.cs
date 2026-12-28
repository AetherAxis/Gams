using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阵法师职业验收（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗。买好阵法可以自己布。
/// 但是阵法做出来是专门的阵法师的失败帐的」）：
///   • 阵法与炼器同型：阵法师按方合阵（阵旗/阵盘为器坊成品料），阵成上成品架；
///   • 每个阵各自失败账（mastery 4）：未掌握必败——料废归天、记一败、无工费；
///   • 成阵上架、挂价＝阵材挂价合计＋成阵工费；买家成交付款全数分给料主/器坊与阵法师（市不垫不持）；
///   • 买家买下阵后自行布置（嵌阵眼灵晶做功归天、阵材蕴灵封入阵中）——恒等式逐笔为零。
/// </summary>
public class StageArrayMasterTests
{
    private static (WildsWorld World, ChiefMarket Market, Cultivator Artisan) Setup(ulong seed = 17)
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(seed));
        world.RegisterSite(new WildsSiteRules("聚居地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999, MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        var market = world.OpenMarket("聚居地");
        var artisan = world.BirthMortal("器师", "聚居地");
        artisan.MasterCraftForTest(ArrayRules.FlagName);
        artisan.MasterCraftForTest(ArrayRules.PlateName);
        return (world, market, artisan);
    }

    /// <summary>造一份器坊成品上架（自天地钱包正经入料——器坊合炼守恒）。</summary>
    private static void StockMaterial(WildsWorld world, ChiefMarket market, Cultivator artisan, string product, int times = 1)
    {
        var recipe = CraftCatalog.Of(product)!;
        for (var n = 0; n < times; n++)
        {
            foreach (var ing in recipe.Ingredients)
            {
                var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                world.EndowForTest(artisan, qi);
                artisan.Spend(Qi.Of(qi));
                market.DonateGoodsForTest(Qi.Of(qi), ing.Crop);
            }
            Assert.NotNull(market.CraftGood(artisan, product));
        }
    }

    private static void StockArrayMaterials(WildsWorld world, ChiefMarket market, Cultivator artisan, string arrayName)
    {
        var recipe = CraftCatalog.Of(arrayName)!;
        foreach (var ing in recipe.Ingredients)
            StockMaterial(world, market, artisan, ing.Crop, (int)ing.Units);
    }

    [Fact]
    public void 阵法师合阵_聚灵阵四败方成_料废归天_成阵上架_买阵自布_账平()
    {
        Assert.Equal(4, ContentPack.MasteryOf(ArrayRules.SpiritGatherArrayName));
        Assert.Equal(4, ContentPack.MasteryOf(ArrayRules.GuardArrayName));
        Assert.Equal(714, ArrayRules.CraftFeeOf(ArrayRules.SpiritGatherArrayName));
        Assert.Equal(2, ArrayRules.EyeStonesOf(ArrayRules.SpiritGatherArrayName));

        var (world, market, artisan) = Setup();
        var master = world.BirthMortal("阵法师", "聚居地");
        var farmer = world.BirthMortal("田主", "聚居地");
        var plot = world.OpenFarm("田1", "聚居地", "灵米");
        world.EndowForTest(farmer, 100);
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        Assert.Equal(farmer.Id, plot.Holder);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 前四败：每败耗阵旗×1＋阵盘×1（1020 缕）料废归天，阵法师记一败、无工费、架上无阵
        for (var fail = 1; fail <= 4; fail++)
        {
            StockArrayMaterials(world, market, artisan, ArrayRules.SpiritGatherArrayName);
            var walletBefore = world.WalletBalance.Strands;
            var stonesBefore = master.Stones;
            Assert.True(market.HasArrayMaterialsFor(ArrayRules.SpiritGatherArrayName));
            var made = market.CraftArray(master, ArrayRules.SpiritGatherArrayName);
            Assert.Null(made);
            Assert.Equal(fail, master.CraftFailsOf(ArrayRules.SpiritGatherArrayName));
            Assert.Equal(0, master.CraftFailsOf(ArrayRules.GuardArrayName)); // 每个阵各自失败账
            Assert.Equal(stonesBefore, master.Stones);                       // 失败无工费
            Assert.DoesNotContain(market.PillShelf, p => p.Name is ArrayRules.FlagName or ArrayRules.PlateName
                or ArrayRules.SpiritGatherArrayName);
            world.DrainMarketsCraftWaste();
            Assert.Equal(walletBefore + 1020, world.WalletBalance.Strands);  // 料废归天
            Assert.True(world.Audit().Passed, world.Audit().ToString());
        }
        Assert.True(master.IsCraftMastered(ArrayRules.SpiritGatherArrayName, 4));
        Assert.False(master.IsCraftMastered(ArrayRules.GuardArrayName, 4));

        // 第五炉成阵上架：阵材 1020 缕封入阵中（架上阵 1020），挂价＝阵材挂价 1734＋成阵工费 714＝2448
        StockArrayMaterials(world, market, artisan, ArrayRules.SpiritGatherArrayName);
        var crafted = market.CraftArray(master, ArrayRules.SpiritGatherArrayName);
        Assert.NotNull(crafted);
        Assert.Equal(1020, crafted!.Qi.Strands);
        Assert.Equal(2448, crafted.AskPrice);                              // 阵材挂价合计 1734＋阵工费 714
        Assert.Equal(0, master.Stones);                                    // 纯交易场所不垫工费——成交才结算
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(1, market.PillShelf.Count(p => p.Name == ArrayRules.SpiritGatherArrayName));
        Assert.DoesNotContain(market.PillShelf, p => p.Name is ArrayRules.FlagName or ArrayRules.PlateName);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 田主买阵（2448 灵晶）：成品自架易主入袋；再自行布于自家灵田（另嵌阵眼灵晶 2 枚做功归天）
        world.MintStonesForTest(farmer, 2448 + 2);
        var walletAtBuy = world.WalletBalance.Strands;
        var bought = market.BuyPill(farmer, ArrayRules.SpiritGatherArrayName);
        Assert.NotNull(bought);
        Assert.Equal(2, farmer.Stones);
        Assert.Equal(0, market.StoneStock);                                // 坊市一枚不留
        Assert.Contains(farmer.Pills, p => p.Name == ArrayRules.SpiritGatherArrayName);
        Assert.DoesNotContain(market.PillShelf, p => p.Name == ArrayRules.SpiritGatherArrayName);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        Assert.True(world.PlaceArrayFromBag(farmer, ArrayRules.SpiritGatherArrayName, plot: plot));
        Assert.True(plot.HasSpiritGatherArray);
        Assert.Equal(0, farmer.Stones);
        Assert.DoesNotContain(farmer.Pills, p => p.Name == ArrayRules.SpiritGatherArrayName);
        Assert.Equal(walletAtBuy + 1020 + 2, world.WalletBalance.Strands); // 捐入原料无主 1020 归天＋阵眼灵晶 2 枚做功归天
        Assert.True(world.Audit().Passed, world.Audit().ToString());       // 阵材蕴灵封入阵中，持有侧不破

        // 已布之田不可再布（无阵在身/阵已成皆不成，不动账）
        Assert.False(world.PlaceArrayFromBag(farmer, ArrayRules.SpiritGatherArrayName, plot: plot));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 阵法师合阵_护山阵独立失败账_成阵工费966_买阵自布_账平()
    {
        Assert.Equal(4, ContentPack.MasteryOf(ArrayRules.GuardArrayName));
        Assert.Equal(966, ArrayRules.CraftFeeOf(ArrayRules.GuardArrayName));
        Assert.Equal(3, ArrayRules.EyeStonesOf(ArrayRules.GuardArrayName));

        var (world, market, artisan) = Setup(23);
        var master = world.BirthMortal("阵法师·甲", "聚居地");
        var neighbor = world.BirthMortal("旁人·乙", "聚居地");
        Assert.False(master.IsCraftMastered(ArrayRules.GuardArrayName, 4));
        Assert.False(neighbor.IsCraftMastered(ArrayRules.GuardArrayName, 4));

        // 四败：护山阵用料 阵旗×2＋阵盘×1＝1380 缕，料废归天
        for (var fail = 1; fail <= 4; fail++)
        {
            StockArrayMaterials(world, market, artisan, ArrayRules.GuardArrayName);
            var walletBefore = world.WalletBalance.Strands;
            var outcome = market.CraftArray(master, ArrayRules.GuardArrayName);
            Assert.Null(outcome);
            Assert.Equal(fail, master.CraftFailsOf(ArrayRules.GuardArrayName));
            Assert.Equal(0, master.CraftFailsOf(ArrayRules.SpiritGatherArrayName));
            Assert.Equal(0, master.Stones);
            Assert.DoesNotContain(market.PillShelf, p => p.Name == ArrayRules.GuardArrayName);
            world.DrainMarketsCraftWaste();
            Assert.Equal(walletBefore + 1380, world.WalletBalance.Strands);
            Assert.True(world.Audit().Passed, world.Audit().ToString());
        }
        // 每人各自失败账：旁人未烧过护山阵，仍未掌握
        Assert.True(master.IsCraftMastered(ArrayRules.GuardArrayName, 4));
        Assert.False(neighbor.IsCraftMastered(ArrayRules.GuardArrayName, 4));

        // 第五炉成阵上架：挂价＝阵材挂价 2346＋成阵工费 966＝3312（纯交易场所：成交时全数结算）
        StockArrayMaterials(world, market, artisan, ArrayRules.GuardArrayName);
        var stonesBefore = master.Stones;
        var crafted = market.CraftArray(master, ArrayRules.GuardArrayName);
        Assert.NotNull(crafted);
        Assert.Equal(1380, crafted!.Qi.Strands);
        Assert.Equal(3312, crafted.AskPrice);
        Assert.Equal(stonesBefore, master.Stones);                         // 不垫工费——成交才结算
        Assert.Equal(1, market.PillShelf.Count(p => p.Name == ArrayRules.GuardArrayName));
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 聚居地住户买阵（3312＋阵眼灵晶 3＝3315）后自布于所在据点
        var owner = world.BirthMortal("住户", "聚居地");
        world.MintStonesForTest(owner, 3312 + 3);
        Assert.NotNull(market.BuyPill(owner, ArrayRules.GuardArrayName));
        Assert.Equal(3, owner.Stones);
        var walletBeforePlace = world.WalletBalance.Strands;
        Assert.True(world.PlaceArrayFromBag(owner, ArrayRules.GuardArrayName, site: "聚居地"));
        Assert.True(world.HasGuardArrayAt("聚居地"));
        Assert.Equal(0, owner.Stones);
        Assert.DoesNotContain(owner.Pills, p => p.Name == ArrayRules.GuardArrayName);
        Assert.Equal(walletBeforePlace + 3, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 合阵缺料不记败_无阵不成_阵眼不足不成_账平()
    {
        var (world, market, artisan) = Setup(31);
        var master = world.BirthMortal("阵法师", "聚居地");

        // 无阵材：不成阵、不记败、不动账
        Assert.False(market.HasArrayMaterialsFor(ArrayRules.SpiritGatherArrayName));
        var walletBefore = world.WalletBalance.Strands;
        Assert.Null(market.CraftArray(master, ArrayRules.SpiritGatherArrayName));
        Assert.Equal(0, master.CraftFailsOf(ArrayRules.SpiritGatherArrayName));
        Assert.Equal(walletBefore, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 只有阵旗缺阵盘：同样缺料不成、不记败、阵旗留架
        StockMaterial(world, market, artisan, ArrayRules.FlagName, 1);
        Assert.False(market.HasArrayMaterialsFor(ArrayRules.SpiritGatherArrayName));
        Assert.Null(market.CraftArray(master, ArrayRules.SpiritGatherArrayName));
        Assert.Equal(0, master.CraftFailsOf(ArrayRules.SpiritGatherArrayName));
        Assert.Equal(1, market.PillShelf.Count(p => p.Name == ArrayRules.FlagName));

        // 合阵门禁只收阵方——非阵方不成阵、不记败
        Assert.Null(market.CraftArray(master, ArrayRules.FlagName));
        Assert.Equal(0, master.CraftFailsOf(ArrayRules.FlagName));

        // 无阵在身不能布田：不耗阵眼、不动账
        var farmer = world.BirthMortal("田主", "聚居地");
        var plot = world.OpenFarm("田1", "聚居地", "灵米");
        world.EndowForTest(farmer, 100);
        plot.Plant(farmer, Qi.Of(100));
        Assert.False(world.PlaceArrayFromBag(farmer, ArrayRules.SpiritGatherArrayName, plot: plot));
        Assert.False(plot.HasSpiritGatherArray);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 补一盘由成阵师合阵上架（造局已掌握）；田主只买得起阵（2448 灵晶）而无阵眼灵晶——买阵后布不成、阵留袋中
        StockMaterial(world, market, artisan, ArrayRules.PlateName, 1);
        var maker = world.BirthMortal("成阵师", "聚居地");
        maker.MasterCraftForTest(ArrayRules.SpiritGatherArrayName);
        var arrayMade = market.CraftArray(maker, ArrayRules.SpiritGatherArrayName);
        Assert.NotNull(arrayMade);
        var arrayPrice = arrayMade!.AskPrice; // 阵材挂价 1734＋阵工费 714＝2448
        world.MintStonesForTest(farmer, arrayPrice);
        Assert.NotNull(market.BuyPill(farmer, ArrayRules.SpiritGatherArrayName));
        Assert.Equal(0, farmer.Stones);
        var walletAtBuy = world.WalletBalance.Strands;
        Assert.False(world.PlaceArrayFromBag(farmer, ArrayRules.SpiritGatherArrayName, plot: plot));
        Assert.False(plot.HasSpiritGatherArray);
        Assert.Contains(farmer.Pills, p => p.Name == ArrayRules.SpiritGatherArrayName);
        Assert.Equal(walletAtBuy, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 补足阵眼灵晶 2 枚后成布：阵眼做功归天、阵留田上
        world.MintStonesForTest(farmer, 2);
        var walletBeforePlace = world.WalletBalance.Strands;
        Assert.True(world.PlaceArrayFromBag(farmer, ArrayRules.SpiritGatherArrayName, plot: plot));
        Assert.True(plot.HasSpiritGatherArray);
        Assert.Equal(0, farmer.Stones);
        Assert.DoesNotContain(farmer.Pills, p => p.Name == ArrayRules.SpiritGatherArrayName);
        Assert.Equal(walletBeforePlace + 2, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 阵门规模效应_掌握聚灵阵后护山阵少败一次_三败成阵_账平()
    {
        var (world, market, artisan) = Setup(43);
        var master = world.BirthMortal("阵法师", "聚居地");
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(master, ArrayRules.SpiritGatherArrayName));
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(master, ArrayRules.GuardArrayName));

        // 聚灵阵：原 4 败方成
        for (var fail = 1; fail <= 4; fail++)
        {
            StockArrayMaterials(world, market, artisan, ArrayRules.SpiritGatherArrayName);
            Assert.Null(market.CraftArray(master, ArrayRules.SpiritGatherArrayName));
            Assert.Equal(fail, master.CraftFailsOf(ArrayRules.SpiritGatherArrayName));
            world.DrainMarketsCraftWaste();
        }
        Assert.Equal(1, CraftMasteryRules.MasteredKindCount(master, CraftMasteryRules.ArrayCategory));
        StockArrayMaterials(world, market, artisan, ArrayRules.SpiritGatherArrayName);
        Assert.NotNull(market.CraftArray(master, ArrayRules.SpiritGatherArrayName));
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(master, ArrayRules.SpiritGatherArrayName)); // 折扣只看同门其他阵

        // 护山阵：原 4 败 → 同门已掌握聚灵阵一种，只须 3 败
        Assert.Equal(3, CraftMasteryRules.RequiredFailsFor(master, ArrayRules.GuardArrayName));
        for (var fail = 1; fail <= 3; fail++)
        {
            StockArrayMaterials(world, market, artisan, ArrayRules.GuardArrayName);
            Assert.Null(market.CraftArray(master, ArrayRules.GuardArrayName));
            Assert.Equal(fail, master.CraftFailsOf(ArrayRules.GuardArrayName));
            world.DrainMarketsCraftWaste();
        }
        StockArrayMaterials(world, market, artisan, ArrayRules.GuardArrayName);
        var guard = market.CraftArray(master, ArrayRules.GuardArrayName);
        Assert.NotNull(guard); // 第 4 炉成阵（仅 3 败）
        Assert.Equal(3, master.CraftFailsOf(ArrayRules.GuardArrayName));
        Assert.Equal(2, CraftMasteryRules.MasteredKindCount(master, CraftMasteryRules.ArrayCategory));

        // 跨门不串：阵法师不享器坊折扣
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(master, "符笔"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
