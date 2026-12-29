using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 世界局 D 组（一地聚居·稳态长局）验收：
///   地点禀赋（田肥/矿丰/矿衰底线）、荒年碎灵晶底牌（灵晶销缕存）、
///   纳气丹公开方合炼与丹师工费、护山阵/炼器诀/聚落互保的兽斗实效。
///   2026-12-24 拍板「QiCycle 只含 wiki（1~3 章）之物品」：目录在册 37 味（原料 20＋成品 17；二拍四方＋三拍结金丹＋四拍培元丹＋五拍万魂幡＋2026-12-25 六拍妖兽肉＋七拍玄元丹＋十拍引气丹＋绘符再拍补气丹＋野粟入册）。
/// </summary>
public class StageDGroupEcologyTests
{
    private static WildsWorld NewWorld(ulong seed = 5) =>
        new(WildsRules.Mild, Qi.Of(100_000), new SeededRng(seed));

    [Fact]
    public void 地点禀赋_田肥125收225_账平()
    {
        var world = NewWorld();
        world.RegisterSite(new WildsSiteRules("沃土", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999,
            FarmYieldPercent: 125));
        var plot = world.OpenFarm("沃土·灵稻田", "沃土", "灵米");
        Assert.Equal(125, plot.YieldPercent);
        var farmer = world.BirthMortal("田农", "沃土");
        world.EndowForTest(farmer, 100);
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        for (var i = 0; i < 12; i++) world.EvolveOneTick();
        var harvest = plot.HarvestAll(farmer);
        Assert.Equal(225, harvest.Strands);          // 种苗 100 ＋ 沃土增益 125
        Assert.Equal(225, farmer.Qi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 地点禀赋_矿丰125采衰有底线25_账平()
    {
        var world = NewWorld();
        world.RegisterSite(new WildsSiteRules("矿岭", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999,
            MineYieldPercent: 125, MineDepletionPerHarvestPercent: 50));
        var mine = world.OpenMine("矿岭·一号洞", "矿岭");
        Assert.True(world.HasMineAt("矿岭"));
        Assert.Equal(125, mine.YieldPercent);
        var miner = world.BirthMortal("矿工", "矿岭");
        miner.StartCultivationForTest(); // 开脉矿工——深采口径（工本 100 缕·2026-12-28 挖矿分层）

        for (var round = 0; round < 4; round++)
        {
            world.EndowForTest(miner, 100);
            Assert.Equal(100, mine.InvestLabour(miner));
            for (var i = 0; i < 12; i++) world.EvolveOneTick();
            var stones = mine.HarvestAll(miner);
            Assert.True(stones >= 1, $"第 {round + 1} 采无灵晶");
        }

        // 125 → 75 → 25 → 25（下限 25% 不再降）
        Assert.Equal(25, mine.YieldPercent);
        // 大块出石·碎块出晶（灵石实物化）＋深采四倍增益（七拍）：
        // 125%（100＋500＝600 缕＝6 石）→ 75%（100＋300＝400 缕＝4 石）→ 25%（100＋100＝200 缕＝2 石）×2
        Assert.Equal(0, miner.Stones);
        Assert.Equal(14, miner.LingShi);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 荒年碎灵晶底牌_一枚一缕_多枚按枚计_账平()
    {
        var world = NewWorld();
        var mortal = world.BirthMortal("荒年客");
        world.MintStonesForTest(mortal, 2);
        Assert.Equal(2, mortal.Stones);
        Assert.True(world.Audit().Passed);

        var released = world.CrushStones(mortal, 2);
        Assert.Equal(2, released.Strands);
        Assert.Equal(0, mortal.Stones);
        Assert.Equal(2, mortal.Qi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
        var ev = Assert.Single(world.DequeueEvents().OfType<StonesCrushed>());
        Assert.Equal(2, ev.Count);
        Assert.Equal(2, ev.Qi.Strands);

        // 超出持有按实有；局外人零
        world.MintStonesForTest(mortal, 1);
        var one = world.CrushStones(mortal, 99);
        Assert.Equal(1, one.Strands);
        Assert.Equal(0, world.CrushStones(mortal, 1).Strands);
        Assert.Equal(0, world.CrushStones(world.BirthMortal("路人"), 1).Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 纳气丹_公开方无诀门_两味各1单位合炼_成交后丹师得工费()
    {
        var world = NewWorld();
        var market = world.OpenMarket("聚居地");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 200);
        donor.Spend(Qi.Of(200));
        market.DonateGoodsForTest(Qi.Of(100), "灵米");   // 1 束
        market.DonateGoodsForTest(Qi.Of(100), "灵鱼肉"); // 1 份
        var alchemist = world.BirthMortal("丹师");

        // 2026-12-24 二拍＋三拍：凝元丹需凝元丹方＋地脉参；结金丹需结金丹方＋赤阳果/紫髓芝/玉髓莲——仓无料皆不成丹
        Assert.Null(market.CraftPill("凝元丹"));
        Assert.Null(market.CraftPill("结金丹"));
        alchemist.MasterCraftForTest("凝元丹");            // 造局掌握（九拍：配方公开、手艺试错）
        alchemist.MasterCraftForTest("结金丹");
        Assert.Null(market.CraftPill(alchemist, "凝元丹")); // 缺地脉参——缺一味不成丹
        Assert.Null(market.CraftPill(alchemist, "结金丹")); // 缺高阶三味料——缺一味不成丹
        Assert.Equal(200, market.Granary.Strands);

        // 纳气丹是公开方（九拍：手艺过了学习期即成——丹房不设诀门）
        alchemist.MasterCraftForTest("纳气丹");
        var pill = market.CraftPill(alchemist, "纳气丹");
        Assert.NotNull(pill);
        Assert.Equal(200, pill!.Qi.Strands);  // 100＋100——加工守恒
        Assert.Equal(0, pill.Grade);          // 凡品口粮丹
        Assert.Equal(0, market.Granary.Strands);
        // 1 灵晶＝1 灵气：丹价 300 灵晶（200×1.5）＝原料平价 200（归料主/无主归天）＋工费 100（归丹师）
        Assert.Equal(300, ChiefMarket.PriceOfPill(AlchemyRules.Standard, pill));
        Assert.Equal(0, alchemist.Stones);    // 纯交易场所不垫工费——成交才结算
        Assert.Equal(0, market.StoneStock);

        // 买家按挂价 300 付清：捐入原料的无主料款 200 归天，工费 100 点对点归丹师
        var buyer = world.BirthMortal("买丹人");
        world.MintStonesForTest(buyer, 300);
        var walletBeforeBuy = world.WalletBalance.Strands;
        Assert.NotNull(market.BuyPill(buyer, "纳气丹"));
        Assert.Equal(0, buyer.Stones);
        Assert.Equal(100, alchemist.Stones);
        Assert.Equal(walletBeforeBuy + 200, world.WalletBalance.Strands); // 捐入料无主——原料平价归天地钱包
        Assert.Equal(0, market.StoneStock);   // 坊市一枚不留
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 兽斗实效_聚落互保救弱邻_兽斗只看实力_护山阵各展其长()
    {
        // 聚落互保：同地最强邻里按 100% 援护——弱邻（血气 5）面对 200 缕游兽也能靠乡邻活下来
        var world = NewWorld(7);
        world.RegisterSite(new WildsSiteRules("聚落", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 200, WanderingBeastQiMax: 200,
            SettlementAidPercent: 100));
        var weak = world.BirthMortal("弱邻", "聚落");
        var strong = world.BirthMortal("强邻", "聚落");
        world.EndowForTest(strong, 300);
        world.EvolveOneTick(); // 游兽 200 至——窥一息不袭（荒·二）
        world.EvolveOneTick(); // 次息袭最弱——强邻援护 300 → 305 ≥ 200
        Assert.Contains(weak, world.Cultivators);
        Assert.Equal(1, world.BeastsSlainTotal);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 兽斗只看实力（十一拍：炼器诀战力加成撤——武器不带加成）：气 30 ＋ 血气 5 ＝ 35 ＞ 30 毙之；
        // 气不够则死（凡体 5＜30 必死——没有诀替你挡兽）
        var smithWorld = NewWorld(11);
        smithWorld.RegisterSite(new WildsSiteRules("猎林", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 30, WanderingBeastQiMax: 30));
        var hunter = smithWorld.BirthMortal("猎户", "猎林");
        smithWorld.EndowForTest(hunter, 30); // 气 30 ＋ 血气 5 ＝ 35 ≥ 30——实力毙之
        smithWorld.EvolveOneTick(); // 兽至窥一息
        smithWorld.EvolveOneTick(); // 次息袭——实力毙之
        Assert.Contains(hunter, smithWorld.Cultivators);
        Assert.Equal(1, smithWorld.BeastsSlainTotal);
        Assert.True(smithWorld.Audit().Passed, smithWorld.Audit().ToString());

        // 凡体无气对 30 缕兽：必死（十一拍后无诀可挡——弱者的活路是攒气/结伴/买阵）
        var bareWorld = NewWorld(37);
        bareWorld.RegisterSite(new WildsSiteRules("孤地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 30, WanderingBeastQiMax: 30));
        var pauper = bareWorld.BirthMortal("无气凡人", "孤地");
        bareWorld.EvolveOneTick();
        bareWorld.EvolveOneTick(); // 次息袭——血气 5＜30，噬之
        Assert.DoesNotContain(pauper, bareWorld.Cultivators);
        Assert.Equal(0, bareWorld.BeastsSlainTotal);
        Assert.True(bareWorld.Audit().Passed, bareWorld.Audit().ToString());

        // 护山阵：守地兽威 ×75%——80 缕修士胜 100 缕游兽（无阵 80＜100 必死）
        var mineWorld = NewWorld(13);
        mineWorld.RegisterSite(new WildsSiteRules("矿地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 100, WanderingBeastQiMax: 100));
        mineWorld.OpenMine("矿地·洞", "矿地");
        var miner = mineWorld.BirthMortal("矿工", "矿地");
        mineWorld.EndowForTest(miner, 75); // 气 75 ＋ 血气 5 ＝ 80
        Assert.True(mineWorld.PlaceGuardArray("矿地")); // 布下护山阵（阵眼灵晶另耗）
        mineWorld.EvolveOneTick(); // 兽至窥一息
        mineWorld.EvolveOneTick(); // 次息袭——护山阵削威毙之
        Assert.Contains(miner, mineWorld.Cultivators);
        Assert.Equal(1, mineWorld.BeastsSlainTotal);
        Assert.True(mineWorld.Audit().Passed, mineWorld.Audit().ToString());
    }

    [Fact]
    public void 无初值_市空钱袋开张_寄售代卖_矿工劳动首灵晶买货结付_账平()
    {
        var world = NewWorld();
        world.RegisterSite(new WildsSiteRules("矿地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999,
            MineYieldPercent: 100));
        var market = world.OpenMarket("聚居地");
        Assert.Equal(0, market.StoneStock);          // 不走「开市铸底金」：市空钱袋开张

        // 农夫收 300 缕，市无灵晶可付 → 寄售入仓（卖家记应收，货已入市）
        var farmer = world.BirthMortal("田农", "矿地");
        var miner = world.BirthMortal("矿工", "矿地");
        world.EndowForTest(farmer, 300);
        var (received, paidNow) = market.SellGoodsOrConsign(farmer, Qi.Of(300), 1.0, "灵米");
        Assert.Equal(300, received.Strands);
        Assert.Equal(0, paidNow);
        Assert.Equal(0, farmer.Qi.Strands);
        Assert.Equal(0, farmer.Stones);
        Assert.Equal(300, market.GranaryOf("灵米").Strands);
        Assert.Equal(0, market.StoneStock);

        // 矿工徒手起挖：劳动铸出世界第一批货币——不是初值（2026-12-28 灵石实物化：开脉深采铸灵石实物）
        var mine = world.OpenMine("矿地·洞", "矿地");
        miner.StartCultivationForTest(); // 开脉矿工——深采口径（2026-12-28 挖矿分层·凡人浅挖另测）
        world.EndowForTest(miner, 100);
        Assert.Equal(100, mine.InvestLabour(miner));
        for (var i = 0; i < 12; i++) world.EvolveOneTick();
        Assert.Equal(500, mine.HarvestAll(miner));   // 百缕工本＋四倍增益＝500 缕（灵晶当量——整石铸 5 枚灵石·七拍深采加量）
        Assert.Equal(0, miner.Stones);               // 深采无碎晶
        Assert.Equal(5, miner.LingShi);              // 500 缕＝5 枚灵石（每枚封灵 100 缕·劳动铸出，非初值）
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 矿工用劳动所得（灵石破晶为付）买 100 缕（100 灵晶）→ 货款结给寄售农夫，市不垫不铸
        var (sold, paid) = market.BuyGoods(miner, Qi.Of(100), 1.0, "灵米");
        Assert.Equal(100, sold.Strands);
        Assert.Equal(100, paid);
        Assert.Equal(0, miner.Stones);
        Assert.Equal(4, miner.LingShi);              // 破 1 石付 100 碎晶——剩 4 石（5 石起步·七拍）
        Assert.Equal(100, farmer.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(200, market.GranaryOf("灵米").Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 余下寄售批次续卖：仍按批次结付给寄售人，市仍零库存
        var (sold2, paid2) = market.BuyGoods(miner, Qi.Of(100), 1.0, "灵米");
        Assert.Equal(100, sold2.Strands);
        Assert.Equal(100, paid2);
        Assert.Equal(200, farmer.Stones);
        Assert.Equal(3, miner.LingShi);              // 再破 1 石——剩 3 石（5 石起步·两破各一）
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(100, market.GranaryOf("灵米").Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 仓容上限_市只收装得下的_超量留卖家_账平()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        world.EndowForTest(farmer, 5000);

        // 每品种仓容 GranaryCapPerCrop 缕：超量留卖家体内（不锁死活气）
        var (received, paid) = market.SellGoodsOrConsign(farmer, Qi.Of(5000), 0.01, "灵米");
        Assert.Equal(ChiefMarket.GranaryCapPerCrop, received.Strands);
        Assert.Equal(0, paid);
        Assert.Equal(ChiefMarket.GranaryCapPerCrop, market.GranaryOf("灵米").Strands);
        Assert.Equal(5000 - ChiefMarket.GranaryCapPerCrop, farmer.Qi.Strands);
        Assert.Equal(0, farmer.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 野粟卖钱_整株按1缕1份折_寄售上架_买家付款归卖家_账平()
    {
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(100_000), new SeededRng(17));
        world.RegisterSite(new WildsSiteRules("旷野", "测试",
            MaxWildHerbs: 1, HerbSproutEveryTicks: 1, WildHerbIntakePerTick: 2,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        for (var i = 0; i < 125; i++) world.EvolveOneTick(); // 1株·2缕/息 → 250缕
        var market = world.OpenMarket("旷野");
        var gatherer = world.BirthMortal("采草人", "旷野");
        var herb = world.HerbsAt("旷野").Single();
        Assert.Equal(250, herb.Stored.Strands);

        var (gathered, units, paid) = world.GatherHerbAndSell(market, herb, gatherer);

        Assert.Equal(250, gathered.Strands);                 // 整株易主，一缕不增
        Assert.Equal(250, units);                            // 250 缕＝250 份（1 缕＝1 份·冷启动白菜价）
        Assert.Equal(0, paid);                               // 寄售上架——成交才收钱（市不垫灵晶）
        Assert.Equal(0, gatherer.Stones);
        Assert.Equal(0, gatherer.Qi.Strands);                // 全株折份，余缕零
        Assert.Equal(250, market.GranaryUnitsOf("野粟"));
        Assert.Equal(250, market.GranaryOf("野粟").Strands);
        Assert.Equal(0, market.StoneStock);                  // 坊市不持灵晶
        Assert.Empty(world.HerbsAt("旷野"));
        Assert.Equal(1, world.HerbGatheredTotal);
        Assert.Equal(250, world.HerbGatheredStrandsTotal);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 买家按平价买走 250 份：250 灵晶全到采草人兜里（市只是交易场所）
        var buyer = world.BirthMortal("买草人", "旷野");
        world.MintStonesForTest(buyer, 250);
        var (sold, spent) = market.BuyGoods(buyer, Qi.Of(250), 1.0, "野粟");
        Assert.Equal(250, sold.Strands);
        Assert.Equal(250, spent);
        Assert.Equal(250, gatherer.Stones);
        Assert.Equal(0, buyer.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 野粟卖钱_一缕也是一份_零缕不采_寄售入仓_账平()
    {
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(100_000), new SeededRng(18));
        world.RegisterSite(new WildsSiteRules("旷野", "测试",
            MaxWildHerbs: 1, HerbSproutEveryTicks: 1, WildHerbIntakePerTick: 2,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        for (var i = 0; i < 25; i++) world.EvolveOneTick(); // 1株·2缕/息 → 50缕
        var market = world.OpenMarket("旷野");
        var gatherer = world.BirthMortal("采草人", "旷野");
        var herb = world.HerbsAt("旷野").Single();
        Assert.Equal(50, herb.Stored.Strands);

        var (gathered, units, paid) = world.GatherHerbAndSell(market, herb, gatherer);

        Assert.Equal(50, gathered.Strands);                  // 整株易主（1 缕＝1 份·冷启动白菜价）
        Assert.Equal(50, units);                             // 50 缕＝50 份
        Assert.Equal(0, paid);                               // 寄售上架——成交才收钱
        Assert.Equal(0, gatherer.Stones);
        Assert.Equal(0, gatherer.Qi.Strands);                // 全株折份，余缕零
        Assert.Equal(50, market.GranaryUnitsOf("野粟"));      // 坊市入仓 50 份
        Assert.Equal(50, market.GranaryOf("野粟").Strands);
        Assert.Equal(0, market.StoneStock);                  // 坊市不持灵晶
        Assert.Empty(world.HerbsAt("旷野"));                  // 采走
        Assert.Equal(1, world.HerbGatheredTotal);
        Assert.Equal(50, world.HerbGatheredStrandsTotal);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 野粟卖钱_市无现灵晶寄售记应收_引气丹耗野粟_买主付灵晶结清_账平()
    {
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(100_000), new SeededRng(19));
        world.RegisterSite(new WildsSiteRules("旷野", "测试",
            MaxWildHerbs: 1, HerbSproutEveryTicks: 1, WildHerbIntakePerTick: 2,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        for (var i = 0; i < 50; i++) world.EvolveOneTick(); // 1株·2缕/息 → 100缕
        var market = world.OpenMarket("旷野");               // 空钱袋开张（灵晶无初值）
        var gatherer = world.BirthMortal("采草人", "旷野");
        var herb = world.HerbsAt("旷野").Single();
        Assert.Equal(100, herb.Stored.Strands);

        var (gathered, units, paid) = world.GatherHerbAndSell(market, herb, gatherer);

        Assert.Equal(100, gathered.Strands);
        Assert.Equal(100, units);                            // 100 缕＝100 份（1 缕＝1 份）
        Assert.Equal(0, paid);                               // 市无现灵晶 → 寄售入仓，记应收
        Assert.Equal(0, gatherer.Stones);
        Assert.Equal(0, gatherer.Qi.Strands);
        Assert.Equal(100, market.GranaryUnitsOf("野粟"));
        Assert.Equal(0, market.StoneStock);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 丹师取仓中野粟炼引气丹（公开方）——丹成，寄售野粟转为应付
        var alchemist = world.BirthMortal("丹师", "旷野");
        alchemist.MasterCraftForTest("引气丹");
        var pill = market.CraftPill(alchemist, "引气丹");
        Assert.NotNull(pill);
        Assert.Equal(4, pill!.Qi.Strands);                   // 野粟 4 份（4 缕）＝引气丹 1 粒（4 缕·2026-12-28 拍板加难）
        Assert.Equal(96, market.GranaryUnitsOf("野粟"));      // 开炉耗 4 份
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 买主以劳动所得（造局铸灵晶）买丹：丹款 6 灵晶按货款分配表全数结清——4 灵晶料款归采草人、2 灵晶工费归丹师，坊市不留一枚
        var buyer = world.BirthMortal("买丹人", "旷野");
        world.MintStonesForTest(buyer, 150);
        var bought = market.BuyPill(buyer, "引气丹");
        Assert.NotNull(bought);
        Assert.Equal(144, buyer.Stones);                     // 150 − 丹价 6（平价 4×1.5 溢价）
        Assert.Equal(4, gatherer.Stones);                    // 野粟料款结清（4 份＝4 灵晶）
        Assert.Equal(2, alchemist.Stones);                   // 工费＝丹价 6 − 料款 4＝2 灵晶归丹师
        Assert.Equal(0, market.StoneStock);                  // 纯交易场所——不持灵晶
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 品种单位表_各品种有自己单位_按单位含灵气折价()
    {
        // 目录在册：原料 20（药材6＋谷米1＋鱼鲜1＋兽肉1＋兽材6＋矿石4＋野草1）＋成品 17
        Assert.Equal(("赤阳果", "枚", 300, 4, GoodKind.Raw, "药材"),
            (GoodCatalog.ChiYangGuo.Crop, GoodCatalog.ChiYangGuo.Unit, GoodCatalog.ChiYangGuo.QiPerUnit, GoodCatalog.ChiYangGuo.Grade, GoodCatalog.ChiYangGuo.Kind, GoodCatalog.ChiYangGuo.Family));
        Assert.Equal(("紫髓芝", "株", 450, 5, GoodKind.Raw, "药材"),
            (GoodCatalog.ZiSuiZhi.Crop, GoodCatalog.ZiSuiZhi.Unit, GoodCatalog.ZiSuiZhi.QiPerUnit, GoodCatalog.ZiSuiZhi.Grade, GoodCatalog.ZiSuiZhi.Kind, GoodCatalog.ZiSuiZhi.Family));
        Assert.Equal(("玉髓莲", "朵", 600, 6, GoodKind.Raw, "药材"),
            (GoodCatalog.YuSuiLian.Crop, GoodCatalog.YuSuiLian.Unit, GoodCatalog.YuSuiLian.QiPerUnit, GoodCatalog.YuSuiLian.Grade, GoodCatalog.YuSuiLian.Kind, GoodCatalog.YuSuiLian.Family));
        Assert.Equal(("地脉参", "株", 100, 1, GoodKind.Raw, "药材"),
            (GoodCatalog.BiSuiShen.Crop, GoodCatalog.BiSuiShen.Unit, GoodCatalog.BiSuiShen.QiPerUnit, GoodCatalog.BiSuiShen.Grade, GoodCatalog.BiSuiShen.Kind, GoodCatalog.BiSuiShen.Family));
        Assert.Equal(("墨鳞芝", "朵", 150, 2, GoodKind.Raw, "药材"),
            (GoodCatalog.ChuiLiuZhi.Crop, GoodCatalog.ChuiLiuZhi.Unit, GoodCatalog.ChuiLiuZhi.QiPerUnit, GoodCatalog.ChuiLiuZhi.Grade, GoodCatalog.ChuiLiuZhi.Kind, GoodCatalog.ChuiLiuZhi.Family));
        Assert.Equal(("月魄莲", "朵", 200, 3, GoodKind.Raw, "药材"),
            (GoodCatalog.HanQuanLian.Crop, GoodCatalog.HanQuanLian.Unit, GoodCatalog.HanQuanLian.QiPerUnit, GoodCatalog.HanQuanLian.Grade, GoodCatalog.HanQuanLian.Kind, GoodCatalog.HanQuanLian.Family));
        Assert.Equal(("灵米", "束", 100, 0), (GoodCatalog.Rice.Crop, GoodCatalog.Rice.Unit, GoodCatalog.Rice.QiPerUnit, GoodCatalog.Rice.Grade));
        Assert.Equal(("灵鱼肉", "份", 100, 0), (GoodCatalog.FishMeat.Crop, GoodCatalog.FishMeat.Unit, GoodCatalog.FishMeat.QiPerUnit, GoodCatalog.FishMeat.Grade));
        Assert.Equal(("妖兽肉", "份", 100, 0, GoodKind.Raw, "兽肉"),
            (GoodCatalog.BeastMeat.Crop, GoodCatalog.BeastMeat.Unit, GoodCatalog.BeastMeat.QiPerUnit, GoodCatalog.BeastMeat.Grade, GoodCatalog.BeastMeat.Kind, GoodCatalog.BeastMeat.Family)); // 六拍：妖兽自动分解之肉（练气 1~3 层对口四味之一）
        Assert.Equal(("妖兽血", "瓶", 100, 1), (GoodCatalog.BeastBlood.Crop, GoodCatalog.BeastBlood.Unit, GoodCatalog.BeastBlood.QiPerUnit, GoodCatalog.BeastBlood.Grade));
        Assert.Equal(("妖筋", "条", 180, 2), (GoodCatalog.BeastSinew.Crop, GoodCatalog.BeastSinew.Unit, GoodCatalog.BeastSinew.QiPerUnit, GoodCatalog.BeastSinew.Grade));
        Assert.Equal(("火狐皮", "张", 240, 3), (GoodCatalog.FoxHide.Crop, GoodCatalog.FoxHide.Unit, GoodCatalog.FoxHide.QiPerUnit, GoodCatalog.FoxHide.Grade));
        Assert.Equal(("蛟龙皮", "张", 480, 4), (GoodCatalog.FloodDragonHide.Crop, GoodCatalog.FloodDragonHide.Unit, GoodCatalog.FloodDragonHide.QiPerUnit, GoodCatalog.FloodDragonHide.Grade));
        Assert.Equal(("妖丹T4", "枚", 600, 4), (GoodCatalog.DemonCoreT4.Crop, GoodCatalog.DemonCoreT4.Unit, GoodCatalog.DemonCoreT4.QiPerUnit, GoodCatalog.DemonCoreT4.Grade));
        Assert.Equal(("兽骨", "根", 120, 1), (GoodCatalog.BeastBone.Crop, GoodCatalog.BeastBone.Unit, GoodCatalog.BeastBone.QiPerUnit, GoodCatalog.BeastBone.Grade));
        Assert.Equal(("铁矿石", "块", 60, 0), (GoodCatalog.IronOre.Crop, GoodCatalog.IronOre.Unit, GoodCatalog.IronOre.QiPerUnit, GoodCatalog.IronOre.Grade));
        Assert.Equal(("灵铁矿", "块", 120, 1), (GoodCatalog.SpiritIronOre.Crop, GoodCatalog.SpiritIronOre.Unit, GoodCatalog.SpiritIronOre.QiPerUnit, GoodCatalog.SpiritIronOre.Grade));
        Assert.Equal(("赤铜矿", "块", 180, 2), (GoodCatalog.RedCopperOre.Crop, GoodCatalog.RedCopperOre.Unit, GoodCatalog.RedCopperOre.QiPerUnit, GoodCatalog.RedCopperOre.Grade));
        Assert.Equal(("玄银矿", "块", 300, 3), (GoodCatalog.MysticSilverOre.Crop, GoodCatalog.MysticSilverOre.Unit, GoodCatalog.MysticSilverOre.QiPerUnit, GoodCatalog.MysticSilverOre.Grade));
        Assert.Equal(("野粟", "份", 1, 0, GoodKind.Raw, "野草"),
            (GoodCatalog.YeSu.Crop, GoodCatalog.YeSu.Unit, GoodCatalog.YeSu.QiPerUnit, GoodCatalog.YeSu.Grade, GoodCatalog.YeSu.Kind, GoodCatalog.YeSu.Family));
        Assert.Equal(35, GoodCatalog.Raw.Count);                    // 药材10〔6＋九叶凝神芝＋龙纹血参＋四仙草＋血樱花·野生〕＋谷米1＋鱼鲜1＋兽肉1＋兽材15〔＋蛮牛王皮/三纹穿山甲皮/黑羚雷牛皮＋黄皮子皮＋独角青狼皮/五彩鹿皮〕＋矿石5〔＋岩精石〕＋野草1
        Assert.Equal(200, GoodCatalog.QiFor("灵米", 2));            // 2 束含灵气 200
        Assert.Equal(3, GoodCatalog.UnitsIn("灵米", 300));          // 含灵气 300 = 3 束
        Assert.Equal(100.0, GoodCatalog.ParityStonesPerUnit("灵米")); // 1 灵晶＝1 灵气：1 束含灵气 100 = 100 灵晶平价
        Assert.Equal(300, GoodCatalog.QiFor("玄银矿", 1));          // 1 块玄银矿含灵气 300
        Assert.Equal(2, GoodCatalog.UnitsIn("蛟龙皮", 960));        // 含灵气 960 = 2 张蛟龙皮
        Assert.Equal(480.0, GoodCatalog.ParityStonesPerUnit("蛟龙皮")); // 1 张含灵气 480 = 480 灵晶平价
    }

    [Fact]
    public void 按品种单位交易_卖单两束灵米_百灵晶一束_点对点成交()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        var miner = world.BirthMortal("矿工");
        world.EndowForTest(farmer, 300);                 // 3 束灵米的灵气
        world.MintStonesForTest(miner, 200);             // 矿工劳动所得 200 灵晶（1 灵晶＝1 灵气）

        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, farmer, 2, "灵米");
        Assert.Equal(0, sold0);                          // 无买主——挂 2 束卖单
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("灵米"));
        Assert.Equal(2, order.Units);                    // 喊卖 2 束（不是「多少缕」）
        Assert.Equal(100.0, order.PricePerUnit);         // 100 灵晶/束（1 束含灵气 100；1 灵晶＝1 灵气）
        Assert.Equal(300, farmer.Qi.Strands);            // 不锁货：挂单 2 束是纯意向，3 束仍全在卖家身上

        var (boughtUnits, spent) = world.PlaceBuyOrderInUnits(market, miner, 2, "灵米"); // 买 2 束
        Assert.Equal(2, boughtUnits);
        Assert.Equal(200, spent);
        Assert.Equal(200, miner.Qi.Strands);             // 2 束 × 含灵气 100 入体
        Assert.Equal(100, farmer.Qi.Strands);            // 交割 2 束后余 1 束
        Assert.Equal(200, farmer.Stones);                // 200 灵晶点对点归卖家
        Assert.Equal(0, miner.Stones);
        Assert.Equal(0, market.Granary.Strands);         // 市不经手货
        Assert.Empty(market.SellOrdersOf("灵米"));      // 成交即消单
        var match = world.DequeueEvents().OfType<OrderMatched>().Single();
        Assert.Equal(2, match.Units);                    // 成交 2 束
        Assert.Equal(100.0, match.PricePerUnit);         // 每束 100 灵晶
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 按品种单位仓容_每品种上限封顶_超量留卖家()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        var capUnits = (int)(ChiefMarket.GranaryCapPerCrop / 100);  // 灵米每束 100 缕 → 仓容折束数
        var totalUnits = capUnits + 1;                              // 超出 1 束
        world.EndowForTest(farmer, totalUnits * 100);              // 灵米每束 100 缕

        var (units, paid) = market.SellGoodsOrConsignInUnits(farmer, totalUnits, "灵米");
        Assert.Equal(capUnits, units);                             // 仓容上限＝只收装得下的
        Assert.Equal(0, paid);
        Assert.Equal(capUnits, market.GranaryUnitsOf("灵米"));
        Assert.Equal(ChiefMarket.GranaryCapPerCrop, market.GranaryOf("灵米").Strands);
        Assert.Equal(100, farmer.Qi.Strands);                     // 第 N+1 束留卖家
        Assert.Equal(0, farmer.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 纳气丹_按品种单位取料_两味各1单位_缺一味不成丹()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var alchemist = world.BirthMortal("丹师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 200);
        donor.Spend(Qi.Of(200));
        market.DonateGoodsForTest(Qi.Of(100), "灵米"); // 1 束

        Assert.Null(market.CraftPill(alchemist, "纳气丹")); // 灵鱼肉缺——不成丹
        Assert.Equal(100, market.Granary.Strands);

        market.DonateGoodsForTest(Qi.Of(100), "灵鱼肉"); // 补 1 份 = 两味齐
        alchemist.MasterCraftForTest("纳气丹");           // 造局掌握（九拍手艺律）
        var pill = market.CraftPill(alchemist, "纳气丹");
        Assert.NotNull(pill);
        Assert.Equal(200, pill!.Qi.Strands);            // 100＋100 = 200
        Assert.Equal(0, market.Granary.Strands);
        Assert.Equal(0, market.GranaryUnitsOf("灵米"));
        Assert.Equal(0, market.GranaryUnitsOf("灵鱼肉"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 成品品种_丹药符笔仙剑灵符阵法_各有单位含灵气_可按单位挂单交易()
    {
        // 2026-12-24 二拍四方＋三拍结金丹＋四拍培元丹：成品十三味——丹药按粒（辟谷/凝元/固元/筑基/培元/结金丹）、符笔按支、仙剑按柄、灵符按张、阵法按杆/面/座。
        Assert.Equal(("纳气丹", "粒", 200, 0, GoodKind.Processed, "丹药"),
            (GoodCatalog.RationPill.Crop, GoodCatalog.RationPill.Unit, GoodCatalog.RationPill.QiPerUnit, GoodCatalog.RationPill.Grade, GoodCatalog.RationPill.Kind, GoodCatalog.RationPill.Family));
        Assert.Equal(("凝元丹", "粒", 300, 1, GoodKind.Processed, "丹药"),
            (GoodCatalog.NingYuanPill.Crop, GoodCatalog.NingYuanPill.Unit, GoodCatalog.NingYuanPill.QiPerUnit, GoodCatalog.NingYuanPill.Grade, GoodCatalog.NingYuanPill.Kind, GoodCatalog.NingYuanPill.Family));
        Assert.Equal(("固元丹", "粒", 400, 2, GoodKind.Processed, "丹药"),
            (GoodCatalog.GuYuanPill.Crop, GoodCatalog.GuYuanPill.Unit, GoodCatalog.GuYuanPill.QiPerUnit, GoodCatalog.GuYuanPill.Grade, GoodCatalog.GuYuanPill.Kind, GoodCatalog.GuYuanPill.Family));
        Assert.Equal(("筑基丹", "粒", 950, 3, GoodKind.Processed, "丹药"),
            (GoodCatalog.ZhuJiPill.Crop, GoodCatalog.ZhuJiPill.Unit, GoodCatalog.ZhuJiPill.QiPerUnit, GoodCatalog.ZhuJiPill.Grade, GoodCatalog.ZhuJiPill.Kind, GoodCatalog.ZhuJiPill.Family));
        Assert.Equal(("培元丹", "粒", 650, 3, GoodKind.Processed, "丹药"),
            (GoodCatalog.PeiYuanPill.Crop, GoodCatalog.PeiYuanPill.Unit, GoodCatalog.PeiYuanPill.QiPerUnit, GoodCatalog.PeiYuanPill.Grade, GoodCatalog.PeiYuanPill.Kind, GoodCatalog.PeiYuanPill.Family));
        Assert.Equal(("结金丹", "粒", 2250, 4, GoodKind.Processed, "丹药"),
            (GoodCatalog.JieJinPill.Crop, GoodCatalog.JieJinPill.Unit, GoodCatalog.JieJinPill.QiPerUnit, GoodCatalog.JieJinPill.Grade, GoodCatalog.JieJinPill.Kind, GoodCatalog.JieJinPill.Family));
        Assert.Equal(("符笔", "支", 180, 1, GoodKind.Processed, "符笔"),
            (GoodCatalog.SpiritBrush.Crop, GoodCatalog.SpiritBrush.Unit, GoodCatalog.SpiritBrush.QiPerUnit, GoodCatalog.SpiritBrush.Grade, GoodCatalog.SpiritBrush.Kind, GoodCatalog.SpiritBrush.Family));
        Assert.Equal(("青锋剑", "柄", 600, 1, GoodKind.Processed, "仙剑"),
            (GoodCatalog.QingFengSword.Crop, GoodCatalog.QingFengSword.Unit, GoodCatalog.QingFengSword.QiPerUnit, GoodCatalog.QingFengSword.Grade, GoodCatalog.QingFengSword.Kind, GoodCatalog.QingFengSword.Family));
        Assert.Equal(("火球符", "张", 850, 1, GoodKind.Processed, "灵符"),
            (GoodCatalog.FireBallTalisman.Crop, GoodCatalog.FireBallTalisman.Unit, GoodCatalog.FireBallTalisman.QiPerUnit, GoodCatalog.FireBallTalisman.Grade, GoodCatalog.FireBallTalisman.Kind, GoodCatalog.FireBallTalisman.Family));
        Assert.Equal(("阵旗", "杆", 360, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.FormationFlag.Crop, GoodCatalog.FormationFlag.Unit, GoodCatalog.FormationFlag.QiPerUnit, GoodCatalog.FormationFlag.Grade, GoodCatalog.FormationFlag.Kind, GoodCatalog.FormationFlag.Family));
        Assert.Equal(("阵盘", "面", 660, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.FormationPlate.Crop, GoodCatalog.FormationPlate.Unit, GoodCatalog.FormationPlate.QiPerUnit, GoodCatalog.FormationPlate.Grade, GoodCatalog.FormationPlate.Kind, GoodCatalog.FormationPlate.Family));
        Assert.Equal(("护山阵", "座", 1380, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.MountainGuardArray.Crop, GoodCatalog.MountainGuardArray.Unit, GoodCatalog.MountainGuardArray.QiPerUnit, GoodCatalog.MountainGuardArray.Grade, GoodCatalog.MountainGuardArray.Kind, GoodCatalog.MountainGuardArray.Family));
        Assert.Equal(("聚灵阵", "座", 1020, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.SpiritGatherArray.Crop, GoodCatalog.SpiritGatherArray.Unit, GoodCatalog.SpiritGatherArray.QiPerUnit, GoodCatalog.SpiritGatherArray.Grade, GoodCatalog.SpiritGatherArray.Kind, GoodCatalog.SpiritGatherArray.Family));
        Assert.Equal(("迷雾阵", "座", 540, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.MistArray.Crop, GoodCatalog.MistArray.Unit, GoodCatalog.MistArray.QiPerUnit, GoodCatalog.MistArray.Grade, GoodCatalog.MistArray.Kind, GoodCatalog.MistArray.Family));
        Assert.Equal(("破障丹", "粒", 550, 2, GoodKind.Processed, "丹药"),
            (GoodCatalog.PoZhangPill.Crop, GoodCatalog.PoZhangPill.Unit, GoodCatalog.PoZhangPill.QiPerUnit, GoodCatalog.PoZhangPill.Grade, GoodCatalog.PoZhangPill.Kind, GoodCatalog.PoZhangPill.Family));
        Assert.Equal(("万魂幡", "杆", 2400, 4, GoodKind.Processed, "法器"),
            (GoodCatalog.SoulBanner.Crop, GoodCatalog.SoulBanner.Unit, GoodCatalog.SoulBanner.QiPerUnit, GoodCatalog.SoulBanner.Grade, GoodCatalog.SoulBanner.Kind, GoodCatalog.SoulBanner.Family));
        Assert.Contains(GoodCatalog.SoulBanner, GoodCatalog.Artifacts);
        Assert.Equal(35, GoodCatalog.Raw.Count);           // 药材10〔6＋九叶凝神芝＋龙纹血参＋四仙草＋血樱花〕＋谷米1＋鱼鲜1＋兽肉1＋兽材15〔＋蛮牛王皮/三纹穿山甲皮/黑羚雷牛皮＋黄皮子皮＋独角青狼皮/五彩鹿皮〕＋矿石5〔＋岩精石〕＋野草1
        Assert.Equal(43, GoodCatalog.Processed.Count);     // 丹药17〔＋回灵丹＋聚气丹〕＋符笔1＋仙剑5〔铁剑（凡剑第 0 阶·2026-12-28）＋青锋＋玄铁＋灵纹＋五霞剑〕＋灵符10〔火球＋烈焰＋护身T3＋破煞T4＋锐金＋土罡＋雷暴T4＋风行＋摄魂＋土遁〕＋阵法7〔＋迷雾阵＋困兽阵＋三才防御阵〕＋法器3〔万魂幡＋银罡甲＋黑精盾〕
        Assert.Equal(78, GoodCatalog.All.Count);           // 目录 78 味（凡可卖者皆在册·2026-12-28 铁剑入册）
        Assert.All(GoodCatalog.Raw, u => Assert.Equal(GoodKind.Raw, u.Kind));
        Assert.All(GoodCatalog.Processed, u => Assert.Equal(GoodKind.Processed, u.Kind));

        // 成品按各自单位挂单/对扫：一粒纳气丹（含灵气 200）按 200 灵晶/粒挂卖，买家 200 灵晶买下
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var alchemist = world.BirthMortal("丹师");
        var buyer = world.BirthMortal("修士");
        world.EndowForTest(alchemist, 200);
        world.MintStonesForTest(buyer, 200);
        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, alchemist, 1, "纳气丹");
        Assert.Equal(0, sold0);
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("纳气丹"));
        Assert.Equal(1, order.Units);                      // 喊卖 1 粒
        Assert.Equal(200.0, order.PricePerUnit, 3);        // 1 粒含灵气 200 = 200 灵晶平价
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "纳气丹");
        Assert.Equal(1, bought);
        Assert.Equal(200, spent);
        Assert.Equal(200, buyer.Qi.Strands);               // 成品含灵气入买家
        Assert.Equal(0, alchemist.Qi.Strands);
        Assert.Equal(200, alchemist.Stones);               // 点对点归卖家
        Assert.Equal(0, buyer.Stones);
        Assert.Empty(market.SellOrdersOf("纳气丹"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 矿石兽材_炼器制阵之料_与阵法成品同表按单位交易()
    {
        // 2026-12-24 拍板「挖矿除了灵晶还有铁矿等炼器材料；妖兽材料可制阵」＋裁至 wiki 镜像：
        // 矿石/兽材入原料部类，阵法（阵旗/阵盘/护山阵/聚灵阵）入成品部类；同表同单位口径。
        Assert.Equal(("铁矿石", "块", 60, 0, GoodKind.Raw, "矿石"),
            (GoodCatalog.IronOre.Crop, GoodCatalog.IronOre.Unit, GoodCatalog.IronOre.QiPerUnit, GoodCatalog.IronOre.Grade, GoodCatalog.IronOre.Kind, GoodCatalog.IronOre.Family));
        Assert.Equal(("灵铁矿", "块", 120, 1, GoodKind.Raw, "矿石"),
            (GoodCatalog.SpiritIronOre.Crop, GoodCatalog.SpiritIronOre.Unit, GoodCatalog.SpiritIronOre.QiPerUnit, GoodCatalog.SpiritIronOre.Grade, GoodCatalog.SpiritIronOre.Kind, GoodCatalog.SpiritIronOre.Family));
        Assert.Equal(("赤铜矿", "块", 180, 2, GoodKind.Raw, "矿石"),
            (GoodCatalog.RedCopperOre.Crop, GoodCatalog.RedCopperOre.Unit, GoodCatalog.RedCopperOre.QiPerUnit, GoodCatalog.RedCopperOre.Grade, GoodCatalog.RedCopperOre.Kind, GoodCatalog.RedCopperOre.Family));
        Assert.Equal(("玄银矿", "块", 300, 3, GoodKind.Raw, "矿石"),
            (GoodCatalog.MysticSilverOre.Crop, GoodCatalog.MysticSilverOre.Unit, GoodCatalog.MysticSilverOre.QiPerUnit, GoodCatalog.MysticSilverOre.Grade, GoodCatalog.MysticSilverOre.Kind, GoodCatalog.MysticSilverOre.Family));
        Assert.Equal(("妖兽血", "瓶", 100, 1, GoodKind.Raw, "兽材"),
            (GoodCatalog.BeastBlood.Crop, GoodCatalog.BeastBlood.Unit, GoodCatalog.BeastBlood.QiPerUnit, GoodCatalog.BeastBlood.Grade, GoodCatalog.BeastBlood.Kind, GoodCatalog.BeastBlood.Family));
        Assert.Equal(("妖兽肉", "份", 100, 0, GoodKind.Raw, "兽肉"),
            (GoodCatalog.BeastMeat.Crop, GoodCatalog.BeastMeat.Unit, GoodCatalog.BeastMeat.QiPerUnit, GoodCatalog.BeastMeat.Grade, GoodCatalog.BeastMeat.Kind, GoodCatalog.BeastMeat.Family));
        Assert.Equal(("妖丹T4", "枚", 600, 4, GoodKind.Raw, "兽材"),
            (GoodCatalog.DemonCoreT4.Crop, GoodCatalog.DemonCoreT4.Unit, GoodCatalog.DemonCoreT4.QiPerUnit, GoodCatalog.DemonCoreT4.Grade, GoodCatalog.DemonCoreT4.Kind, GoodCatalog.DemonCoreT4.Family));
        Assert.Equal(("阵旗", "杆", 360, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.FormationFlag.Crop, GoodCatalog.FormationFlag.Unit, GoodCatalog.FormationFlag.QiPerUnit, GoodCatalog.FormationFlag.Grade, GoodCatalog.FormationFlag.Kind, GoodCatalog.FormationFlag.Family));
        Assert.Equal(("阵盘", "面", 660, 1, GoodKind.Processed, "阵法"),
            (GoodCatalog.FormationPlate.Crop, GoodCatalog.FormationPlate.Unit, GoodCatalog.FormationPlate.QiPerUnit, GoodCatalog.FormationPlate.Grade, GoodCatalog.FormationPlate.Kind, GoodCatalog.FormationPlate.Family));
        Assert.Equal(5, GoodCatalog.Ores.Count);           // 铁/灵铁/赤铜/玄银＋岩精石（2026-12-28 拍板·矿岭野采）
        Assert.Equal(16, GoodCatalog.BeastMaterials.Count); // 血/肉/筋/狐皮/猪皮/蛟皮/蛮牛王皮/三纹穿山甲皮/黑羚雷牛皮/黄皮子皮/独角青狼皮/五彩鹿皮/妖丹T1~T4（兽骨归鱼泽人工线）
        Assert.Equal(7, GoodCatalog.Formations.Count);     // 旗/盘/护山/聚灵/迷雾/困兽阵/三才防御阵（2026-12-28 拍板·阵④守转猎＋阵⑤高阶守地）
        Assert.All(GoodCatalog.Ores.Concat(GoodCatalog.BeastMaterials),
            u => Assert.Equal(GoodKind.Raw, u.Kind));
        Assert.All(GoodCatalog.Formations, u => Assert.Equal(GoodKind.Processed, u.Kind));
        Assert.Equal(4, GoodCatalog.Edible.Count);         // 生食/市仓只认灵米/灵鱼肉/妖兽肉＋野粟
        Assert.Contains(GoodCatalog.BeastMeat, GoodCatalog.Edible); // 妖兽肉可生食（练气 1~3 层对口）

        // 兽材按单位成交：一瓶妖兽血（含灵气 100＝100 灵晶平价），买家 100 灵晶买下
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var hunter = world.BirthMortal("猎户");
        var buyer = world.BirthMortal("炼器师");
        world.EndowForTest(hunter, 100);
        world.MintStonesForTest(buyer, 100);
        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, hunter, 1, "妖兽血");
        Assert.Equal(0, sold0);
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("妖兽血"));
        Assert.Equal(1, order.Units);                      // 喊卖 1 瓶
        Assert.Equal(100.0, order.PricePerUnit, 3);
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "妖兽血");
        Assert.Equal(1, bought);
        Assert.Equal(100, spent);
        Assert.Equal(100, buyer.Qi.Strands);               // 兽材含灵气入买家
        Assert.Equal(0, hunter.Qi.Strands);
        Assert.Equal(100, hunter.Stones);
        Assert.Equal(0, buyer.Stones);
        Assert.Empty(market.SellOrdersOf("妖兽血"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
