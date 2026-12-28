using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 四艺规模效应验收（2026-12-26 拍板）：
///   • 万魂幡造幡免败（mastery 0）——炼成一次即掌握器门一种；
///   • 同门每掌握一种，下一方所需失败次数减 1（floor 0）；炼丹只熟练炼丹、炼器只熟练炼器、
///     制符只熟练制符、阵法只熟练阵法；跨门不串；
///   • 0 败方须真炼成过才计作已掌握种类（用幡失败账不冒充造幡掌握）。
/// </summary>
public class StageCraftMasteryTests
{
    private static WildsWorld NewWorld(ulong seed)
        => new(WildsRules.Standard, Qi.Of(100_000), new SeededRng(seed));

    private static void Donate(WildsWorld world, ChiefMarket market, Cultivator donor, string crop, long qi)
    {
        world.EndowForTest(donor, qi);
        donor.Spend(Qi.Of(qi));
        market.DonateGoodsForTest(Qi.Of(qi), crop);
    }

    [Fact]
    public void 万魂幡_造幡免败_无失败一次炼成_炼成即掌握器门一种_账平()
    {
        Assert.Equal(0, ContentPack.MasteryOf(SoulRules.BannerName));

        var world = NewWorld(91);
        var market = world.OpenMarket("聚居地");
        var artisan = world.BirthMortal("器师");
        var donor = world.BirthMortal("捐客");
        var recipe = CraftCatalog.Of(SoulRules.BannerName)!;
        foreach (var ing in recipe.Ingredients)
            Donate(world, market, donor, ing.Crop, GoodCatalog.QiFor(ing.Crop, ing.Units));

        // 未炼成前：0 败方不白送同门折扣
        Assert.Equal(0, CraftMasteryRules.MasteredKindCount(artisan, CraftMasteryRules.ArtifactCategory));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, "符笔"));
        Assert.Equal(0, CraftMasteryRules.RequiredFailsFor(artisan, SoulRules.BannerName));

        var made = market.CraftGood(artisan, SoulRules.BannerName);
        Assert.NotNull(made);
        Assert.Equal(2400, made!.Qi.Strands);
        Assert.Equal(0, artisan.CraftFailsOf(SoulRules.BannerName)); // 造幡全程无败
        Assert.Equal(6240, made.AskPrice);                           // 挂价＝原料 2400＋工费 3840
        Assert.Equal(0, artisan.Stones);                             // 纯交易场所——成交时工费才归器师
        var buyer = world.BirthMortal("买幡人");
        world.MintStonesForTest(buyer, 6240);
        Assert.NotNull(market.BuyPill(buyer, SoulRules.BannerName));
        Assert.Equal(3840, artisan.Stones);                          // 买家付的 6240：工费 3840 归器师
        Assert.Equal(1, CraftMasteryRules.MasteredKindCount(artisan, CraftMasteryRules.ArtifactCategory));

        // 同门下一方少败一次：符笔 2→1；青锋剑/阵旗/阵盘 3→2
        Assert.Equal(1, CraftMasteryRules.RequiredFailsFor(artisan, "符笔"));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, "青锋剑"));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, ArrayRules.FlagName));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, ArrayRules.PlateName));

        // 跨门不串：丹/符/阵门槛照旧（引气丹 2026-12-28 拍板加难——试错 2 败→3 败）
        Assert.Equal(3, CraftMasteryRules.RequiredFailsFor(artisan, "引气丹"));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, "火球符"));
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(artisan, ArrayRules.GuardArrayName));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 器门_万魂幡免败起步_掌握种类越多下一方越省败_折扣下限为零_账平()
    {
        var world = NewWorld(92);
        var market = world.OpenMarket("聚居地");
        var artisan = world.BirthMortal("器师");
        var donor = world.BirthMortal("捐客");

        // 第 1 种：万魂幡（0 败炼成）
        var bannerRecipe = CraftCatalog.Of(SoulRules.BannerName)!;
        foreach (var ing in bannerRecipe.Ingredients)
            Donate(world, market, donor, ing.Crop, GoodCatalog.QiFor(ing.Crop, ing.Units));
        Assert.NotNull(market.CraftGood(artisan, SoulRules.BannerName));

        // 第 2 种：符笔原需 2 败——器门已掌握 1 种，只需 1 败
        Assert.Equal(1, CraftMasteryRules.RequiredFailsFor(artisan, "符笔"));
        Donate(world, market, donor, "妖筋", 2 * GoodCatalog.QiFor("妖筋", 1));
        Assert.Null(market.CraftGood(artisan, "符笔"));
        Assert.Equal(1, artisan.CraftFailsOf("符笔"));
        Assert.NotNull(market.CraftGood(artisan, "符笔")); // 第 2 炉成笔（仅 1 败）
        Assert.Equal(2, CraftMasteryRules.MasteredKindCount(artisan, CraftMasteryRules.ArtifactCategory));

        // 符笔只败 1 次仍算掌握：青锋剑 3−2＝1 败
        Assert.Equal(1, CraftMasteryRules.RequiredFailsFor(artisan, "青锋剑"));
        Donate(world, market, donor, "铁矿石", 20 * GoodCatalog.QiFor("铁矿石", 1));
        Assert.Null(market.CraftGood(artisan, "青锋剑"));
        Assert.Equal(1, artisan.CraftFailsOf("青锋剑"));
        Assert.NotNull(market.CraftGood(artisan, "青锋剑"));
        Assert.Equal(3, CraftMasteryRules.MasteredKindCount(artisan, CraftMasteryRules.ArtifactCategory));

        // 已掌握 3 种：阵旗 3−3＝0 败——上手即成一杆（不再烧料）
        Assert.Equal(0, CraftMasteryRules.RequiredFailsFor(artisan, ArrayRules.FlagName));
        Donate(world, market, donor, "兽骨", 2 * GoodCatalog.QiFor("兽骨", 1));
        Donate(world, market, donor, "灵铁矿", GoodCatalog.QiFor("灵铁矿", 1));
        Assert.NotNull(market.CraftGood(artisan, ArrayRules.FlagName));
        Assert.Equal(0, artisan.CraftFailsOf(ArrayRules.FlagName));
        Assert.Equal(4, CraftMasteryRules.MasteredKindCount(artisan, CraftMasteryRules.ArtifactCategory));

        // 跨门不串：仍无需炼丹/绘符/合阵的折扣（引气丹加难 3 败）
        Assert.Equal(3, CraftMasteryRules.RequiredFailsFor(artisan, "引气丹"));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(artisan, "火球符"));
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(artisan, ArrayRules.GuardArrayName));

        world.DrainMarketsCraftWaste();
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 丹门_引气丹三败掌握后凝元丹只须一败_炼成再减下一方_跨门不串_账平()
    {
        var world = NewWorld(93);
        var market = world.OpenMarket("聚居地");
        var alchemist = world.BirthMortal("丹师");
        var donor = world.BirthMortal("捐客");

        Assert.Equal(3, CraftMasteryRules.RequiredFailsFor(alchemist, "引气丹")); // 2026-12-28 拍板加难 2→3
        Donate(world, market, donor, "野粟", 12 * GoodCatalog.QiFor("野粟", 1));  // 3 败×方 4 缕＝12 份（料废归天）
        Assert.Null(market.CraftPill(alchemist, "引气丹")); // 第 1 败
        Assert.Null(market.CraftPill(alchemist, "引气丹")); // 第 2 败
        Assert.Null(market.CraftPill(alchemist, "引气丹")); // 第 3 败——满数即掌握丹门一种
        Assert.Equal(1, CraftMasteryRules.MasteredKindCount(alchemist, CraftMasteryRules.PillCategory));
        world.DrainMarketsCraftWaste();

        // 同门下一方少败一次：凝元丹原 2 败 → 1 败
        Assert.Equal(1, CraftMasteryRules.RequiredFailsFor(alchemist, "凝元丹"));
        Donate(world, market, donor, "碧穗参", 2 * GoodCatalog.QiFor("碧穗参", 1));
        Donate(world, market, donor, "灵米", 6 * GoodCatalog.QiFor("灵米", 1)); // 凝元丹辅味灵米×2：1 败×2＋成 1×2＝6 束（2026-12-27 多味化）
        Assert.Null(market.CraftPill(alchemist, "凝元丹")); // 第 1 败
        Assert.Equal(1, alchemist.CraftFailsOf("凝元丹"));
        Assert.NotNull(market.CraftPill(alchemist, "凝元丹")); // 第 2 炉成丹（仅 1 败）
        Assert.Equal(2, CraftMasteryRules.MasteredKindCount(alchemist, CraftMasteryRules.PillCategory));

        // 掌握 2 种丹方：固元丹原 3 败 → 1 败
        Assert.Equal(1, CraftMasteryRules.RequiredFailsFor(alchemist, "固元丹"));
        // 跨门不串：器/符/阵门槛纹丝不动
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(alchemist, "符笔"));
        Assert.Equal(3, CraftMasteryRules.RequiredFailsFor(alchemist, "青锋剑"));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(alchemist, "火球符"));
        Assert.Equal(4, CraftMasteryRules.RequiredFailsFor(alchemist, ArrayRules.SpiritGatherArrayName));

        world.DrainMarketsCraftWaste();
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_用幡失败账不冒充造幡掌握_不享器门折扣()
    {
        var world = NewWorld(94);
        var user = world.BirthMortal("用幡者");

        // 未炼成过万魂幡：即便有 3 次用幡失败，也不计作造幡已掌握种类
        user.RegisterCraftFail(SoulRules.BannerName);
        user.RegisterCraftFail(SoulRules.BannerName);
        user.RegisterCraftFail(SoulRules.BannerName);
        Assert.Equal(0, CraftMasteryRules.MasteredKindCount(user, CraftMasteryRules.ArtifactCategory));
        Assert.Equal(2, CraftMasteryRules.RequiredFailsFor(user, "符笔"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
