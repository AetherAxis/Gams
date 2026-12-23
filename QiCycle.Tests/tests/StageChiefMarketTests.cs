using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」政·三/政·四/政·五验收（DESIGN.md 2.16——一条规则一组单元测试）：
///   政·三【村长即坊市 · 供养走交易】：市随位开（无村长则市不开）；村民卖收成给村长的市，
///   对价灵石回流——供养是自愿交易，不立税；村长的钱袋有限，装不下只收装得下的。
///   政·四【田契 · 地归村长】：无契不种（买地才有耕种权）；契随位走（村长易主旧契作废）。
///   政·五【功法价目】：买功法是灵石枚数账（知识不入灵气账）；无此书或石不足整笔不成。
///   死亡结算总则：决斗败者的灵石实物随胜者拿走（物品可以拿走）。
/// </summary>
public class StageChiefMarketTests
{
    /// <summary>给修士注入灵石（实物——枚数账，不走灵气钱包）。</summary>
    private static void GiveStones(WildsWorld world, Cultivator mortal, int stones)
        => mortal.ReceiveStones(stones);

    [Fact]
    public void 政三_市随位开_无村长则市不开()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var mortal = world.BirthMortal("陈守拙");

        Assert.Null(world.MarketOf("青禾村"));          // 无村长——市不开
        world.ClaimChief("青禾村", mortal);
        var market = world.MarketOf("青禾村");
        Assert.NotNull(market);                          // 位子在，市即开
        Assert.Equal(3, market!.Shelf.Count);            // 政·五默认书架：灵农诀/吐纳诀/聚灵诀
        Assert.Equal(0, market.StoneStock);              // 货架空空从零攒起（演化开张——没有本钱白送）
    }

    [Fact]
    public void 政五_买功法_灵石换手_知识不入灵气账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(11));
        var chief = world.BirthMortal("陈守拙");
        var villager = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, villager, 10);

        var bought = market.BuyManual(villager, "灵农诀");

        Assert.True(bought);
        Assert.Equal(0, villager.Stones);                // 10 石整付出
        Assert.Equal(10, market.StoneStock);             // 入村长的市——供养走交易
        Assert.Equal(0, villager.Qi.Strands);            // 知识不入灵气账：分毫不动
        Assert.True(world.Audit().Passed);               // 灵气账平——枚数账在体外自行守恒
        Assert.Equal(1, market.ManualsSoldTotal);
    }

    [Fact]
    public void 政五_无此书或石不足_整笔不成()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(13));
        var chief = world.BirthMortal("陈守拙");
        var villager = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, villager, 5);

        Assert.False(market.BuyManual(villager, "不存在的功法")); // 无此书
        Assert.False(market.BuyManual(villager, "灵农诀"));       // 石不足（5 < 10）
        Assert.Equal(5, villager.Stones);                          // 分文未动
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(0, market.ManualsSoldTotal);
    }

    [Fact]
    public void 政四_无契不种_从村长那里买地()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(17));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, farmer, 25); // 够买一张契（20）＋富余

        Assert.Equal(0, market.DeedCount(farmer));       // 无契——不能种
        Assert.False(market.ConsumeDeed(farmer));

        var deed = market.BuyLandDeed(farmer, world.Tick);

        Assert.Equal(farmer.Id, deed.Holder);
        Assert.Equal(5, farmer.Stones);                  // 25 − 20 买地钱
        Assert.Equal(20, market.StoneStock);             // 地钱入村长的市
        Assert.Equal(1, market.DeedCount(farmer));       // 契在名下——可以种了
        Assert.True(market.ConsumeDeed(farmer));         // 播种占田，契随之用掉
        Assert.Equal(0, market.DeedCount(farmer));
        Assert.Equal(1, market.DeedsIssuedTotal);
    }

    [Fact]
    public void 政四_石不足买地_整笔不成()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(19));
        var chief = world.BirthMortal("陈守拙");
        var poorFarmer = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, poorFarmer, 19); // 差一石

        Assert.Throws<InvalidOperationException>(() => market.BuyLandDeed(poorFarmer, world.Tick));
        Assert.Equal(19, poorFarmer.Stones);
        Assert.Equal(0, market.DeedCount(poorFarmer));
        Assert.Equal(0, market.DeedsIssuedTotal);
    }

    [Fact]
    public void 政四_契随位走_村长易主旧契作废()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(23));
        var oldChief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", oldChief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, farmer, 20);
        market.BuyLandDeed(farmer, world.Tick);
        Assert.Equal(1, market.DeedCount(farmer));

        // 决斗易主：新王登基——旧契作废（契随位走，新村长重新分配）
        var challenger = world.BirthMortal("武大器");
        world.EndowForTest(challenger, 500); // 挑战者必胜
        world.ChallengeChief("青禾村", challenger, oldChief);

        Assert.Equal(0, market.DeedCount(farmer));       // 旧契全部作废
        Assert.True(world.Registry.IsChief("青禾村", challenger.Id));
        var newMarket = world.MarketOf("青禾村")!;
        Assert.Same(market, newMarket);                  // 市随位易手：库存即村长的身家
        Assert.Equal(20, newMarket.StoneStock);          // 新村长继承了市的库存
    }

    [Fact]
    public void 政三_供养走交易_村民卖收成_对价灵石回流()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(29));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, farmer, 10);
        market.BuyManual(farmer, "灵农诀");              // 村长先赚了 10 石
        market.ReceiveStonesForTest(90);                 // 村长多年攒下的家底（枚数账体外入石）
        Assert.Equal(100, market.StoneStock);
        world.EndowForTest(farmer, 100);                 // 农夫收成 100 缕在身

        var (received, paid) = market.SellGoods(farmer, Qi.Of(100), stonesPerStrand: 1);

        Assert.Equal(100, received.Strands);             // 全部收下
        Assert.Equal(100, paid);                          // 一缕一石
        Assert.Equal(0, farmer.Qi.Strands);              // 货出清——易主给村长
        Assert.Equal(100, farmer.Stones);                // 对价回流：0 ＋ 100（供养闭环）
        Assert.Equal(0, market.StoneStock);              // 村长的钱袋付空了
        Assert.Equal(100, market.Granary.Strands);       // 货入粮仓
        Assert.True(world.Audit().Passed);               // 灵气账仍平（货只是易主——粮仓计入审计）
    }

    [Fact]
    public void 政三_村长钱袋有限_装不下只收装得下的()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(31));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, farmer, 0);
        market.ReceiveStonesForTest(30);                 // 村长只有 30 石
        world.EndowForTest(farmer, 100);                 // 农夫有 100 缕要卖

        var (received, paid) = market.SellGoods(farmer, Qi.Of(100), stonesPerStrand: 1);

        Assert.Equal(30, received.Strands);              // 只收装得下的
        Assert.Equal(30, paid);
        Assert.Equal(70, farmer.Qi.Strands);             // 余货留在卖家身上，下次再卖
        Assert.Equal(30, farmer.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(30, market.Granary.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 政二_决斗败者的灵石随胜者拿走_物品可以拿走()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(37));
        var chief = world.BirthMortal("陈守拙");
        var challenger = world.BirthMortal("武大器");
        world.ClaimChief("青禾村", chief);
        GiveStones(world, chief, 77);                    // 村长的私房钱
        world.EndowForTest(challenger, 500);             // 挑战者必胜

        var settled = world.ChallengeChief("青禾村", challenger, chief);

        Assert.Equal(77, settled.SpoilsStones);          // 物品可以拿走
        Assert.Equal(77, challenger.Stones);             // 灵石实物随胜者带走
        Assert.Single(world.Cultivators);
        Assert.True(world.Audit().Passed);               // 灵气账平（石不入灵气账）
    }

    [Fact]
    public void 政三_坊市卖货_矿工石换粮_流通成环_账平()
    {
        // 2026-12-23 拍板「挖矿的人需要灵稻修炼——就经济流通起来了」：
        // 收货是「人 → 市」（供养回流），卖货是回程（市 → 人）——粮石对流，经济才成环。
        // 平价口径：1 石 = 100 缕封灵（stonesPerStrand 0.01——价目体系是拍板项，此处取平价）
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(37));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        var miner = world.BirthMortal("石大锤");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;

        world.EndowForTest(farmer, 300);                 // 农夫收成 300 缕在身（钱包来路）
        farmer.Spend(Qi.Of(300));                        // 货白送入仓的来路处理（镇·二同法）
        market.DonateGoodsForTest(Qi.Of(300));           // 仓里有 300 缸粮
        miner.ReceiveStones(3);                          // 矿工徒手起挖攒了 3 枚石（枚数账体外）

        var (sold, paid) = market.BuyGoods(miner, Qi.Of(200), 0.01); // 平价：200 缸粮 2 石

        Assert.Equal(200, sold.Strands);                 // 实得 200 缕粮
        Assert.Equal(2, paid);                           // 实付 2 石（200 × 0.01）
        Assert.Equal(200, miner.Qi.Strands);             // 粮入体——矿工买粮为修炼
        Assert.Equal(1, miner.Stones);                   // 3 − 2
        Assert.Equal(2, market.StoneStock);              // 石入村长钱袋——收付两清
        Assert.Equal(100, market.Granary.Strands);       // 粮仓剩 100
        Assert.True(world.Audit().Passed);               // 灵气账平（货易主：仓 → 人）

        // 钳三方：仓空不卖、石不够不卖
        var (sold2, paid2) = market.BuyGoods(miner, Qi.Of(100), 0.01);
        Assert.Equal(100, sold2.Strands);                // 仓剩 100——还能卖 100
        Assert.Equal(1, paid2);
        Assert.Equal(0, miner.Stones);                   // 1 − 1
        var (sold3, _) = market.BuyGoods(miner, Qi.Of(100), 0.01);
        Assert.Equal(0, sold3.Strands);                  // 仓空——无货可卖
        Assert.True(world.Audit().Passed);
    }
}
