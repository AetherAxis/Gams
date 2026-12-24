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
/// 阶梯七「荒野垦殖」炼制/丹药验收（DESIGN.md 修士章「筑基灵药三味」＋「丹药与灵气来源」）：
///   炼制【三味合炼】：药味数＝丹阶——一味小丹、二味中丹、三味门丹；合炼守恒——
///   丹蕴灵＝各味之和（加工不增一缕：丹是包装，附加值在形态不在灵气）；
///   **无方不炼**（凝元丹方不在手，一味也炼不出——涌·一接线）；丹价＝蕴灵平价折石×(1＋溢价)。
///   修士·丹药【生药与丹】：直接服用生药**慢而半损**（余缕吃时当场散佚归天，转化份额
///   蕴藏两年才化）；吃丹**一年炼化、全额到账**（药力蕴藏占盘不计战力）。
///   品种分仓：三味各自成仓。
/// </summary>
public class StageAlchemyTests
{
    /// <summary>造局：三味各一单位入仓合炼一粒筑基丹（碧穗参 1 株 100＋垂柳芝 1 朵 150＋寒泉莲 1 朵 200＝450 含灵气）。
    /// 来路要正：自钱包注入捐客，Spend 出来再入仓——灵气账守恒。</summary>
    private static Pill CraftOne(WildsWorld world, ChiefMarket market)
    {
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 450);
        donor.Spend(Qi.Of(450));
        market.DonateGoodsForTest(Qi.Of(100), "碧穗参");
        market.DonateGoodsForTest(Qi.Of(150), "垂柳芝");
        market.DonateGoodsForTest(Qi.Of(200), "寒泉莲");
        return market.CraftPill(null, "筑基丹")!;
    }

    [Fact]
    public void 炼一_三味合炼_蕴灵守恒_缺一味不成丹()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(41));
        var townMarket = world.OpenMarket("炼制地");

        // 三味药各一单位卖入市（分仓收货——品种是地点的第二层禀赋；1 石＝1 灵气：碧穗参 100 石/株、垂柳芝 150、寒泉莲 200）
        world.EndowMarketForTest(townMarket, 450); // 市备 450 石现钱（来路：钱包封灵→市）
        var farmerA = world.BirthMortal("孟小楼");
        world.EndowForTest(farmerA, 100);
        Assert.Equal(1, townMarket.SellGoodsInUnits(farmerA, 1, "碧穗参").Units);
        var farmerB = world.BirthMortal("柳下客");
        world.EndowForTest(farmerB, 150);
        Assert.Equal(1, townMarket.SellGoodsInUnits(farmerB, 1, "垂柳芝").Units);
        var farmerC = world.BirthMortal("泉边人");
        world.EndowForTest(farmerC, 200);
        Assert.Equal(1, townMarket.SellGoodsInUnits(farmerC, 1, "寒泉莲").Units);
        Assert.Equal(100, farmerA.Stones);                   // 1 株碧穗参 100 灵石
        Assert.Equal(150, farmerB.Stones);
        Assert.Equal(200, farmerC.Stones);
        Assert.Equal(100, townMarket.GranaryOf("碧穗参").Strands); // 三味各自成仓
        Assert.Equal(150, townMarket.GranaryOf("垂柳芝").Strands);
        Assert.Equal(200, townMarket.GranaryOf("寒泉莲").Strands);

        // 合炼：三味各扣一单位，一粒筑基丹
        var pill = townMarket.CraftPill(null, "筑基丹");
        Assert.NotNull(pill);
        Assert.Equal("筑基丹", pill!.Name);
        Assert.Equal(450, pill.Qi.Strands);                  // 100＋150＋200——加工守恒不增一缕
        Assert.Equal(0, townMarket.Granary.Strands);         // 三味扣净
        Assert.Single(townMarket.PillShelf);                 // 上架待售
        Assert.Equal(1, townMarket.PillsCraftedTotal);
        Assert.True(world.Audit().Passed);                   // 丹架计入市持有（坊市本质是修士）

        // 缺一味不成丹（一味难成丹——三味药分流各地的意义）
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 250);
        donor.Spend(Qi.Of(250));
        townMarket.DonateGoodsForTest(Qi.Of(100), "碧穗参");
        townMarket.DonateGoodsForTest(Qi.Of(150), "垂柳芝");
        Assert.Null(townMarket.CraftPill(null, "筑基丹"));   // 寒泉莲缺——不成丹
        Assert.Equal(250, townMarket.Granary.Strands);       // 原料还在仓里
        Assert.Equal(1, townMarket.PillsCraftedTotal);       // 没多炼出一粒
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 炼一_无方不炼_凝元丹方不在手_一味也炼不出()
    {
        // 2026-12-23 接线「无方不炼」：凝元丹的方子是知识（涌·一——首个到三层者悟）；
        // 方不在手，三味凑齐也炼不出——知识是炼丹的门槛（丹师的工作由此而来）
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(47));
        var market = world.OpenMarket("炼制地");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 100);
        donor.Spend(Qi.Of(100));
        market.DonateGoodsForTest(Qi.Of(100), "碧穗参"); // 一味齐全

        Assert.Null(market.CraftPill(null, "凝元丹"));   // 无丹师——不成丹

        var alchemist = world.BirthMortal("丹师");
        Assert.Null(market.CraftPill(alchemist, "凝元丹")); // 在场但无方——仍不成丹
        Assert.Equal(0, market.PillsCraftedTotal);
        Assert.Equal(100, market.GranaryOf("碧穗参").Strands); // 原料留仓不动

        alchemist.LearnManual(EmergenceCatalog.Tier1PillRecipe); // 受诀（交易/传授——涌·一落点）
        var pill = market.CraftPill(alchemist, "凝元丹");
        Assert.NotNull(pill);                                // 方在手——一味成丹
        Assert.Equal(100, pill!.Qi.Strands);
        Assert.Equal(1, market.PillsCraftedTotal);
        Assert.True(world.Audit().Passed);                   // 知识不入灵气账——账分毫不动
    }

    [Fact]
    public void 炼二_买丹_灵石对价_丹易主修士()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(43));
        var townMarket = world.OpenMarket("炼制地");
        CraftOne(world, townMarket); // 架上一粒筑基丹（蕴灵 450）

        var buyer = world.BirthMortal("孟小楼");
        world.MintStonesForTest(buyer, 675); // 1 石＝1 灵气：平价 450 × 1.5 溢价 ＝ 675 石（封灵占盘走钱包）
        var bought = townMarket.BuyPill(buyer, "筑基丹");

        Assert.NotNull(bought);
        Assert.Equal(0, buyer.Stones);                     // 675 石整付
        Assert.Single(buyer.Pills);                        // 丹易主——修士随身携带
        Assert.Equal("筑基丹", buyer.Pills[0].Name);
        Assert.Empty(townMarket.PillShelf);                // 架上出清
        Assert.Equal(675, townMarket.StoneStock);          // 丹钱入市
        Assert.True(world.Audit().Passed);                 // 丹从市架到人袋——持有合计不变

        // 无此丹或石不足：整笔不成（丹留架上）
        CraftOne(world, townMarket);
        var poor = world.BirthMortal("穷小子");
        world.MintStonesForTest(poor, 674); // 差一石
        Assert.Null(townMarket.BuyPill(poor, "九转金丹")); // 架上无此丹
        Assert.Null(townMarket.BuyPill(poor, "筑基丹"));   // 674 < 675 石不足
        Assert.Equal(674, poor.Stones);                    // 分文未动
        Assert.Single(townMarket.PillShelf);               // 丹还在架上
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 药一_吃丹蕴藏_一年炼化期满_全额到账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(47));
        var mortal = world.BirthMortal("孟小楼", null, new SpiritRoot("凡品灵根", 1.0, 100)); // 凡根：炼化期即原值
        world.EndowForTest(mortal, 400);
        mortal.Spend(Qi.Of(300)); // 造局来路：随身灵气让位给丹（账才平——丹不凭空生）
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3));
        Assert.Equal(100, mortal.Qi.Strands);
        Assert.True(world.Audit().Passed);                 // 丹蕴灵占盘（载体）

        var (eaten, wasteFree) = mortal.EatPill(mortal.Pills[0], 12, 50); // 服丹闭关：一年炼化期（凡人吃三阶门丹——越级服药不折）
        Assert.Equal(0, wasteFree.Strands);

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
    public void 炼一_丹谱三品_一味小丹二味中丹_药味数即丹阶()
    {
        // 2026-12-23 拍板「每一层有对应的丹药……丹师才有对应的工作」：
        // 药味数＝丹阶——一味成小丹（凝元丹·中期对口）、二味成中丹（固元丹·后期对口）、
        // 三味合大门丹（筑基丹·闯门钥匙）：丹师的产品梯度＝配料的复杂度
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(61));
        var townMarket = world.OpenMarket("炼制地");

        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 350);
        donor.Spend(Qi.Of(350));                        // 货白送入仓的来路处理
        townMarket.DonateGoodsForTest(Qi.Of(200), "碧穗参"); // 碧 200（两粒丹都要它——2 株）
        townMarket.DonateGoodsForTest(Qi.Of(150), "垂柳芝"); // 柳 150（1 朵）

        var alchemist = world.BirthMortal("丹师");
        alchemist.LearnManual(EmergenceCatalog.Tier1PillRecipe); // 方在手（凝元丹——无方不炼）

        var tier1 = townMarket.CraftPill(alchemist, "凝元丹"); // 一味（碧穗参）
        Assert.NotNull(tier1);
        Assert.Equal("凝元丹", tier1!.Name);
        Assert.Equal(100, tier1.Qi.Strands);            // 一味之蕴——守恒不增一缕
        Assert.Equal(1, tier1.Grade);                   // 一味＝一阶
        Assert.Equal(100, townMarket.GranaryOf("碧穗参").Strands);   // 只扣一味——碧仓还剩 100
        Assert.Equal(150, townMarket.GranaryOf("垂柳芝").Strands);   // 一味丹不碰第二味

        var tier2 = townMarket.CraftPill(alchemist, "固元丹"); // 二味（垂柳芝 1 朵＋碧穗参 1 株）
        Assert.NotNull(tier2);
        Assert.Equal("固元丹", tier2!.Name);
        Assert.Equal(250, tier2.Qi.Strands);            // 150＋100＝二味之和
        Assert.Equal(2, tier2.Grade);                   // 二味＝二阶
        Assert.Equal(0, townMarket.GranaryOf("碧穗参").Strands);      // 两粒丹扣净一味仓
        Assert.Equal(0, townMarket.GranaryOf("垂柳芝").Strands);

        Assert.Null(townMarket.CraftPill(alchemist, "无名丹")); // 无此丹方——不成丹
        Assert.Equal(2, townMarket.PillsCraftedTotal);
        Assert.True(world.Audit().Passed);              // 丹架计入市持有——账平
    }

    [Fact]
    public void 药一_层段折扣_灵稻只在初期顶用_对口丹全额低丹折半()
    {
        // 2026-12-23 拍板「境界每高一层，对药物的吸收效率会打折扣」「灵稻只是能在
        // 练气初期有效」：层段每高于品阶一段×50%——凡品受折最深，丹按阶对口
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(67));
        var early = world.BirthMortal("初段子");
        var mid = world.BirthMortal("中段子");
        for (var i = 0; i < 3; i++) mid.AdvanceLayer();
        var late = world.BirthMortal("后段子");
        for (var i = 0; i < 6; i++) late.AdvanceLayer();
        Assert.Equal(0, early.Tier);                    // 练气初期（1-3 层）
        Assert.Equal(1, mid.Tier);                      // 中期（4-6 层）
        Assert.Equal(2, late.Tier);                     // 后期（7-9 层）

        // 灵稻生食（凡品·转化 50%）：初期 50% · 中期 25% · 后期 12%——越往后越不顶
        world.EndowForTest(early, 100);
        world.EndowForTest(mid, 100);
        world.EndowForTest(late, 100);
        Assert.Equal(50, world.EatRawHerb(early, Qi.Of(100), 50).Ingested.Strands); // 50%×100%
        Assert.Equal(25, world.EatRawHerb(mid, Qi.Of(100), 50).Ingested.Strands);   // 50%×50%
        Assert.Equal(12, world.EatRawHerb(late, Qi.Of(100), 50).Ingested.Strands);  // 50%×25%
        Assert.True(world.Audit().Passed);              // 散佚全归天——一缕不灭

        // 丹按品阶对口：后期（tier 2）吃二阶固元丹全额、吃一阶凝元丹对折
        world.EndowForTest(late, 300);                  // 造局来路：随身灵气让位给丹（账才平——丹不凭空生）
        late.Spend(Qi.Of(300));
        late.ReceivePill(new Pill("固元丹", Qi.Of(200), 2));
        late.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));
        var (good, wasteNone) = world.EatPill(late, late.Pills[0]);
        Assert.Equal(200, good.Strands);                // 对口——全额蕴藏
        Assert.Equal(0, wasteNone.Strands);
        var (low, wasteHalf) = world.EatPill(late, late.Pills[0]);
        Assert.Equal(50, low.Strands);                  // 低一阶——对折
        Assert.Equal(50, wasteHalf.Strands);            // 浪费的那半当场散归天（买错丹的学费）
        Assert.True(world.Audit().Passed);

        // 越级服药不折：初期小子吃二阶固元丹——全额（贵是经济的事，天不打折）
        world.EndowForTest(early, 200);                 // 造局来路同上
        early.Spend(Qi.Of(200));
        early.ReceivePill(new Pill("固元丹", Qi.Of(200), 2));
        var (earlyGood, earlyWaste) = world.EatPill(early, early.Pills[0]);
        Assert.Equal(200, earlyGood.Strands);
        Assert.Equal(0, earlyWaste.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 药一_灵根定炼化速度_天根化丹快伪根化药慢()
    {
        // 2026-12-23 拍板「炼化速度也加一个比例」：「资质决定消化速度」的字面化——
        // 炼化期÷灵根倍率（至少一息，凡根即原值）：同一粒丹，天根 5 息化毕、伪根 24 息才化完
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(71));
        var heaven = world.BirthMortal("天根子", null, new SpiritRoot("天品灵根", 2.2, 100));
        var fake = world.BirthMortal("伪根子", null, new SpiritRoot("伪根", 0.5, 100));
        world.EndowForTest(heaven, 200);
        heaven.Spend(Qi.Of(200));                    // 造局来路：丹不凭空生
        heaven.ReceivePill(new Pill("凝元丹", Qi.Of(200), 2));
        world.EndowForTest(fake, 200);
        fake.Spend(Qi.Of(200));
        fake.ReceivePill(new Pill("凝元丹", Qi.Of(200), 2));

        world.EatPill(heaven, heaven.Pills[0]);      // tier 0 越级服药——全额（速度是另一码事）
        world.EatPill(fake, fake.Pills[0]);
        Assert.Equal(200, heaven.Digesting.Strands);
        Assert.Equal(200, fake.Digesting.Strands);

        for (var i = 0; i < 4; i++) { heaven.AgeOneTick(); heaven.TickDigest(); }
        Assert.Equal(0, heaven.Qi.Strands);          // 4 息未到——天根还在化
        heaven.AgeOneTick();
        Assert.Equal(200, heaven.TickDigest().Strands); // 第 5 息：12/2.2≈5——天根化毕（半年）
        Assert.Equal(200, heaven.Qi.Strands);

        for (var i = 0; i < 23; i++) { fake.AgeOneTick(); fake.TickDigest(); }
        Assert.Equal(0, fake.Qi.Strands);            // 23 息——伪根还在化（12/0.5＝24）
        fake.AgeOneTick();
        Assert.Equal(200, fake.TickDigest().Strands); // 第 24 息——伪根才化完（整整两年）
        Assert.Equal(200, fake.Qi.Strands);
        Assert.True(world.Audit().Passed);           // 快的只是时间，不是灵气——账平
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
    public void 药二_三地三味分流_各田只长一味()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plotA = new FarmPlot(FarmRules.Standard, wallet, "田一", "种植地一", "碧穗参");
        var plotB = new FarmPlot(FarmRules.Standard, wallet, "田二", "种植地二", "垂柳芝");
        var plotC = new FarmPlot(FarmRules.Standard, wallet, "田三", "种植地三", "寒泉莲");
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

    [Fact]
    public void 丹方分阶_各用各的材料_高阶好药只入高阶丹()
    {
        // 2026-12-24 拍板「不同等级要用不同的丹，自然需要不同的材料，多一些材料」：
        // 四阶丹方用料互不相同，碧穗参/垂柳芝/寒泉莲只入低阶丹，赤阳果/紫髓芝/玉髓莲只入九转金丹。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(71));
        var market = world.OpenMarket("炼制地");
        var alchemist = world.BirthMortal("丹师");
        alchemist.LearnManual(EmergenceCatalog.Tier1PillRecipe);
        alchemist.LearnManual(EmergenceCatalog.CorePillRecipe);

        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 1600);
        donor.Spend(Qi.Of(1600));
        market.DonateGoodsForTest(Qi.Of(100), "碧穗参"); // 低阶料：碧 1 株
        market.DonateGoodsForTest(Qi.Of(150), "垂柳芝"); // 柳 1 朵
        Assert.False(market.HasIngredientsFor("九转金丹")); // 低阶料齐也炼不出九转金丹
        Assert.Null(market.CraftPill(alchemist, "九转金丹")); // 高阶丹要高阶好药

        market.DonateGoodsForTest(Qi.Of(300), "赤阳果"); // 高阶料：赤 1 枚
        market.DonateGoodsForTest(Qi.Of(450), "紫髓芝"); // 紫 1 株
        market.DonateGoodsForTest(Qi.Of(600), "玉髓莲"); // 玉 1 朵
        var core = market.CraftPill(alchemist, "九转金丹");
        Assert.NotNull(core);
        Assert.Equal(1350, core!.Qi.Strands);           // 300＋450＋600
        Assert.Equal(0, market.GranaryOf("赤阳果").Strands);
        Assert.Equal(0, market.GranaryOf("紫髓芝").Strands);
        Assert.Equal(0, market.GranaryOf("玉髓莲").Strands);
        Assert.Equal(100, market.GranaryOf("碧穗参").Strands); // 低阶料分毫未动
        Assert.Equal(150, market.GranaryOf("垂柳芝").Strands);

        var tier1 = market.CraftPill(alchemist, "凝元丹");
        Assert.NotNull(tier1);
        Assert.Equal(100, tier1!.Qi.Strands);
        Assert.Equal(150, market.GranaryOf("垂柳芝").Strands);

        // 丹价按各丹蕴灵折石×1.5（1 石＝1 灵气）：凝元 150 石、固元 375 石、筑基 675 石、九转 2025 石
        var r = AlchemyRules.Standard;
        Assert.Equal(150, ChiefMarket.PillPrice(r, new Pill("凝元丹", Qi.Of(100), 1)));
        Assert.Equal(375, ChiefMarket.PillPrice(r, new Pill("固元丹", Qi.Of(250), 2)));
        Assert.Equal(675, ChiefMarket.PillPrice(r, new Pill("筑基丹", Qi.Of(450), 3)));
        Assert.Equal(2025, ChiefMarket.PillPrice(r, core));
        Assert.Equal(1, r.IngredientsOf("凝元丹").Count); // 一味
        Assert.Equal(2, r.IngredientsOf("固元丹").Count); // 二味
        Assert.Equal(3, r.IngredientsOf("筑基丹").Count); // 三味
        Assert.Equal(3, r.IngredientsOf("九转金丹").Count); // 三味高阶
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 百工谱_十六方_器料守恒_灵符改绘符引封_品阶价差_点对点付工费()
    {
        // 2026-12-24「矿石/符材/兽材全量接进灵符/仙剑/法器，最好能用的都用上」＋同日重拍
        // 「灵符=储能消耗品：绘符直接从天地引灵入符纸、代价=当天锁灵、符纸符笔两个材料」：
        // 仙剑/法器/符笔十二方＝合炼同口径（器蕴灵＝各料之和，不增一缕）；灵符四方＝符身＋引灵封存。
        Assert.Equal(16, CraftCatalog.All.Count);
        foreach (var recipe in CraftCatalog.All)
        {
            if (CraftCatalog.IsTalisman(recipe.Product)) continue; // 灵符走绘符口径——见下方专测
            var unit = GoodCatalog.Of(recipe.Product);
            Assert.NotNull(unit);
            Assert.Equal(GoodKind.Processed, unit!.Kind);
            Assert.Equal(recipe.Grade, unit.Grade);
            long inputQi = 0;
            foreach (var ing in recipe.Ingredients)
            {
                Assert.NotNull(GoodCatalog.Of(ing.Crop));
                Assert.Equal(GoodKind.Raw, GoodCatalog.Of(ing.Crop)!.Kind);
                inputQi += GoodCatalog.QiFor(ing.Crop, ing.Units);
            }
            Assert.Equal(unit.QiPerUnit, inputQi); // 加工不增一缕
        }
        // 品阶溢价：一阶 70%、二阶 90%、三阶 120%、四阶 160%
        Assert.Equal(1530, CraftCatalog.PriceOf(CraftCatalog.Of("聚灵符")!, 900));   // 900×1.7＝1530 石
        Assert.Equal(2280, CraftCatalog.PriceOf(CraftCatalog.Of("护身符")!, 1200));  // 1200×1.9＝2280
        Assert.Equal(3960, CraftCatalog.PriceOf(CraftCatalog.Of("破煞符")!, 1800));  // 1800×2.2＝3960
        Assert.Equal(12480, CraftCatalog.PriceOf(CraftCatalog.Of("诛仙剑")!, 4800)); // 4800×2.6＝12480
        Assert.Equal(6240, CraftCatalog.PriceOf(CraftCatalog.Of("万魂幡")!, 2400));  // 2400×2.6＝6240

        // 器方合造（以青锋剑为例——合炼守恒照旧）：铁矿石 10 块（10×60＝600 缕）→ 青锋剑 1 柄 600 缕
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(73));
        var market = world.OpenMarket("炼制地");
        var artisan = world.BirthMortal("器师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 600);
        donor.Spend(Qi.Of(600));
        market.DonateGoodsForTest(Qi.Of(600), "铁矿石");
        Assert.True(market.HasCraftIngredientsFor("青锋剑"));
        Assert.Null(market.CraftGood(artisan, "聚灵符")); // 灵符不走合炼——CraftGood 门禁挡下

        world.EndowMarketForTest(market, 420); // 市备 420 石现钱付工费（来路：钱包封灵→市）
        var made = market.CraftGood(artisan, "青锋剑");
        Assert.NotNull(made);
        Assert.Equal(600, made!.Qi.Strands);
        Assert.Equal(1, made.Grade);
        Assert.Equal(0, market.GranaryUnitsOf("铁矿石"));
        Assert.Equal(420, artisan.Stones);    // 工费＝成品价 1020 − 原料平价 600 ＝ 420 石，市→器师点对点
        Assert.Equal(0, market.StoneStock);
        Assert.Single(market.PillShelf);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 绘符_引灵封存_锁灵代价_符笔工费_买符挡劫归天()
    {
        // 2026-12-24 拍板「灵符是储能装置，但是消耗品，不是被吸收的。修士绘符直接从天地采集灵气到
        // 符纸。代价是修士当天的灵气被锁住——类似受伤，但总灵气不变。符纸和符笔两个材料」：
        //   • 符含灵气＝符身（符纸 50）＋引灵（天地钱包直取 850）＝ 900——封存守恒，一缕不多；
        //   • 绘符人锁灵 12 息（总灵气不变，战力伤员口径）；符笔耐 24 画，磨废 550 缕归天；
        //   • 工费＝符价 1530 − 符含灵气平价 900 ＝ 630 石，自市钱袋点对点付绘符人；
        //   • 买符者持符护身：遇劫符化做功归天（RobberyWarded），人袋两全——**不是被吸收的**。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(73));
        var market = world.OpenMarket("炼制地");
        var artisan = world.BirthMortal("器师");

        // 造笔（合炼守恒）：灵墨 1＋朱砂 1＋妖筋 1＋妖兽血 1 ＝ 550 缕 → 符笔 1 支 550 缕
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 550);
        donor.Spend(Qi.Of(550));
        market.DonateGoodsForTest(Qi.Of(150), "灵墨");
        market.DonateGoodsForTest(Qi.Of(120), "朱砂");
        market.DonateGoodsForTest(Qi.Of(180), "妖筋");
        market.DonateGoodsForTest(Qi.Of(100), "妖兽血");
        Assert.True(market.HasCraftIngredientsFor(TalismanRules.BrushName));
        var brush = market.CraftGood(artisan, TalismanRules.BrushName);
        Assert.NotNull(brush);
        Assert.Equal(550, brush!.Qi.Strands);

        // 器师买笔装笔：笔之灵气并入笔格（占盘不变），架上无笔、器师 BrushDurability＝24
        world.MintStonesForTest(artisan, 1000);
        var boughtBrush = market.BuyPill(artisan, TalismanRules.BrushName);
        Assert.NotNull(boughtBrush);
        Assert.True(world.EquipBrush(artisan, boughtBrush!));
        Assert.Equal(550, artisan.BrushQi.Strands);
        Assert.Equal(TalismanRules.BrushDurabilityDraws, artisan.BrushDurability);

        // 符身入库（符纸 1 张＝50 缕）
        world.EndowForTest(donor, 50);
        donor.Spend(Qi.Of(50));
        market.DonateGoodsForTest(Qi.Of(50), "符纸");
        Assert.True(market.HasCraftIngredientsFor("聚灵符"));

        // 绘符：无锁可画 → 引灵 850 自天地钱包直取（留底 3000），符含灵气＝50＋850＝900
        // （先给器师备 500 缕随身灵气——验锁灵战力口径用）
        world.EndowForTest(artisan, 500);
        world.EndowMarketForTest(market, 630); // 市备 630 石现钱付工费
        var walletBefore = world.WalletBalance.Strands;
        var talisman = world.CraftTalisman(market, artisan, "聚灵符");
        Assert.NotNull(talisman);
        Assert.Equal(900, talisman!.Qi.Strands);
        Assert.Equal(1, talisman.Grade);
        Assert.Equal(walletBefore - 850, world.WalletBalance.Strands); // 天地钱包直取 850（引灵）
        Assert.Equal(0, market.GranaryUnitsOf("符纸"));                 // 符身一单位并入符
        Assert.Equal(695, artisan.Stones);     // 1000 − 笔价 935 ＋ 工费 630（符价 1530 − 平价 900）
        Assert.Single(market.PillShelf);
        // 锁灵：总灵气不变（500 缕一缕不动），锁的是可用性——不再绘、战力伤员口径（只剩修为＋血气）
        Assert.True(artisan.QiLockedUntil > world.Tick);
        Assert.Equal(500, artisan.Qi.Strands);  // 类受伤但总灵气不变——账上零转账
        Assert.Equal(5, world.StrengthOf(artisan)); // 战力伤员口径：随身灵气不计（0 修为＋5 血气）
        Assert.Null(world.CraftTalisman(market, artisan, "聚灵符")); // 锁灵期不再绘（一天一画）
        // 笔耗一画：24 → 23
        Assert.Equal(TalismanRules.BrushDurabilityDraws - 1, artisan.BrushDurability);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 买符护身（消耗品——持有待险，不是被吸收的）
        var buyer = world.BirthMortal("买家");
        world.MintStonesForTest(buyer, 1530);
        var bought = market.BuyPill(buyer, "聚灵符");
        Assert.NotNull(bought);
        Assert.Equal(0, buyer.Stones);
        Assert.Single(buyer.Pills);
        Assert.Equal(0, buyer.Qi.Strands);   // 符在身不入体——一缕未增（吸收的是丹，不是符）
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 用符挡劫：符化做功归天（900 缕回钱包），劫修空手而退、人袋两全
        var robber = world.BirthMortal("劫修");
        world.EndowForTest(robber, 100_000); // 劫修实力碾压——若非符挡，苦主必死
        var walletBeforeWard = world.WalletBalance.Strands;
        var rr = world.Ambush(robber, buyer);
        Assert.True(rr.Warded);
        Assert.False(rr.RobberWon);
        Assert.Equal(0, rr.StonesLooted);
        Assert.Empty(buyer.Pills);                                    // 符报废
        Assert.Equal(walletBeforeWard + 900, world.WalletBalance.Strands); // 做功归天——一缕不灭
        Assert.True(world.Cultivators.Contains(buyer));               // 人袋两全
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}