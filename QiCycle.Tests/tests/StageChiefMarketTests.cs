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
///   政·五【功法买卖 · 空架开张】：买功法是灵石枚数账（知识不入灵气账）；书架空架——
///   功法不随位子白给（2026-12-23 拍板「把村长有功法的这个功能去掉」），悟出者经
///   StockManual 上架售诀（涌现落点）；无此书或石不足整笔不成。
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
        Assert.Empty(market!.Shelf);                     // 书架空架开张——功法不随位子白给（涌现者上架）
        Assert.Equal(0, market.StoneStock);              // 货架空空从零攒起（演化开张——没有本钱白送）
    }

    [Fact]
    public void 政五_买功法_灵石换手_知识不入灵气账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(11));
        var chief = world.BirthMortal("陈守拙");
        var villager = world.BirthMortal("孟小楼");
        var discoverer = world.BirthMortal("石悟者");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        market.StockManual(new ChiefManual("灵农诀", 10, discoverer)); // 悟出者上架（涌现落点——价随书走）
        GiveStones(world, villager, 10);

        var bought = market.BuyManual(villager, "灵农诀");

        Assert.True(bought);
        Assert.Equal(0, villager.Stones);                // 10 石整付出
        Assert.Equal(10, discoverer.Stones);             // 点对点归在世悟者——市不碰钱
        Assert.Equal(0, market.StoneStock);              // 市不经手——钱袋分毫不动
        Assert.Equal(0, villager.Qi.Strands);            // 知识不入灵气账：分毫不动
        Assert.True(world.Audit().Passed);               // 灵气账平——枚数账在体外自行守恒
        Assert.Equal(1, market.ManualsSoldTotal);
    }

    [Fact]
    public void 政五_孤本制_一人一本卖了就没()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(23));
        var chief = world.BirthMortal("陈守拙");
        var villager1 = world.BirthMortal("孟小楼");
        var villager2 = world.BirthMortal("柳采薇");
        var discoverer = world.BirthMortal("石悟者");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        market.StockManual(new ChiefManual("灵农诀", 10, discoverer)); // 悟出者上架孤本
        GiveStones(world, villager1, 10);
        GiveStones(world, villager2, 12);

        Assert.True(market.BuyManual(villager1, "灵农诀"));   // 第一人买走孤本
        Assert.Empty(market.Shelf);                            // 卖了就没——架上再无此书
        Assert.False(market.BuyManual(villager2, "灵农诀"));   // 第二人买不成（无第二份）

        // 孤本流转：持书者转手再上架（价可自定）——习得永在（学会不会忘）
        market.StockManual(new ChiefManual("灵农诀", 12, villager1));
        Assert.True(market.BuyManual(villager2, "灵农诀"));
        Assert.Contains("灵农诀", villager1.Manuals);          // 卖了孤本，名册还在
        Assert.Contains("灵农诀", villager2.Manuals);
        Assert.True(world.Audit().Passed);                     // 知识不入灵气账——恒等式分毫不动
    }

    [Fact]
    public void 政五_挂上了就挂上了_人殁书留架_成交对价归回收()
    {
        // 2026-12-23 拍板「书不随人灭吧，挂上了就挂上了。人死了的话，这本书的灵石收益
        // 归死亡的那条线，就是回收。这样的话，知识永远不会灭」：
        // 人殁书留架（价定格）——后人攒够对价照买（知识永远不会灭）；殁后成交对价回收
        // （死亡那条线——入坊市库存，不归任何活人）
        var rules = WildsRules.Standard with
        {
            BeastArriveEveryTicks = int.MaxValue, // 静世：无兽波——让悟者寿尽坐化
            MaxWildBeasts = 0,
            MaxWildHerbs = 0,
        };
        var world = new WildsWorld(rules, Qi.Of(10_000), new SeededRng(7));
        var founder = world.BirthMortal("陈悟者");
        world.ClaimChief("青禾村", founder);
        var market = world.MarketOf("青禾村")!;
        market.StockManual(new ChiefManual("吐纳诀", 30, founder)); // 悟者上架孤本——等富客（无人买）

        for (var t = 1L; t <= 960; t++) world.EvolveOneTick(); // 悟者 80 岁寿尽坐化——位子悬空
        Assert.DoesNotContain(founder, world.Cultivators);

        // 悟者身后：挂上了就挂上了——孤本留架（对价权随人灭，价定格 30）
        var orphan = market.Shelf.Single(b => b.Name == "吐纳诀");
        Assert.Null(orphan.Stocker);                     // 无主书——无人可撤架改价
        Assert.False(market.WithdrawManual(world.BirthMortal("孟外人"), "吐纳诀"));

        var heir = world.BirthMortal("孟后来");
        GiveStones(world, heir, 30);
        Assert.True(market.BuyManual(heir, "吐纳诀"));   // 后人攒够对价照买——知识永远不会灭
        Assert.Contains("吐纳诀", heir.Manuals);         // 习得入册
        Assert.Equal(30, market.StoneStock);             // 对价归死亡那条线＝回收（不归任何活人）
        Assert.Equal(0, market.Shelf.Count);             // 孤本易主——架上再无此书
        Assert.Equal(1, market.ManualsSoldTotal);
        Assert.True(world.Audit().Passed);               // 知识不入灵气账——恒等式分毫不动
    }

    [Fact]
    public void 市六_求购在先_悟者上架即对扫_点对点得利()
    {
        // 2026-12-23 拍板「没悟出来前，就一直有人求购，这样悟出来后，就能立马卖出交易」：
        // 求购挂单在先（纯意向不锁金）——悟者上架那一刻对扫成交，对价点对点归悟者（市不经手）
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(43));
        var chief = world.BirthMortal("陈守拙");
        var buyer = world.BirthMortal("孟求购");
        var discoverer = world.BirthMortal("石悟者");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, buyer, 30);

        var bid = world.PlaceManualBuyOrder(market, buyer, "吐纳诀", 30); // 没悟出来前——一直有人求购

        Assert.False(bid);                                   // 架上无书——求购单挂着等
        Assert.Single(market.ManualBuyOrdersOf("吐纳诀"));
        Assert.Equal(buyer, market.ManualBuyOrdersOf("吐纳诀")[0].Buyer);
        Assert.Equal(30, buyer.Stones);                      // 不锁金——石还在身上
        Assert.True(world.Audit().Passed);                   // 意向不入账

        var (sold, earned) = world.ListManualForSale(market, discoverer, "吐纳诀", 30); // 悟出——立马卖出

        Assert.True(sold);                                   // 上架即对扫——当场成交
        Assert.Equal(30, earned);
        Assert.Equal(30, discoverer.Stones);                 // 点对点——悟者从卖诀得利
        Assert.Equal(0, buyer.Stones);
        Assert.Equal(0, market.StoneStock);                  // 市不经手——钱袋分毫不动
        Assert.Contains("吐纳诀", buyer.Manuals);            // 习得入册
        Assert.Empty(market.Shelf);                          // 孤本卖了就没
        Assert.Empty(market.ManualBuyOrdersOf("吐纳诀"));    // 成交即消费求购单
        Assert.True(world.Audit().Passed);                   // 知识不入灵气账
        var trade = world.DequeueEvents().OfType<ManualTraded>().Single();
        Assert.Equal(buyer.Id, trade.Buyer);
        Assert.Equal(discoverer.Id, trade.Seller);
        Assert.Equal(30, trade.Stones);
    }

    [Fact]
    public void 市六_求购付不起_意向不灭_攒够再挂当场扫架成交()
    {
        // 求购意向不灭（付不起就继续等——成交那一刻才付）；悟者上架后无人付得起——
        // 孤本在架上等客（书不随人灭），求购人攒够对价重挂——挂出即对扫架上书、点对点归在世悟者
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(47));
        var chief = world.BirthMortal("陈守拙");
        var buyer = world.BirthMortal("孟求购");
        var discoverer = world.BirthMortal("石悟者");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        GiveStones(world, buyer, 5);                         // 身上只有 5 石——喊 30

        Assert.False(world.PlaceManualBuyOrder(market, buyer, "吐纳诀", 30)); // 求购上簿（付不起也无妨——意向）
        var (sold, earned) = world.ListManualForSale(market, discoverer, "吐纳诀", 30);

        Assert.False(sold);                                  // 求购在先但付不起——跳过不删
        Assert.Single(market.Shelf);                         // 孤本在架上等客（无人付得起）
        Assert.Equal(discoverer, market.Shelf[0].Stocker);   // 在世悟者仍持对价权
        Assert.Single(market.ManualBuyOrdersOf("吐纳诀"));   // 求购意向不灭
        Assert.Equal(0, discoverer.Stones);                  // 悟者还没拿到钱

        GiveStones(world, buyer, 25);                        // 攒够对价（5+25=30）
        Assert.True(world.PlaceManualBuyOrder(market, buyer, "吐纳诀", 30)); // 重挂即对扫架上书

        Assert.Contains("吐纳诀", buyer.Manuals);
        Assert.Equal(30, discoverer.Stones);                 // 点对点归在世悟者
        Assert.Empty(market.Shelf);                          // 孤本易主——架上再无此书
        Assert.Empty(market.ManualBuyOrdersOf("吐纳诀"));    // 求购单消费
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 市六_在架者撤架改价_非本人不可撤()
    {
        // 撤架（市·六）：对价权在人在架时——只有架上书的 stocker 本人可撤、降价重挂
        // （一书一位，改价＝撤架再上）；人殁书留架（无主书）无人可撤——价定格等买主
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(53));
        var chief = world.BirthMortal("陈守拙");
        var discoverer = world.BirthMortal("石悟者");
        var outsider = world.BirthMortal("孟外人");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;

        market.StockManual(new ChiefManual("吐纳诀", 50, discoverer)); // 悟者上架——锚价等富客

        Assert.False(market.WithdrawManual(outsider, "吐纳诀"));   // 非本人不可撤——对价权在 stocker
        Assert.False(market.WithdrawManual(chief, "吐纳诀"));      // 市长也不行——书是人的不是市的
        Assert.Single(market.Shelf);                                // 书还在架上
        Assert.True(market.WithdrawManual(discoverer, "吐纳诀"));   // 本人在架——撤架收回孤本

        Assert.Empty(market.Shelf);                                 // 撤干净——降价重挂有位
        market.StockManual(new ChiefManual("吐纳诀", 25, discoverer)); // 看盘降价（50→25）
        Assert.Equal(25, market.Shelf.Single(b => b.Name == "吐纳诀").StonePrice);
        Assert.True(world.Audit().Passed);                          // 撤改价不动灵气账
    }

    [Fact]
    public void 政五_无此书或石不足_整笔不成()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(13));
        var chief = world.BirthMortal("陈守拙");
        var villager = world.BirthMortal("孟小楼");
        var discoverer = world.BirthMortal("石悟者");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        market.StockManual(new ChiefManual("灵农诀", 10, discoverer)); // 架上有且仅有这一本（价 10 石）
        GiveStones(world, villager, 5);

        Assert.False(market.BuyManual(villager, "不存在的功法")); // 无此书（架上没有——白给已撤）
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
        market.ReceiveStonesForTest(100);                // 村长多年攒下的家底（枚数账体外入石）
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

    [Fact]
    public void 市六_挂卖单喊价_买家来对扫_按先挂方价格点对点成交()
    {
        // 2026-12-23 拍板「挂卖单。或者求购，挂买单。这样一个交易所系统」：
        // 挂单是纯意向（不锁货不锁金——意向不入任何账）；成交那一刻货与石点对点易主，
        // 市只是喊价簿与场地——不碰钱、不经手货
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(41));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        var miner = world.BirthMortal("石大锤");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        world.EndowForTest(farmer, 100);
        miner.ReceiveStones(3);

        var (sold0, earned0) = world.PlaceSellOrder(market, farmer, Qi.Of(100), 0.02); // 无买簿——纯挂等客

        Assert.Equal(0, sold0.Strands);                    // 没人接——还没成交
        Assert.Equal(0, earned0);
        Assert.Equal(100, farmer.Qi.Strands);              // 不锁货：货还在卖家身上
        Assert.Equal(0, farmer.Stones);
        Assert.Single(market.SellOrdersOf(ChiefMarket.MiscCrop)); // 喊价上簿
        Assert.True(world.Audit().Passed);                 // 意向不入账——账分毫未动

        var (bought, spent) = world.PlaceBuyOrder(market, miner, Qi.Of(100), 0.03); // 愿价 0.03 ≥ 卖价 0.02——交叉

        Assert.Equal(100, bought.Strands);                 // 对扫成交 100 缕
        Assert.Equal(2, spent);                            // 按先挂方（卖单）价 0.02 结算——买家省 1 石
        Assert.Equal(100, miner.Qi.Strands);               // 货点对点入体
        Assert.Equal(1, miner.Stones);                     // 3 − 2
        Assert.Equal(0, farmer.Qi.Strands);                // 货交割
        Assert.Equal(2, farmer.Stones);                    // 石点对点到手（不经市）
        Assert.Equal(0, market.StoneStock);                // 市不碰钱
        Assert.Equal(0, market.Granary.Strands);           // 市不经手货
        Assert.Empty(market.SellOrdersOf(ChiefMarket.MiscCrop)); // 吃完单消
        Assert.True(world.Audit().Passed);                 // 货只是易主——账平
        var match = world.DequeueEvents().OfType<OrderMatched>().Single();
        Assert.Equal(0.02, match.PricePerStrand);          // 成交价＝先挂方喊价
        Assert.Equal(2, match.Stones);
    }

    [Fact]
    public void 市六_挂买单喊价_卖家来对扫_按先挂方价格成交()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(43));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        var miner = world.BirthMortal("石大锤");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        miner.ReceiveStones(4);

        world.PlaceBuyOrder(market, miner, Qi.Of(200), 0.02); // 求购喊价——纯意向不锁金

        Assert.Equal(4, miner.Stones);                     // 不锁石：喊买不花一枚
        Assert.Single(market.BuyOrdersOf(ChiefMarket.MiscCrop));

        world.EndowForTest(farmer, 200);
        var (sold, earned) = world.PlaceSellOrder(market, farmer, Qi.Of(200), 0.01); // 卖价 0.01 ≤ 买价 0.02——交叉

        Assert.Equal(200, sold.Strands);
        Assert.Equal(4, earned);                           // 按先挂方（买单）价 0.02 结算——卖家多赚
        Assert.Equal(0, farmer.Qi.Strands);
        Assert.Equal(4, farmer.Stones);
        Assert.Equal(200, miner.Qi.Strands);
        Assert.Equal(0, miner.Stones);                     // 4 − 4
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 市六_价差不交叉不成交_两簿对峙挂等客()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(47));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        var miner = world.BirthMortal("石大锤");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        world.EndowForTest(farmer, 100);
        miner.ReceiveStones(3);

        world.PlaceSellOrder(market, farmer, Qi.Of(100), 0.05); // 高价等客
        var (bought, spent) = world.PlaceBuyOrder(market, miner, Qi.Of(100), 0.03); // 低价求购——0.03 < 0.05 不交叉

        Assert.Equal(0, bought.Strands);                   // 各喊各的价——不成交
        Assert.Equal(0, spent);
        Assert.Single(market.SellOrdersOf(ChiefMarket.MiscCrop)); // 两簿对峙
        Assert.Single(market.BuyOrdersOf(ChiefMarket.MiscCrop));  // 买家余量转挂等客
        Assert.Equal(100, farmer.Qi.Strands);              // 账分毫未动（意向不入账）
        Assert.Equal(3, miner.Stones);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 市六_挂单人殁_意向作废单消_账零残留()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(53));
        var chief = world.BirthMortal("陈守拙");
        var farmer = world.BirthMortal("孟小楼");
        var miner = world.BirthMortal("石大锤");
        world.ClaimChief("青禾村", chief);
        var market = world.MarketOf("青禾村")!;
        world.EndowForTest(farmer, 100);
        miner.ReceiveStones(5);

        world.PlaceSellOrder(market, farmer, Qi.Of(100), 0.02);

        // 挂卖人寿尽坐化（直推寿元前夜再走一息——不引兽）
        for (var i = 0; i < farmer.LifespanInTicks - 1; i++) farmer.AgeOneTick();
        world.EvolveOneTick();

        Assert.DoesNotContain(farmer, world.Cultivators);  // 人不在了
        Assert.Empty(market.SellOrdersOf(ChiefMarket.MiscCrop)); // 人殁单消——喊价意向随人作废
        var passed = world.DequeueEvents().OfType<WildsMortalPassedAway>().Single();
        Assert.Equal(100, passed.Returned.Strands);       // 货（没锁过）随死亡全额归天——一缕不灭

        var (bought, _) = world.PlaceBuyOrder(market, miner, Qi.Of(100), 0.05); // 有人来吃——簿已空

        Assert.Equal(0, bought.Strands);                   // 死人的喊价不再是市场供给
        Assert.Equal(5, miner.Stones);
        Assert.True(world.Audit().Passed);                 // 账零残留
    }
}
