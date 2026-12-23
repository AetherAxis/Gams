using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」镇·炼制/修士·丹药验收（DESIGN.md 修士章「筑基灵药三味」＋「丹药与灵气来源」）：
///   镇·炼制【三味合炼】：一味难成丹，三味齐才成丹；合炼守恒——丹蕴灵＝三味蕴灵之和
///   （加工不增一缕：丹是包装，附加值在形态不在灵气）；丹价＝蕴灵平价折石×(1＋溢价)。
///   修士·丹药【生药与丹】：直接服用生药**慢而半损**（余缕吃时当场散佚归天，转化份额
///   蕴藏两年才化——最初期有点用，正路是卖给镇里合炼）；吃丹**一年炼化、全额到账**
///   （药力蕴藏占盘不计战力——破境吃丹的硬前置由此铺路，境界天梯挂修炼章）。
///   品种分仓：三村三味（青禾·碧穗参/柳溪·垂柳芝/清泉·寒泉莲）各自成仓、一船一味。
/// </summary>
public class StageAlchemyTests
{
    /// <summary>造局：三味入仓合炼一粒筑基丹（默认价目——三味各 100 缕）。
    /// 来路要正：自钱包注入捐客，Spend 出来再入仓——灵气账守恒。</summary>
    private static Pill CraftOne(WildsWorld world, ChiefMarket market)
    {
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 300);
        donor.Spend(Qi.Of(300));
        market.DonateGoodsForTest(Qi.Of(100), "碧穗参");
        market.DonateGoodsForTest(Qi.Of(100), "垂柳芝");
        market.DonateGoodsForTest(Qi.Of(100), "寒泉莲");
        return market.CraftPill()!;
    }

    [Fact]
    public void 炼一_三味合炼_蕴灵守恒_缺一味不成丹()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(41));
        var chiefA = world.BirthMortal("陈守拙");
        var chiefB = world.BirthMortal("柳青芜");
        var chiefC = world.BirthMortal("泉一泓");
        var mayor = world.BirthMortal("丹霞子"); // 丹霞镇——炼制丹符之地
        world.ClaimChief("青禾村", chiefA);
        world.ClaimChief("柳溪村", chiefB);
        world.ClaimChief("清泉村", chiefC);
        world.ClaimMayor("丹霞镇", mayor);
        var marketA = world.MarketOf("青禾村")!;
        var marketB = world.MarketOf("柳溪村")!;
        var marketC = world.MarketOf("清泉村")!;
        var townMarket = world.MarketOf("丹霞镇")!;
        townMarket.ReceiveStonesForTest(10_000); // 镇长的家底（造局）

        // 三村农人各卖一味（分仓收货——品种是地点的第二层禀赋）
        var farmerA = world.BirthMortal("孟小楼");
        world.EndowForTest(farmerA, 100);
        marketA.ReceiveStonesForTest(100);
        Assert.Equal(100, marketA.SellGoods(farmerA, Qi.Of(100), 1, "碧穗参").Received.Strands);
        var farmerB = world.BirthMortal("柳下客");
        world.EndowForTest(farmerB, 100);
        marketB.ReceiveStonesForTest(100);
        Assert.Equal(100, marketB.SellGoods(farmerB, Qi.Of(100), 1, "垂柳芝").Received.Strands);
        var farmerC = world.BirthMortal("泉边人");
        world.EndowForTest(farmerC, 100);
        marketC.ReceiveStonesForTest(100);
        Assert.Equal(100, marketC.SellGoods(farmerC, Qi.Of(100), 1, "寒泉莲").Received.Strands);
        Assert.Equal(100, marketA.GranaryOf("碧穗参").Strands); // 三味各自成仓

        // 三船上行（一船一味——合炼的料按味到货）
        Assert.Equal(100, world.TownBuysFromVillage("丹霞镇", "青禾村", null, "碧穗参").Goods.Strands);
        Assert.Equal(100, world.TownBuysFromVillage("丹霞镇", "柳溪村", null, "垂柳芝").Goods.Strands);
        Assert.Equal(100, world.TownBuysFromVillage("丹霞镇", "清泉村", null, "寒泉莲").Goods.Strands);
        Assert.Equal(0, marketA.GranaryOf("碧穗参").Strands);   // 药出村市
        Assert.Equal(100, townMarket.GranaryOf("碧穗参").Strands);

        // 合炼：三味各扣一料，一粒筑基丹
        var pill = townMarket.CraftPill();
        Assert.NotNull(pill);
        Assert.Equal("筑基丹", pill!.Name);
        Assert.Equal(300, pill.Qi.Strands);                  // 三味之和——加工守恒不增一缕
        Assert.Equal(0, townMarket.Granary.Strands);         // 三味扣净
        Assert.Single(townMarket.PillShelf);                 // 上架待售
        Assert.Equal(1, townMarket.PillsCraftedTotal);
        Assert.True(world.Audit().Passed);                   // 丹架计入市持有（坊市本质是修士）

        // 缺一味不成丹（一味难成丹——药村三味分流各地的意义）
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 200);
        donor.Spend(Qi.Of(200));
        townMarket.DonateGoodsForTest(Qi.Of(100), "碧穗参");
        townMarket.DonateGoodsForTest(Qi.Of(100), "垂柳芝");
        Assert.Null(townMarket.CraftPill());                 // 寒泉莲缺——不成丹
        Assert.Equal(200, townMarket.Granary.Strands);       // 原料还在仓里
        Assert.Equal(1, townMarket.PillsCraftedTotal);       // 没多炼出一粒
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 炼二_买丹_灵石对价_丹易主修士()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(43));
        var mayor = world.BirthMortal("丹霞子");
        world.ClaimMayor("丹霞镇", mayor);
        var townMarket = world.MarketOf("丹霞镇")!;
        CraftOne(world, townMarket); // 架上一粒筑基丹（蕴灵 300）

        var buyer = world.BirthMortal("孟小楼");
        buyer.ReceiveStones(4); // 平价 3 石 × 1.5 溢价 ＝ 4.5 → 整枚抹零 4 石
        var bought = townMarket.BuyPill(buyer, "筑基丹");

        Assert.NotNull(bought);
        Assert.Equal(0, buyer.Stones);                     // 4 石整付
        Assert.Single(buyer.Pills);                        // 丹易主——修士随身携带
        Assert.Equal("筑基丹", buyer.Pills[0].Name);
        Assert.Empty(townMarket.PillShelf);                // 架上出清
        Assert.Equal(4, townMarket.StoneStock);            // 丹钱入镇市
        Assert.True(world.Audit().Passed);                 // 丹从市架到人袋——持有合计不变

        // 无此丹或石不足：整笔不成（丹留架上）
        CraftOne(world, townMarket);
        var poor = world.BirthMortal("穷小子");
        poor.ReceiveStones(3); // 差一石
        Assert.Null(townMarket.BuyPill(poor, "九转金丹")); // 架上无此丹
        Assert.Null(townMarket.BuyPill(poor, "筑基丹"));   // 3 < 4 石不足
        Assert.Equal(3, poor.Stones);                      // 分文未动
        Assert.Single(townMarket.PillShelf);               // 丹还在架上
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 药一_吃丹蕴藏_一年炼化期满_全额到账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(47));
        var mortal = world.BirthMortal("孟小楼");
        world.EndowForTest(mortal, 400);
        mortal.Spend(Qi.Of(300)); // 造局来路：随身灵气让位给丹（账才平——丹不凭空生）
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300)));
        Assert.Equal(100, mortal.Qi.Strands);
        Assert.True(world.Audit().Passed);                 // 丹蕴灵占盘（载体）

        var eaten = mortal.EatPill(mortal.Pills[0], 12);   // 服丹闭关：一年炼化期

        Assert.Equal(300, eaten.Strands);                  // 入账全额蕴藏——合炼装进易吸收的形态
        Assert.Equal(100, mortal.Qi.Strands);              // 药力未化——可用灵气分毫未涨
        Assert.Equal(300, mortal.Digesting.Strands);       // 蕴藏在体（占盘不计战力）
        Assert.Empty(mortal.Pills);                        // 吃完丹格空（入口不退）
        Assert.True(world.Audit().Passed);

        for (var i = 0; i < 11; i++) { mortal.AgeOneTick(); mortal.TickDigest(); }
        Assert.Equal(100, mortal.Qi.Strands);              // 一年未满——还在闭关
        Assert.Equal(300, mortal.Digesting.Strands);

        mortal.AgeOneTick();
        var settled = mortal.TickDigest();                 // 第 12 息：炼化期满

        Assert.Equal(300, settled.Strands);                // 到账额（世界时序同刻发事件）
        Assert.Equal(400, mortal.Qi.Strands);              // 全额到账：100 ＋ 300（一分不损）
        Assert.Equal(0, mortal.Digesting.Strands);         // 蕴藏清空
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 药一_吃生药_吃时散半归天_两年炼化半额到账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(53));
        var mortal = world.BirthMortal("孟小楼");
        world.EndowForTest(mortal, 100);
        var walletBefore = world.WalletBalance.Strands;

        var (ingested, wasted) = world.EatRawHerb(mortal, Qi.Of(100), 50);

        Assert.Equal(50, ingested.Strands);                          // 转化率 50%——半额蕴藏
        Assert.Equal(50, wasted.Strands);                            // 余缕吃时当场散
        Assert.Equal(0, mortal.Qi.Strands);                          // 100 − 100，药力未化
        Assert.Equal(50, mortal.Digesting.Strands);                  // 生药难化——蕴藏在体
        Assert.Equal(walletBefore + 50, world.WalletBalance.Strands); // 散佚归还天地钱包
        Assert.True(world.Audit().Passed);                           // 一缕不灭——只是人亏了

        for (var i = 0; i < 24; i++) { mortal.AgeOneTick(); mortal.TickDigest(); } // 两年炼化期满

        Assert.Equal(50, mortal.Qi.Strands);                         // 半额到账
        Assert.Equal(0, mortal.Digesting.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 药二_三村三味分流_各田只长一味()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plotA = new FarmPlot(FarmRules.Standard, wallet, "青禾村灵田", null, "碧穗参");
        var plotB = new FarmPlot(FarmRules.Standard, wallet, "柳溪村灵田", null, "垂柳芝");
        var plotC = new FarmPlot(FarmRules.Standard, wallet, "清泉村灵田", null, "寒泉莲");
        Assert.Equal("碧穗参", plotA.Crop); // 地点第二层禀赋：一块田只长这一味
        Assert.Equal("垂柳芝", plotB.Crop);
        Assert.Equal("寒泉莲", plotC.Crop);

        var farmerA = new Cultivator(new CultivatorId(1), "孟小楼",
            new SpiritRoot("凡品灵根", 1.0, 34), 960);
        wallet.Withdraw(Qi.Of(100));
        farmerA.Receive(Qi.Of(100));
        plotA.Plant(farmerA, Qi.Of(100));
        for (var t = 0; t < 12; t++) plotA.EvolveOneTick();
        plotA.HarvestAll(farmerA);

        var events = plotA.DequeueEvents();
        var planted = events.OfType<FarmCropPlanted>().Single();
        var harvested = events.OfType<FarmCropHarvested>().Single();
        Assert.Equal("碧穗参", planted.Crop);   // 播种收割账上皆带品种
        Assert.Equal("碧穗参", harvested.Crop);
        Assert.True(plotA.Audit(Qi.Of(10_000), farmerA).Passed);
    }
}
