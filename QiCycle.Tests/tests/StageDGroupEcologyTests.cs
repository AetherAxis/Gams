using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 世界局 D 组（诸地生态·带禀赋地点·稳态长局）验收：
///   地点禀赋（田肥/矿丰/矿衰底线）、城市场外回流（市惠总闸）、荒年碎石底牌（石销缕存）、
///   九转金丹无方不炼与丹师工费、护矿阵/炼器诀/聚落互保的兽斗实效。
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
        var plot = world.OpenFarm("沃土·碧穗参田", "沃土", "碧穗参");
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

        for (var round = 0; round < 4; round++)
        {
            world.EndowForTest(miner, 100);
            Assert.Equal(100, mine.InvestLabour(miner));
            for (var i = 0; i < 12; i++) world.EvolveOneTick();
            var stones = mine.HarvestAll(miner);
            Assert.True(stones >= 1, $"第 {round + 1} 采无石");
        }

        // 125 → 75 → 25 → 25（下限 25% 不再降）
        Assert.Equal(25, mine.YieldPercent);
        // 1 石＝1 灵气：125%（350 石）→ 75%（250 石）→ 25%（150 石）→ 25%（150 石）
        Assert.Equal(900, miner.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 市惠总闸_库存超线才均分_只移石不增枚()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        world.EndowMarketForTest(market, 180);
        var a = world.BirthMortal("甲");
        var b = world.BirthMortal("乙");
        var residents = new[] { a, b };

        // 库存 180，留 100：可发 80 → 每人 4 石（封顶）→ 发 8
        var paid = market.DistributeSurplus(residents, keepReserve: 100, perPersonCap: 4);
        Assert.Equal(8, paid);
        Assert.Equal(4, a.Stones);
        Assert.Equal(4, b.Stones);
        Assert.Equal(172, market.StoneStock);

        // 不超线时不动
        var flat = market.DistributeSurplus(residents, keepReserve: 172, perPersonCap: 4);
        Assert.Equal(0, flat);
        Assert.Equal(4, a.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 荒年碎石底牌_一枚一缕_多枚按枚计_账平()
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
    public void 九转金丹_无方不炼_有方三味高阶药各1单位_丹师得工费()
    {
        var world = NewWorld();
        var market = world.OpenMarket("云集坊");
        world.EndowMarketForTest(market, 678);
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 1350);
        donor.Spend(Qi.Of(1350));
        market.DonateGoodsForTest(Qi.Of(300), "赤阳果"); // 1 枚
        market.DonateGoodsForTest(Qi.Of(450), "紫髓芝"); // 1 株
        market.DonateGoodsForTest(Qi.Of(600), "玉髓莲"); // 1 朵
        var alchemist = world.BirthMortal("丹师");

        // 重载无丹师：凝元/九转皆不成丹，且不递归
        Assert.Null(market.CraftPill("凝元丹"));
        Assert.Null(market.CraftPill("九转金丹"));
        Assert.Null(market.CraftPill(alchemist, "九转金丹")); // 无方不炼
        Assert.Equal(1350, market.Granary.Strands);

        alchemist.LearnManual(EmergenceCatalog.CorePillRecipe);
        var pill = market.CraftPill(alchemist, "九转金丹");
        Assert.NotNull(pill);
        Assert.Equal(1350, pill!.Qi.Strands);  // 300＋450＋600——加工守恒
        Assert.Equal(4, pill.Grade);           // 四阶门丹
        Assert.Equal(0, market.Granary.Strands);
        // 1 石＝1 灵气：丹价 2025 石（1350×1.5）－原料平价 1350 石 ＝ 工费 675 石，自市库存点对点归丹师
        Assert.Equal(2025, ChiefMarket.PillPrice(AlchemyRules.Standard, pill));
        Assert.Equal(675, alchemist.Stones);
        Assert.Equal(3, market.StoneStock);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 兽斗实效_聚落互保救弱邻_炼器诀与护矿阵各展其长()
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

        // 炼器诀：凡体 5 + 至少 30 = 35，胜 30 缕游兽（无诀 5＜30 必死）
        var smithWorld = NewWorld(11);
        smithWorld.RegisterSite(new WildsSiteRules("猎林", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 30, WanderingBeastQiMax: 30));
        var hunter = smithWorld.BirthMortal("猎户", "猎林");
        hunter.LearnManual(EmergenceCatalog.SmithingManual);
        smithWorld.EvolveOneTick(); // 兽至窥一息
        smithWorld.EvolveOneTick(); // 次息袭——炼器诀实效毙之
        Assert.Contains(hunter, smithWorld.Cultivators);
        Assert.Equal(1, smithWorld.BeastsSlainTotal);
        Assert.True(smithWorld.Audit().Passed, smithWorld.Audit().ToString());

        // 护矿阵：矿地守阵，兽威 ×75%——80 缕修士胜 100 缕游兽（无阵 80＜100 必死）
        var mineWorld = NewWorld(13);
        mineWorld.RegisterSite(new WildsSiteRules("矿地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 100, WanderingBeastQiMax: 100));
        mineWorld.OpenMine("矿地·洞", "矿地");
        var miner = mineWorld.BirthMortal("矿工", "矿地");
        mineWorld.EndowForTest(miner, 75); // 气 75 ＋ 血气 5 ＝ 80
        miner.LearnManual(EmergenceCatalog.MineGuardArray);
        mineWorld.EvolveOneTick(); // 兽至窥一息
        mineWorld.EvolveOneTick(); // 次息袭——护矿阵削威毙之
        Assert.Contains(miner, mineWorld.Cultivators);
        Assert.Equal(1, mineWorld.BeastsSlainTotal);
        Assert.True(mineWorld.Audit().Passed, mineWorld.Audit().ToString());
    }

    [Fact]
    public void 无初值_市空钱袋开张_寄售代卖_矿工劳动首石买货结付_账平()
    {
        var world = NewWorld();
        world.RegisterSite(new WildsSiteRules("矿地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999,
            MineYieldPercent: 100));
        var market = world.OpenMarket("云集坊");
        Assert.Equal(0, market.StoneStock);          // 不走「开市铸底金」：市空钱袋开张

        // 农夫收 300 缕，市无石可付 → 寄售入仓（卖家记应收，货已入市）
        var farmer = world.BirthMortal("田农", "矿地");
        var miner = world.BirthMortal("矿工", "矿地");
        world.EndowForTest(farmer, 300);
        var (received, paidNow) = market.SellGoodsOrConsign(farmer, Qi.Of(300), 1.0, "碧穗参");
        Assert.Equal(300, received.Strands);
        Assert.Equal(0, paidNow);
        Assert.Equal(0, farmer.Qi.Strands);
        Assert.Equal(0, farmer.Stones);
        Assert.Equal(300, market.GranaryOf("碧穗参").Strands);
        Assert.Equal(0, market.StoneStock);

        // 矿工徒手起挖：劳动铸出世界第一批（此处 300 枚）灵石——不是初值
        var mine = world.OpenMine("矿地·洞", "矿地");
        world.EndowForTest(miner, 100);
        Assert.Equal(100, mine.InvestLabour(miner));
        for (var i = 0; i < 12; i++) world.EvolveOneTick();
        Assert.Equal(300, mine.HarvestAll(miner));   // 百缕工本 × 三倍折 300 石（1 石＝1 灵气；劳动铸出，非初值）
        Assert.Equal(300, miner.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 矿工用劳动所得的石买 100 缕（100 石）→ 货款结给寄售农夫，市不垫不铸
        var (sold, paid) = market.BuyGoods(miner, Qi.Of(100), 1.0, "碧穗参");
        Assert.Equal(100, sold.Strands);
        Assert.Equal(100, paid);
        Assert.Equal(200, miner.Stones);
        Assert.Equal(100, farmer.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(200, market.GranaryOf("碧穗参").Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 余下寄售批次续卖：仍按批次结付给寄售人，市仍零库存
        var (sold2, paid2) = market.BuyGoods(miner, Qi.Of(100), 1.0, "碧穗参");
        Assert.Equal(100, sold2.Strands);
        Assert.Equal(100, paid2);
        Assert.Equal(200, farmer.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(100, market.GranaryOf("碧穗参").Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 仓容上限_市只收装得下的_超量留卖家_账平()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        world.EndowForTest(farmer, 5000);

        // 每品种仓容 1500 缕：市空钱袋只能寄售 1500，余 3500 留卖家体内（不锁死活气）
        var (received, paid) = market.SellGoodsOrConsign(farmer, Qi.Of(5000), 0.01, "碧穗参");
        Assert.Equal(ChiefMarket.GranaryCapPerCrop, received.Strands);
        Assert.Equal(0, paid);
        Assert.Equal(ChiefMarket.GranaryCapPerCrop, market.GranaryOf("碧穗参").Strands);
        Assert.Equal(5000 - ChiefMarket.GranaryCapPerCrop, farmer.Qi.Strands);
        Assert.Equal(0, farmer.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 品种单位表_各品种有自己单位_单位含灵气100_按单位折价()
    {
        Assert.Equal(("碧穗参", "株", 100, 1), (GoodCatalog.BiSuiShen.Crop, GoodCatalog.BiSuiShen.Unit, GoodCatalog.BiSuiShen.QiPerUnit, GoodCatalog.BiSuiShen.Grade));
        Assert.Equal(("垂柳芝", "朵", 150, 2), (GoodCatalog.ChuiLiuZhi.Crop, GoodCatalog.ChuiLiuZhi.Unit, GoodCatalog.ChuiLiuZhi.QiPerUnit, GoodCatalog.ChuiLiuZhi.Grade));
        Assert.Equal(("寒泉莲", "朵", 200, 3), (GoodCatalog.HanQuanLian.Crop, GoodCatalog.HanQuanLian.Unit, GoodCatalog.HanQuanLian.QiPerUnit, GoodCatalog.HanQuanLian.Grade));
        Assert.Equal(("赤阳果", "枚", 300, 4), (GoodCatalog.ChiYangGuo.Crop, GoodCatalog.ChiYangGuo.Unit, GoodCatalog.ChiYangGuo.QiPerUnit, GoodCatalog.ChiYangGuo.Grade));
        Assert.Equal(("紫髓芝", "株", 450, 5), (GoodCatalog.ZiSuiZhi.Crop, GoodCatalog.ZiSuiZhi.Unit, GoodCatalog.ZiSuiZhi.QiPerUnit, GoodCatalog.ZiSuiZhi.Grade));
        Assert.Equal(("玉髓莲", "朵", 600, 6), (GoodCatalog.YuSuiLian.Crop, GoodCatalog.YuSuiLian.Unit, GoodCatalog.YuSuiLian.QiPerUnit, GoodCatalog.YuSuiLian.Grade));
        Assert.Equal(("杂货", "份", 100, 0), (GoodCatalog.Misc.Crop, GoodCatalog.Misc.Unit, GoodCatalog.Misc.QiPerUnit, GoodCatalog.Misc.Grade));
        Assert.Equal(6, GoodCatalog.Herbs.Count);                       // 六味药材按品阶铺开
        Assert.Equal(200, GoodCatalog.QiFor("碧穗参", 2));              // 2 株含灵气 200
        Assert.Equal(3, GoodCatalog.UnitsIn("碧穗参", 300));            // 含灵气 300 = 3 株
        Assert.Equal(100.0, GoodCatalog.ParityStonesPerUnit("碧穗参")); // 1 石＝1 灵气：1 株含灵气 100 = 100 石平价
        Assert.Equal(450, GoodCatalog.QiFor("紫髓芝", 1));              // 1 株紫髓芝含灵气 450
        Assert.Equal(3, GoodCatalog.UnitsIn("玉髓莲", 1800));           // 含灵气 1800 = 3 朵玉髓莲
        Assert.Equal(600.0, GoodCatalog.ParityStonesPerUnit("玉髓莲")); // 1 朵含灵气 600 = 600 石平价
    }

    [Fact]
    public void 按品种单位交易_卖单两株碧穗参_百石一株_点对点成交()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        var miner = world.BirthMortal("矿工");
        world.EndowForTest(farmer, 300);                 // 3 株碧穗参的灵气
        world.MintStonesForTest(miner, 200);             // 矿工劳动所得 200 石（1 石＝1 灵气）

        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, farmer, 2, "碧穗参");
        Assert.Equal(0, sold0);                          // 无买主——挂 2 株卖单
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("碧穗参"));
        Assert.Equal(2, order.Units);                    // 喊卖 2 株（不是「多少缕」）
        Assert.Equal(100.0, order.PricePerUnit);         // 100 石/株（1 株含灵气 100；1 石＝1 灵气）
        Assert.Equal(300, farmer.Qi.Strands);            // 不锁货：挂单 2 株是纯意向，3 株仍全在卖家身上

        var (boughtUnits, spent) = world.PlaceBuyOrderInUnits(market, miner, 2, "碧穗参"); // 买 2 株
        Assert.Equal(2, boughtUnits);
        Assert.Equal(200, spent);
        Assert.Equal(200, miner.Qi.Strands);             // 2 株 × 含灵气 100 入体
        Assert.Equal(100, farmer.Qi.Strands);            // 交割 2 株后余 1 株
        Assert.Equal(200, farmer.Stones);                // 200 石点对点归卖家
        Assert.Equal(0, miner.Stones);
        Assert.Equal(0, market.Granary.Strands);         // 市不经手货
        Assert.Empty(market.SellOrdersOf("碧穗参"));      // 成交即消单
        var match = world.DequeueEvents().OfType<OrderMatched>().Single();
        Assert.Equal(2, match.Units);                    // 成交 2 株
        Assert.Equal(100.0, match.PricePerUnit);         // 每株 100 石
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 按品种单位仓容_每品种上限15株_第16株留卖家()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var farmer = world.BirthMortal("田农");
        world.EndowForTest(farmer, 1600);                // 16 株碧穗参

        var (units, paid) = market.SellGoodsOrConsignInUnits(farmer, 16, "碧穗参");
        Assert.Equal(15, units);                         // 仓容上限 1500 含灵气 = 15 株
        Assert.Equal(0, paid);
        Assert.Equal(15, market.GranaryUnitsOf("碧穗参"));
        Assert.Equal(1500, market.GranaryOf("碧穗参").Strands);
        Assert.Equal(100, farmer.Qi.Strands);            // 第 16 株留卖家
        Assert.Equal(0, farmer.Stones);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 九转金丹_按品种单位取料_三味高阶药各1单位_缺一味不成丹()
    {
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        world.EndowMarketForTest(market, 20);
        var alchemist = world.BirthMortal("丹师");
        alchemist.LearnManual(EmergenceCatalog.CorePillRecipe);
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 1350);
        donor.Spend(Qi.Of(1350));
        market.DonateGoodsForTest(Qi.Of(300), "赤阳果"); // 1 枚
        market.DonateGoodsForTest(Qi.Of(450), "紫髓芝"); // 1 株

        Assert.Null(market.CraftPill(alchemist, "九转金丹")); // 玉髓莲缺——不成丹
        Assert.Equal(750, market.Granary.Strands);

        market.DonateGoodsForTest(Qi.Of(600), "玉髓莲"); // 补 1 朵 = 三味齐
        var pill = market.CraftPill(alchemist, "九转金丹");
        Assert.NotNull(pill);
        Assert.Equal(1350, pill!.Qi.Strands);            // 300＋450＋600 = 1350
        Assert.Equal(0, market.Granary.Strands);
        Assert.Equal(0, market.GranaryUnitsOf("赤阳果"));
        Assert.Equal(0, market.GranaryUnitsOf("紫髓芝"));
        Assert.Equal(0, market.GranaryUnitsOf("玉髓莲"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 成品品种_丹药灵符仙剑_各有单位含灵气_可按单位挂单交易()
    {
        // 2026-12-24 拍板「品种除了原始材料，还有加工后的，比如丹药、灵符、仙剑」：
        // 货品分原料/成品两部类——丹药按粒、灵符按张、仙剑按柄，各有单位含灵气与品阶。
        Assert.Equal(("筑基丹", "粒", 450, 3, GoodKind.Processed, "丹药"),
            (GoodCatalog.ZhuJiPill.Crop, GoodCatalog.ZhuJiPill.Unit, GoodCatalog.ZhuJiPill.QiPerUnit, GoodCatalog.ZhuJiPill.Grade, GoodCatalog.ZhuJiPill.Kind, GoodCatalog.ZhuJiPill.Family));
        Assert.Equal(("九转金丹", "粒", 1350, 4, GoodKind.Processed, "丹药"),
            (GoodCatalog.JiuZhuanPill.Crop, GoodCatalog.JiuZhuanPill.Unit, GoodCatalog.JiuZhuanPill.QiPerUnit, GoodCatalog.JiuZhuanPill.Grade, GoodCatalog.JiuZhuanPill.Kind, GoodCatalog.JiuZhuanPill.Family));
        Assert.Equal(("聚灵符", "张", 900, 1, GoodKind.Processed, "灵符"),
            (GoodCatalog.JuLingTalisman.Crop, GoodCatalog.JuLingTalisman.Unit, GoodCatalog.JuLingTalisman.QiPerUnit, GoodCatalog.JuLingTalisman.Grade, GoodCatalog.JuLingTalisman.Kind, GoodCatalog.JuLingTalisman.Family));
        Assert.Equal(("太虚仙剑", "柄", 2400, 3, GoodKind.Processed, "仙剑"),
            (GoodCatalog.TaiXuSword.Crop, GoodCatalog.TaiXuSword.Unit, GoodCatalog.TaiXuSword.QiPerUnit, GoodCatalog.TaiXuSword.Grade, GoodCatalog.TaiXuSword.Kind, GoodCatalog.TaiXuSword.Family));
        Assert.Equal(23, GoodCatalog.Raw.Count);           // 药材6＋杂货1＋矿石5＋符材4＋兽材7
        Assert.Equal(20, GoodCatalog.Processed.Count);     // 丹药4＋灵符4＋仙剑4＋法器7（含万魂幡）＋符笔1
        Assert.Equal(43, GoodCatalog.All.Count);
        Assert.All(GoodCatalog.Raw, u => Assert.Equal(GoodKind.Raw, u.Kind));
        Assert.All(GoodCatalog.Processed, u => Assert.Equal(GoodKind.Processed, u.Kind));

        // 成品按各自单位挂单/对扫：一粒筑基丹（含灵气 450）按 450 石/粒挂卖，买家 450 石买下
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var alchemist = world.BirthMortal("丹师");
        var buyer = world.BirthMortal("修士");
        world.EndowForTest(alchemist, 450);
        world.MintStonesForTest(buyer, 450);
        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, alchemist, 1, "筑基丹");
        Assert.Equal(0, sold0);
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("筑基丹"));
        Assert.Equal(1, order.Units);                      // 喊卖 1 粒
        Assert.Equal(450.0, order.PricePerUnit, 3);        // 1 粒含灵气 450 = 450 石平价
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "筑基丹");
        Assert.Equal(1, bought);
        Assert.Equal(450, spent);
        Assert.Equal(450, buyer.Qi.Strands);               // 成品含灵气入买家
        Assert.Equal(0, alchemist.Qi.Strands);
        Assert.Equal(450, alchemist.Stones);               // 点对点归卖家
        Assert.Equal(0, buyer.Stones);
        Assert.Empty(market.SellOrdersOf("筑基丹"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 矿材符材兽材_炼器画符原料_与其他法器同表按单位交易()
    {
        // 2026-12-24 拍板「挖矿除了灵石还有铁矿等炼器材料；灵符除了符纸还有兽皮；妖兽材料可炼法器；多加法器」：
        // 矿石/符材/兽材入原料部类，仙剑/灵符/法器入成品部类；同表同单位口径。
        Assert.Equal(("铁矿石", "块", 60, 0, GoodKind.Raw, "矿石"),
            (GoodCatalog.IronOre.Crop, GoodCatalog.IronOre.Unit, GoodCatalog.IronOre.QiPerUnit, GoodCatalog.IronOre.Grade, GoodCatalog.IronOre.Kind, GoodCatalog.IronOre.Family));
        Assert.Equal(("星陨铁", "块", 600, 5, GoodKind.Raw, "矿石"),
            (GoodCatalog.StarIron.Crop, GoodCatalog.StarIron.Unit, GoodCatalog.StarIron.QiPerUnit, GoodCatalog.StarIron.Grade, GoodCatalog.StarIron.Kind, GoodCatalog.StarIron.Family));
        Assert.Equal(("符纸", "张", 50, 0, GoodKind.Raw, "符材"),
            (GoodCatalog.TalismanPaper.Crop, GoodCatalog.TalismanPaper.Unit, GoodCatalog.TalismanPaper.QiPerUnit, GoodCatalog.TalismanPaper.Grade, GoodCatalog.TalismanPaper.Kind, GoodCatalog.TalismanPaper.Family));
        Assert.Equal(("妖兽皮", "张", 150, 1, GoodKind.Raw, "兽材"),
            (GoodCatalog.BeastHide.Crop, GoodCatalog.BeastHide.Unit, GoodCatalog.BeastHide.QiPerUnit, GoodCatalog.BeastHide.Grade, GoodCatalog.BeastHide.Kind, GoodCatalog.BeastHide.Family));
        Assert.Equal(("妖丹", "枚", 600, 5, GoodKind.Raw, "兽材"),
            (GoodCatalog.DemonCore.Crop, GoodCatalog.DemonCore.Unit, GoodCatalog.DemonCore.QiPerUnit, GoodCatalog.DemonCore.Grade, GoodCatalog.DemonCore.Kind, GoodCatalog.DemonCore.Family));
        Assert.Equal(("玄光镜", "面", 1500, 3, GoodKind.Processed, "法器"),
            (GoodCatalog.MysticLightMirror.Crop, GoodCatalog.MysticLightMirror.Unit, GoodCatalog.MysticLightMirror.QiPerUnit, GoodCatalog.MysticLightMirror.Grade, GoodCatalog.MysticLightMirror.Kind, GoodCatalog.MysticLightMirror.Family));
        Assert.Equal(("乾坤鼎", "尊", 3000, 4, GoodKind.Processed, "法器"),
            (GoodCatalog.QianKunCauldron.Crop, GoodCatalog.QianKunCauldron.Unit, GoodCatalog.QianKunCauldron.QiPerUnit, GoodCatalog.QianKunCauldron.Grade, GoodCatalog.QianKunCauldron.Kind, GoodCatalog.QianKunCauldron.Family));
        Assert.Equal(5, GoodCatalog.Ores.Count);
        Assert.Equal(4, GoodCatalog.TalismanMaterials.Count);
        Assert.Equal(7, GoodCatalog.BeastMaterials.Count);
        Assert.Equal(4, GoodCatalog.Talismans.Count);
        Assert.Equal(4, GoodCatalog.Swords.Count);
        Assert.Equal(7, GoodCatalog.Artifacts.Count);      // 六法器＋万魂幡
        Assert.All(GoodCatalog.Ores.Concat(GoodCatalog.TalismanMaterials).Concat(GoodCatalog.BeastMaterials),
            u => Assert.Equal(GoodKind.Raw, u.Kind));
        Assert.All(GoodCatalog.Artifacts, u => Assert.Equal(GoodKind.Processed, u.Kind));
        Assert.Equal(7, GoodCatalog.Edible.Count);         // 生食/市仓只认六味药材＋杂货

        // 兽材按单位成交：一张妖兽皮（含灵气 150＝150 石平价），买家 150 石买下
        var world = NewWorld();
        var market = world.OpenMarket("坊市");
        var hunter = world.BirthMortal("猎户");
        var buyer = world.BirthMortal("炼器师");
        world.EndowForTest(hunter, 150);
        world.MintStonesForTest(buyer, 150);
        var (sold0, earned0) = world.PlaceSellOrderInUnits(market, hunter, 1, "妖兽皮");
        Assert.Equal(0, sold0);
        Assert.Equal(0, earned0);
        var order = Assert.Single(market.SellOrdersOf("妖兽皮"));
        Assert.Equal(1, order.Units);                      // 喊卖 1 张
        Assert.Equal(150.0, order.PricePerUnit, 3);
        var (bought, spent) = world.PlaceBuyOrderInUnits(market, buyer, 1, "妖兽皮");
        Assert.Equal(1, bought);
        Assert.Equal(150, spent);
        Assert.Equal(150, buyer.Qi.Strands);               // 兽材含灵气入买家
        Assert.Equal(0, hunter.Qi.Strands);
        Assert.Equal(150, hunter.Stones);
        Assert.Equal(0, buyer.Stones);
        Assert.Empty(market.SellOrdersOf("妖兽皮"));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
