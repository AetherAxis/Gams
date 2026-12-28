using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 2026-12-24 拍板：
///   一、**1 块灵晶含灵气 1**（1 灵晶＝1 灵气）——品种平价即含灵气数，整枚结算下价差拉开
///      （纳气丹 300 灵晶；百工器符 306~2346）；
///   二、**劫修**——买卖成交者被劫修盯上（买卖标记同息有效），实力高者胜（无骰）；
///      败者身死、只夺储物袋（灵晶/丹药），不夺功法/田/修为；劫修失手则苦主反夺其袋；账恒平。
///   三、**万魂幡（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）**——
///      入百工谱八方（四阶法器·2400 缕守恒·6240 灵晶）；劫修持幡杀生摄魂一（残灵 50 入幡），
///      首例摄魂自悟鬼修诀，炼魂全额入体；幡身与魂魄占盘计入恒等式。
/// </summary>
public class StageRobberyTests
{
    private static WildsWorld NewWorld(ulong seed = 7)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    private static Cultivator NewMan(WildsWorld world, string name)
        => world.BirthMortal(name, "旷野", new SpiritRoot("凡品灵根", 1.0, 34));

    [Fact]
    public void 灵晶含灵气一_各品种平价即含灵气数_价差拉开()
    {
        Assert.Equal(1, WildsWorld.StoneSealedQi);
        Assert.Equal(1, MineRules.Standard.StoneSealedQi);
        Assert.Equal(1, AlchemyRules.Standard.StoneSealedQi);

        // 所有品种：一单位平价灵晶数 == 单位含灵气数（1 灵晶＝1 灵气，无折算缩尺）
        foreach (var u in GoodCatalog.All)
            Assert.Equal(u.QiPerUnit, GoodCatalog.ParityStonesPerUnit(u.Crop));

        // 原料平价拉开层次（wiki 镜像）：铁矿石 60 / 灵米 100 / 灵鱼肉 100 / 妖兽血 100 / 兽骨 120 / 灵铁矿 120 / 妖筋 180 / 赤铜矿 180 / 火狐皮 240 / 赤阳果 300 / 玄银矿 300 / 紫髓芝 450 / 蛟龙皮 480 / 妖丹T1~T4 150/300/450/600（跟兽走） / 玉髓莲 600
        Assert.Equal(60, GoodCatalog.ParityStonesPerUnit("铁矿石"));
        Assert.Equal(100, GoodCatalog.ParityStonesPerUnit("灵米"));
        Assert.Equal(100, GoodCatalog.ParityStonesPerUnit("灵鱼肉"));
        Assert.Equal(120, GoodCatalog.ParityStonesPerUnit("兽骨"));
        Assert.Equal(180, GoodCatalog.ParityStonesPerUnit("妖筋"));
        Assert.Equal(240, GoodCatalog.ParityStonesPerUnit("火狐皮"));
        Assert.Equal(300, GoodCatalog.ParityStonesPerUnit("玄银矿"));
        Assert.Equal(480, GoodCatalog.ParityStonesPerUnit("蛟龙皮"));
        Assert.Equal(150, GoodCatalog.ParityStonesPerUnit("妖丹T1"));
        Assert.Equal(300, GoodCatalog.ParityStonesPerUnit("妖丹T2"));
        Assert.Equal(450, GoodCatalog.ParityStonesPerUnit("妖丹T3"));
        Assert.Equal(600, GoodCatalog.ParityStonesPerUnit("妖丹T4"));
        Assert.Equal(360, GoodCatalog.ParityStonesPerUnit("铁背猪皮"));

        // 丹价：蕴灵×1.5（1 灵晶＝1 灵气，四舍六入五成双）——纳气丹 200×1.5＝300 灵晶
        var r = AlchemyRules.Standard;
        Assert.Equal(300, ChiefMarket.PillPrice(r, new Pill("纳气丹", Qi.Of(200), 0)));
        // 百工成品按阶溢价（70/90/120/160%）：符笔 180×1.7＝306 · 青锋剑 600×1.7＝1020 · 护山阵 1380×1.7＝2346
        Assert.Equal(306, CraftCatalog.PriceOf(CraftCatalog.Of("符笔")!, 180));
        Assert.Equal(1020, CraftCatalog.PriceOf(CraftCatalog.Of("青锋剑")!, 600));
        Assert.Equal(2346, CraftCatalog.PriceOf(CraftCatalog.Of("护山阵")!, 1380));
    }

    [Fact]
    public void 劫修_得手_只夺储物袋_不夺田_灵气修为归天_账平()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var robber = NewMan(world, "劫修");
        var victim = NewMan(world, "苦主");
        world.EndowForTest(robber, 800);
        world.EndowForTest(victim, 300);
        world.MintStonesForTest(victim, 37);       // 苦主随身 37 灵晶（封灵自钱包）
        Assert.Equal(100, plot.Plant(victim, Qi.Of(100)).Strands); // 苦主占一块田；余气 200
        var walletBefore = world.WalletBalance.Strands;

        var result = world.Ambush(robber, victim);

        Assert.True(result.Resolved);
        Assert.True(result.RobberWon);
        Assert.Equal(37, result.StonesLooted);
        Assert.Equal(37, robber.Stones);                         // 劫修夺袋得灵晶
        Assert.False(world.Cultivators.Contains(victim));        // 败者身死
        Assert.Null(plot.Holder);                                // 不夺田——人死田归无主池
        Assert.Empty(plot.DequeueEvents().OfType<PlotSeized>());
        Assert.Equal(walletBefore + 200, world.WalletBalance.Strands); // 败者灵气修为归天（200 为田里种苗，不入此）
        Assert.Empty(world.GroundBags);
        var ev = Assert.Single(world.DequeueEvents().OfType<RobberyResolved>());
        Assert.Equal(robber.Id, ev.RobberId);
        Assert.Equal(victim.Id, ev.VictimId);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 劫修_失手_苦主反杀夺劫修袋_账平()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var robber = NewMan(world, "弱劫修");
        var victim = NewMan(world, "强苦主");
        world.EndowForTest(robber, 100);
        world.EndowForTest(victim, 900);
        world.MintStonesForTest(robber, 23);       // 劫修袋中 23 灵晶
        world.MintStonesForTest(victim, 11);       // 苦主随身 11 灵晶

        var result = world.Ambush(robber, victim);

        Assert.True(result.Resolved);
        Assert.False(result.RobberWon);
        Assert.Equal(23, result.StonesLooted);                   // 苦主拾走劫修袋
        Assert.True(world.Cultivators.Contains(victim));
        Assert.False(world.Cultivators.Contains(robber));
        Assert.Equal(34, victim.Stones);                         // 原有 11 ＋ 劫修袋 23
        Assert.Equal(0, robber.Stones);
        Assert.Empty(world.GroundBags);
        var ev = Assert.Single(world.DequeueEvents().OfType<RobberyResolved>());
        Assert.False(ev.RobberWon);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 买卖标记_成交双方记LastTradeAge_过息失效()
    {
        var world = NewWorld();
        var market = world.OpenMarket("旷野");
        var seller = NewMan(world, "卖方");
        var buyer = NewMan(world, "买方");
        world.EndowForTest(seller, 200);
        world.MintStonesForTest(buyer, 200);
        Assert.Equal(-1, seller.LastTradeAge);
        Assert.Equal(-1, buyer.LastTradeAge);

        world.PlaceSellOrderInUnits(market, seller, 1, "纳气丹"); // 挂卖单（纯意向）
        Assert.Equal(-1, seller.LastTradeAge);                   // 只挂单未成交——不算买卖
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "纳气丹");
        Assert.Equal(1, bought);
        Assert.Equal(200, spent);
        Assert.Equal(seller.AgeInTicks, seller.LastTradeAge);    // 成交双方同息标记
        Assert.Equal(buyer.AgeInTicks, buyer.LastTradeAge);

        world.EvolveOneTick();                                   // 过一息——旧买卖不再是「本息刚成交」
        Assert.NotEqual(seller.AgeInTicks, seller.LastTradeAge);
        Assert.NotEqual(buyer.AgeInTicks, buyer.LastTradeAge);

        // 买丹同样标记买家（纳气丹是公开方——无需诀；原料来路自钱包）
        var donor = NewMan(world, "捐客");
        world.EndowForTest(donor, 200);
        donor.Spend(Qi.Of(200));
        market.DonateGoodsForTest(Qi.Of(100), "灵米");
        market.DonateGoodsForTest(Qi.Of(100), "灵鱼肉");
        seller.MasterCraftForTest("纳气丹");           // 造局掌握（九拍手艺律）
        Assert.NotNull(market.CraftPill(seller, "纳气丹"));
        var pillBuyer = NewMan(world, "丹客");
        world.MintStonesForTest(pillBuyer, 300);
        Assert.NotNull(market.BuyPill(pillBuyer, "纳气丹"));
        Assert.Equal(pillBuyer.AgeInTicks, pillBuyer.LastTradeAge);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
