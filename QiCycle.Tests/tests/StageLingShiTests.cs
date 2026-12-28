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
/// 灵石实物化验收（2026-12-28 追拍「我想挖矿也会挖出灵石」——灵石自显示聚合升格实物币种）：
///   1 灵石＝100 灵晶＝100 缕封灵（唯一锚＝灵晶 1 缕，铸/破皆守恒中性，不出第二套账）；
///   破石随时可为付（碎石即晶·找零碎晶留袋）——支付力＝灵晶＋灵石×100，决策闸一律看支付力；
///   深采产出灵石实物（大块出石·碎块出晶）、浅挖照旧灵晶——面额天然按境界分层；
///   灵石随死则袋律（决斗直拿/坐化袋落/兽舔袋/消散归钱包，与灵晶同律）；
///   碎灵石取灵是底牌（荒年断炊不分面额）。
/// </summary>
public class StageLingShiTests
{
    private static WildsWorld NewWorld(ulong seed = 5) =>
        new(WildsRules.Mild, Qi.Of(100_000), new SeededRng(seed));

    private static Cultivator NewCultivator(long id)
    {
        var c = new Cultivator(new CultivatorId(id), $"修士{id}", new SpiritRoot("凡品灵根", 1.0, 34), 960);
        c.StartCultivationForTest();
        return c;
    }

    [Fact]
    public void 灵石实物_铸破守恒_百晶一石一石百晶()
    {
        var world = NewWorld();
        var m = world.BirthMortal("钱主", "旷野");
        world.MintStonesForTest(m, 250);
        Assert.Equal(250, m.Stones);
        Assert.Equal(250, m.LiquidStones); // 支付力＝灵晶枚数（无石）

        // 铸灵石：100 灵晶 → 1 灵石——封灵分毫不动（守恒中性）
        Assert.True(world.CastLingShi(m, 2));
        Assert.Equal(50, m.Stones);
        Assert.Equal(2, m.LingShi);
        Assert.Equal(250, m.LiquidStones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 破灵石：1 灵石 → 100 灵晶——同律守恒中性
        Assert.True(world.CrackLingShi(m, 2));
        Assert.Equal(250, m.Stones);
        Assert.Equal(0, m.LingShi);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 不够整石不铸（百晶一石）：250 灵晶不够铸 3 石
        Assert.False(world.CastLingShi(m, 3));
        Assert.Equal(250, m.Stones);
        Assert.Equal(0, m.LingShi);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 灵石实物_破石随时可为付_找零碎晶留袋()
    {
        var world = NewWorld();
        var m = world.BirthMortal("修士", "旷野");
        world.MintLingShiForTest(m, 2);      // 两枚灵石
        world.MintStonesForTest(m, 5);       // 五枚碎晶——凑 205 灵晶当量
        Assert.Equal(5, m.Stones);
        Assert.Equal(205, m.LiquidStones);

        // 付 150：灵晶不够（5 枚）——先破 2 石得 200 碎晶（ceil((150−5)/100)＝2 恰好够）
        var seller = world.BirthMortal("卖主", "旷野"); // 付款有对手方——枚数账点对点换手
        m.SpendStones(150);
        seller.ReceiveStones(150);
        Assert.Equal(0, m.LingShi);          // 两石全破
        Assert.Equal(55, m.Stones);          // 205 − 150 ＝ 55 灵晶（找零以碎晶留袋）
        Assert.Equal(55, m.LiquidStones);
        Assert.Equal(150, seller.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 封灵一缕不少——只是换了面额
    }

    [Fact]
    public void 灵石实物_支付力闸_灵石买货整笔成交()
    {
        var world = NewWorld();
        var market = world.OpenMarket("旷野");
        var buyer = world.BirthMortal("买家", "旷野");
        var seller = world.BirthMortal("卖家", "旷野");
        world.MintLingShiForTest(buyer, 1);  // 只有一枚灵石——0 枚灵晶
        world.EndowForTest(seller, 600);     // 卖家收 600 缕野粟寄售入仓（真寄售——账来路正）
        market.SellGoodsOrConsign(seller, Qi.Of(600), 1.0);

        Assert.Equal(0, buyer.Stones);
        Assert.Equal(100, buyer.LiquidStones);
        var (units, paid) = market.BuyGoodsInUnits(buyer, 6);
        Assert.Equal(6, units);              // 灵石折支付力——买得起就成交
        Assert.Equal(6, paid);
        Assert.Equal(94, buyer.Stones);      // 破 1 石得 100 碎晶，付 6 找 94
        Assert.Equal(0, buyer.LingShi);
        Assert.Equal(6, seller.Stones);      // 货款点对点结给寄售卖家
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 灵石实物_深采投工_灵石抵工本破晶下井()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(MineRules.Standard, wallet, "矿洞");
        var miner = NewCultivator(1);
        miner.ReceiveLingShi(2);             // 两枚灵石——0 枚灵晶（枚数账体外：审计盘含 2×100）

        // 深采工本 100 灵晶：灵晶不够——破 1 石得 100 碎晶即付（破石随时可为付）
        Assert.Equal(100, mine.InvestStone(miner));
        Assert.Equal(1, miner.LingShi);      // 破了 1 石
        Assert.Equal(0, miner.Stones);       // 100 碎晶尽数下井
        Assert.Equal(100, mine.ShaftHoldings);
        Assert.True(mine.Audit(Qi.Of(10_000 + 2 * Cultivator.LingShiSealedQi), miner).Passed);
    }

    [Fact]
    public void 灵石实物_决斗随身尽归胜者_灵石不落单()
    {
        var world = NewWorld();
        var strong = world.BirthMortal("强者", "旷野");
        var weak = world.BirthMortal("弱者", "旷野");
        world.EndowForTest(strong, 500);     // 实力差——强者必胜
        world.MintLingShiForTest(weak, 3);
        world.MintStonesForTest(weak, 40);

        world.Duel(strong, weak);
        Assert.Equal(3, strong.LingShi);     // 随身尽归胜者——灵石实物直拿（不经袋）
        Assert.Equal(40, strong.Stones);
        Assert.Equal(0, weak.LingShi);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 灵石实物_坐化袋落_整袋拾取灵石易主()
    {
        var world = NewWorld();
        var old = world.BirthMortal("老修", "旷野");
        world.MintLingShiForTest(old, 2);
        world.MintStonesForTest(old, 30);
        var picker = world.BirthMortal("拾袋人", "旷野");

        // 坐化：寿尽（凡人 960 息）——袋落原地（灵晶＋灵石＋丹药打包）
        for (var i = 0; i < old.LifespanInTicks; i++) old.AgeOneTick();
        world.EvolveOneTick();
        Assert.Equal(0, world.Cultivators.Count(m => m.Id == old.Id));
        var bag = Assert.Single(world.GroundBags);
        Assert.Equal(2, bag.LingShi);
        Assert.Equal(30, bag.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 袋是躺着的载体——封灵占盘

        // 整袋拾取：灵石随袋易主
        Assert.True(world.TakeBag(bag, picker));
        Assert.Equal(2, picker.LingShi);
        Assert.Equal(30, picker.Stones);
        Assert.Empty(world.GroundBags);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 灵石实物_袋消散_封灵百缕归钱包()
    {
        var world = NewWorld();
        var old = world.BirthMortal("老修", "旷野");
        world.MintLingShiForTest(old, 1);

        for (var i = 0; i < old.LifespanInTicks; i++) old.AgeOneTick();
        world.EvolveOneTick();               // 坐化——袋落
        Assert.Single(world.GroundBags);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        for (var i = 0; i < 12; i++) world.EvolveOneTick(); // 倒计时 12 息——归零消散
        Assert.Empty(world.GroundBags);
        // 消散全额归还钱包：灵石封灵 100 缕一缕不灭（生态吸灵与袋消散各走各账——恒等式核平）
        var dissolved = Assert.Single(world.DequeueEvents().OfType<DeathBagDissolved>());
        Assert.Equal(100, dissolved.Returned.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 灵石实物_碎灵石底牌_百缕入体()
    {
        var world = NewWorld();
        var m = world.BirthMortal("荒年修士", "旷野");
        world.MintLingShiForTest(m, 3);

        var released = world.CrushLingShi(m, 2);
        Assert.Equal(200, released.Strands); // 每枚封灵 100 缕——灵石销缕存
        Assert.Equal(1, m.LingShi);
        Assert.Equal(200, m.Qi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
