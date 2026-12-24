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
///   一、**1 块灵石含灵气 1**（1 石＝1 灵气）——品种平价即含灵气数，整枚结算下价差拉开
///      （凝元 150 石 / 固元 375 / 筑基 675 / 九转 2025；百工器符 1530~12480）；
///   二、**劫修**——买卖成交者被劫修盯上（买卖标记同息有效），实力高者胜（无骰）；
///      败者身死、只夺储物袋（灵石/丹药），不夺功法/田/修为；劫修失手则苦主反夺其袋；
///      持万魂幡的胜者劫杀摄魂一（残灵 50 入幡），首例摄魂自悟鬼修诀；账恒平。
/// </summary>
public class StageRobberyTests
{
    private static WildsWorld NewWorld(ulong seed = 7)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    private static Cultivator NewMan(WildsWorld world, string name)
        => world.BirthMortal(name, "旷野", new SpiritRoot("凡品灵根", 1.0, 34));

    [Fact]
    public void 灵石含灵气一_各品种平价即含灵气数_价差拉开()
    {
        Assert.Equal(1, WildsWorld.StoneSealedQi);
        Assert.Equal(1, MineRules.Standard.StoneSealedQi);
        Assert.Equal(1, AlchemyRules.Standard.StoneSealedQi);

        // 所有品种：一单位平价灵石数 == 单位含灵气数（1 石＝1 灵气，无折算缩尺）
        foreach (var u in GoodCatalog.All)
            Assert.Equal(u.QiPerUnit, GoodCatalog.ParityStonesPerUnit(u.Crop));

        // 原料平价拉开层次：符纸 50 / 铁矿石 60 / 碧穗参 100 / 灵墨 150 / 妖兽皮 150 / 寒泉莲 200 / 玄银矿 300 / 紫髓芝 450 / 玉髓莲 600 / 妖丹 600
        Assert.Equal(50, GoodCatalog.ParityStonesPerUnit("符纸"));
        Assert.Equal(60, GoodCatalog.ParityStonesPerUnit("铁矿石"));
        Assert.Equal(100, GoodCatalog.ParityStonesPerUnit("碧穗参"));
        Assert.Equal(150, GoodCatalog.ParityStonesPerUnit("垂柳芝"));
        Assert.Equal(150, GoodCatalog.ParityStonesPerUnit("妖兽皮"));
        Assert.Equal(200, GoodCatalog.ParityStonesPerUnit("寒泉莲"));
        Assert.Equal(300, GoodCatalog.ParityStonesPerUnit("玄银矿"));
        Assert.Equal(450, GoodCatalog.ParityStonesPerUnit("紫髓芝"));
        Assert.Equal(600, GoodCatalog.ParityStonesPerUnit("玉髓莲"));

        // 丹价：蕴灵×1.5（1 石＝1 灵气，四舍六入五成双）
        var r = AlchemyRules.Standard;
        Assert.Equal(150, ChiefMarket.PillPrice(r, new Pill("凝元丹", Qi.Of(100), 1)));
        Assert.Equal(375, ChiefMarket.PillPrice(r, new Pill("固元丹", Qi.Of(250), 2)));
        Assert.Equal(675, ChiefMarket.PillPrice(r, new Pill("筑基丹", Qi.Of(450), 3)));
        Assert.Equal(2025, ChiefMarket.PillPrice(r, new Pill("九转金丹", Qi.Of(1350), 4)));
        // 百工成品按阶溢价（70/90/120/160%），万魂幡 2400×2.6＝6240 石
        Assert.Equal(1530, CraftCatalog.PriceOf(CraftCatalog.Of("聚灵符")!, 900));
        Assert.Equal(6240, CraftCatalog.PriceOf(CraftCatalog.Of("万魂幡")!, 2400));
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
        world.MintStonesForTest(victim, 37);       // 苦主随身 37 石（封灵自钱包）
        Assert.Equal(100, plot.Plant(victim, Qi.Of(100)).Strands); // 苦主占一块田；余气 200
        var walletBefore = world.WalletBalance.Strands;

        var result = world.Ambush(robber, victim);

        Assert.True(result.Resolved);
        Assert.True(result.RobberWon);
        Assert.Equal(37, result.StonesLooted);
        Assert.Equal(37, robber.Stones);                         // 劫修夺袋得石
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
        world.MintStonesForTest(robber, 23);       // 劫修袋中 23 石
        world.MintStonesForTest(victim, 11);       // 苦主随身 11 石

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
        world.EndowForTest(seller, 450);
        world.MintStonesForTest(buyer, 450);
        Assert.Equal(-1, seller.LastTradeAge);
        Assert.Equal(-1, buyer.LastTradeAge);

        world.PlaceSellOrderInUnits(market, seller, 1, "筑基丹"); // 挂卖单（纯意向）
        Assert.Equal(-1, seller.LastTradeAge);                   // 只挂单未成交——不算买卖
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "筑基丹");
        Assert.Equal(1, bought);
        Assert.Equal(450, spent);
        Assert.Equal(seller.AgeInTicks, seller.LastTradeAge);    // 成交双方同息标记
        Assert.Equal(buyer.AgeInTicks, buyer.LastTradeAge);

        world.EvolveOneTick();                                   // 过一息——旧买卖不再是「本息刚成交」
        Assert.NotEqual(seller.AgeInTicks, seller.LastTradeAge);
        Assert.NotEqual(buyer.AgeInTicks, buyer.LastTradeAge);

        // 买丹同样标记买家（丹师需要凝元丹方；原料来路自钱包）
        var donor = NewMan(world, "捐客");
        world.EndowForTest(donor, 100);
        donor.Spend(Qi.Of(100));
        market.DonateGoodsForTest(Qi.Of(100), "碧穗参");
        world.ReceiveManual(seller, EmergenceCatalog.Tier1PillRecipe);
        Assert.NotNull(market.CraftPill(seller, "凝元丹"));
        var pillBuyer = NewMan(world, "丹客");
        world.MintStonesForTest(pillBuyer, 150);
        Assert.NotNull(market.BuyPill(pillBuyer, "凝元丹"));
        Assert.Equal(pillBuyer.AgeInTicks, pillBuyer.LastTradeAge);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 劫杀_持幡胜者摄魂一_首例自悟鬼修诀_炼魂归气_账平()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var ghost = NewMan(world, "幡主");
        var victim = NewMan(world, "亡者");
        world.EndowForTest(ghost, 500);
        world.EndowForTest(victim, 260);
        Assert.True(world.GiveSoulBanner(ghost)); // 有幡尚无鬼修诀
        Assert.False(ghost.IsGhostCultivator);
        var walletBefore = world.WalletBalance.Strands;

        var result = world.Ambush(ghost, victim);

        Assert.True(result.RobberWon);
        Assert.Equal(1, ghost.Souls);                             // 摄得一魂
        Assert.Equal(SoulRules.CarrierQiPerSoul, ghost.BannerQi.Strands); // 残灵 50 入幡
        Assert.Equal(260 - SoulRules.CarrierQiPerSoul, world.WalletBalance.Strands - walletBefore); // 余下 210 归天
        Assert.True(ghost.IsGhostCultivator);                     // 首例摄魂自悟鬼修诀
        var events = world.DequeueEvents();
        Assert.Single(events.OfType<SoulCaptured>());
        var emerged = Assert.Single(events.OfType<KnowledgeEmerged>());
        Assert.Equal(EmergenceCatalog.GhostManualName, emerged.ManualName);

        var refined = world.RefineSoul(ghost);                    // 炼魂：残灵全额入体（不增一缕）
        Assert.Equal(50, refined.Strands);
        Assert.Equal(550, ghost.Qi.Strands);                      // 原有 500 ＋ 炼得 50
        Assert.Equal(0, ghost.Souls);
        Assert.Single(world.DequeueEvents().OfType<SoulRefined>());
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
