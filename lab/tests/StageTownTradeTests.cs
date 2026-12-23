using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」镇·一/镇·二验收（DESIGN.md 2.16——一条规则一组单元测试）：
///   镇·一【镇长名分】：位子自带（谁都可以当，与村长同构）；镇长的市随位开；
///   决斗易主名分种类不变（换的是人，不是座）。
///   镇·二【上行交易】：镇长的市向村长的市收货——货上行、石下行，两笔对价同刻皆平；
///   收货价 2 石/缕（镇加价收货，转手有利差）；一船至多 300 缕；双钳（村市的货、镇的石）；
///   位子不在则市不开、交易不成；账平（粮仓计入审计——坊市本质是修士）。
/// </summary>
public class StageTownTradeTests
{
    [Fact]
    public void 镇一_自立即刻生效_与村长同构_市随位开()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var mortal = world.BirthMortal("柳临渊"); // 位子不认实力只认口气

        var seat = world.ClaimMayor("临江镇", mortal);

        Assert.Equal(ChiefKind.TownMayor, seat.Kind);
        Assert.True(world.Registry.IsChief("临江镇", mortal.Id));
        Assert.Equal(mortal.Id, world.Registry.ChiefOf("临江镇"));
        Assert.NotNull(world.MarketOf("临江镇"));           // 镇长的市随位开
        Assert.Single(world.DequeueEvents().OfType<MayorClaimed>());
    }

    [Fact]
    public void 镇一_决斗易主_名分种类不变()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(11));
        var mayor = world.BirthMortal("柳临渊");
        var challenger = world.BirthMortal("武大器");
        world.ClaimMayor("临江镇", mayor);
        world.EndowForTest(challenger, 500); // 挑战者必胜

        world.ChallengeChief("临江镇", challenger, mayor);

        Assert.True(world.Registry.IsChief("临江镇", challenger.Id));
        Assert.Equal(ChiefKind.TownMayor, world.Registry.SeatOf("临江镇").Kind); // 换的是人，不是座
        Assert.NotNull(world.MarketOf("临江镇"));                                // 市随位易手照开
    }

    /// <summary>造局用：白送入仓（stonesPerStrand=0 时 SellGoods 不收货——测试直接走 DonateGoodsForTest）。</summary>
    private static void StockGranary(ChiefMarket market, Cultivator farmer, long strands)
    {
        farmer.Spend(Qi.Of(strands));
        market.DonateGoodsForTest(Qi.Of(strands));
    }

    [Fact]
    public void 镇二_上行交易_货上行石下行_两笔对价皆平()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(13));
        var villageChief = world.BirthMortal("陈守拙");
        var mayor = world.BirthMortal("柳临渊");
        world.ClaimChief("青禾村", villageChief);
        world.ClaimMayor("临江镇", mayor);
        var villageMarket = world.MarketOf("青禾村")!;
        var townMarket = world.MarketOf("临江镇")!;
        // 村市有货：村民卖粮 100 缕入仓（政·三既有账）；镇市有钱：镇长的库存 600 石（政·五攒下）
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 100);
        villageMarket.ReceiveStonesForTest(100);          // 村长多年攒下的钱袋（枚数账体外入石）
        var (r, _) = villageMarket.SellGoods(farmer, Qi.Of(100), stonesPerStrand: 1);
        Assert.Equal(100, r.Strands);
        Assert.Equal(0, farmer.Qi.Strands);
        townMarket.ReceiveStonesForTest(600);             // 镇长攒下的家底（体外入石——造局）

        var (goods, stones) = world.TownBuysFromVillage("临江镇", "青禾村");

        Assert.Equal(100, goods.Strands);                 // 村市的货全收（100 < 300 一船之量）
        Assert.Equal(200, stones);                        // 收货价 2 石/缕——对价下行
        Assert.Equal(0, villageMarket.Granary.Strands);   // 货出清
        Assert.Equal(400, townMarket.StoneStock);         // 镇长库存 600 − 200 付清
        Assert.Equal(200, villageMarket.StoneStock);      // 村市：100（钱袋）−100（付农夫）＋200（卖镇对价）
        Assert.Equal(100, townMarket.Granary.Strands);    // 货入镇的粮仓
        var settled = Assert.Single(world.DequeueEvents().OfType<TownTradeSettled>());
        Assert.Equal("临江镇", settled.TownLocation);
        Assert.Equal("青禾村", settled.VillageLocation);
        Assert.True(world.Audit().Passed);                // 恒等式平（粮仓皆计入审计）
    }

    [Fact]
    public void 镇二_一船之量_超出部分留村市()
    {
        var rules = TownMarketRules.Standard; // 300 缕/船
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(17));
        var villageChief = world.BirthMortal("陈守拙");
        var mayor = world.BirthMortal("柳临渊");
        world.ClaimChief("青禾村", villageChief);
        world.ClaimMayor("临江镇", mayor);
        var villageMarket = world.MarketOf("青禾村")!;
        var townMarket = world.MarketOf("临江镇")!;
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 500);
        StockGranary(villageMarket, farmer, 500); // 白送入仓（只造局）
        townMarket.ReceiveStonesForTest(10_000);                          // 镇长的钱袋充足

        var (goods, stones) = world.TownBuysFromVillage("临江镇", "青禾村", rules);

        Assert.Equal(rules.TradeCapacityStrands, goods.Strands);          // 一船之量
        Assert.Equal(rules.TradeCapacityStrands * rules.BuyPriceStonesPerStrand, stones);
        Assert.Equal(200, villageMarket.Granary.Strands);                 // 余货还在村市（下一船）
    }

    [Fact]
    public void 镇二_镇石不足_按石钳收()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(19));
        var villageChief = world.BirthMortal("陈守拙");
        var mayor = world.BirthMortal("柳临渊");
        world.ClaimChief("青禾村", villageChief);
        world.ClaimMayor("临江镇", mayor);
        var villageMarket = world.MarketOf("青禾村")!;
        var townMarket = world.MarketOf("临江镇")!;
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 500);
        StockGranary(villageMarket, farmer, 500);
        townMarket.ReceiveStonesForTest(100); // 只够收 50 缕（2 石/缕）

        var (goods, stones) = world.TownBuysFromVillage("临江镇", "青禾村");

        Assert.Equal(50, goods.Strands);                  // 石钳先到
        Assert.Equal(100, stones);                        // 钱袋付空
        Assert.Equal(0, townMarket.StoneStock);
        Assert.Equal(450, villageMarket.Granary.Strands); // 余货欠着（赊账留白——后续规则）
    }

    [Fact]
    public void 镇二_位子不在则交易不成()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(23));
        var villageChief = world.BirthMortal("陈守拙");
        world.ClaimChief("青禾村", villageChief);
        var villageMarket = world.MarketOf("青禾村")!;
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 100);
        StockGranary(villageMarket, farmer, 100);

        // 镇长的位子空着——市不开、交易不成
        Assert.Null(world.MarketOf("临江镇"));
        Assert.Throws<InvalidOperationException>(() => world.TownBuysFromVillage("临江镇", "青禾村"));
        Assert.Equal(100, villageMarket.Granary.Strands); // 货原地不动

        // 镇长自立后同一笔交易就能成
        var mayor = world.BirthMortal("柳临渊");
        world.ClaimMayor("临江镇", mayor);
        world.MarketOf("临江镇")!.ReceiveStonesForTest(1_000);
        var (goods, _) = world.TownBuysFromVillage("临江镇", "青禾村");
        Assert.Equal(100, goods.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 市一_自立即刻生效_与村长镇长同构_市随位开()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(17));
        var mortal = world.BirthMortal("云无心"); // 位子不认实力只认口气

        var seat = world.ClaimCityLord("云都", mortal);

        Assert.Equal(ChiefKind.CityLord, seat.Kind);
        Assert.True(world.Registry.IsChief("云都", mortal.Id));
        Assert.Equal(mortal.Id, world.Registry.ChiefOf("云都"));
        Assert.NotNull(world.MarketOf("云都"));           // 市长的市随位开
        Assert.Single(world.DequeueEvents().OfType<CityLordClaimed>());
    }

    [Fact]
    public void 市二_镇到市上行_货上行石下行_两笔对价皆平()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(19));
        var mayor = world.BirthMortal("柳临渊");
        var lord = world.BirthMortal("云无心");
        world.ClaimMayor("临江镇", mayor);
        world.ClaimCityLord("云都", lord);
        var townMarket = world.MarketOf("临江镇")!;
        var cityMarket = world.MarketOf("云都")!;

        // 镇市有货（村民卖粮 300 缕入仓）；市市有钱（市长库存 600 石）
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 300);
        StockGranary(townMarket, farmer, 300);
        cityMarket.ReceiveStonesForTest(600);

        var (goods, stones) = world.CityBuysFromTown("云都", "临江镇");

        Assert.Equal(300, goods.Strands);                 // 一船 300 缕（镇市货钳）
        Assert.Equal(600, stones);                        // 2 石/缕 × 300（同镇型——差价待拍板可调）
        Assert.Equal(0, townMarket.Granary.Strands);      // 货出镇市
        Assert.Equal(300, cityMarket.Granary.Strands);    // 货入市市粮仓（货上行）
        Assert.Equal(600, townMarket.StoneStock);         // 对价石入镇市库存（石下行）
        Assert.Equal(0, cityMarket.StoneStock);
        var settled = world.DequeueEvents().OfType<CityTradeSettled>().Single();
        Assert.Equal("云都", settled.CityLocation);
        Assert.Equal("临江镇", settled.TownLocation);
        Assert.True(world.Audit().Passed);                // 粮仓计入审计（坊市本质是修士）
    }

    [Fact]
    public void 市二_位子不在则市不开_交易不成()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(29));
        var mayor = world.BirthMortal("柳临渊");
        world.ClaimMayor("临江镇", mayor);
        var townMarket = world.MarketOf("临江镇")!;
        var farmer = world.BirthMortal("孟小楼");
        world.EndowForTest(farmer, 300);
        StockGranary(townMarket, farmer, 300);            // 镇市有货

        // 市长的位子空着——市不开、船不启
        Assert.Null(world.MarketOf("云都"));
        Assert.Throws<InvalidOperationException>(() => world.CityBuysFromTown("云都", "临江镇"));
        Assert.Equal(300, townMarket.Granary.Strands);    // 货原地不动（没有赊账——不欠不损）

        // 市长自立后同一笔交易就能成
        var lord = world.BirthMortal("云无心");
        world.ClaimCityLord("云都", lord);
        world.MarketOf("云都")!.ReceiveStonesForTest(600);
        var (goods, stones) = world.CityBuysFromTown("云都", "临江镇");
        Assert.Equal(300, goods.Strands);
        Assert.Equal(600, stones);
        Assert.True(world.Audit().Passed);
    }
}
