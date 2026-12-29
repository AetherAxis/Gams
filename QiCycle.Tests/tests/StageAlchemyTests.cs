using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」炼制/丹药验收（2026-12-24 二拍四方＋三拍结金丹＋四拍筑基期培元丹——丹房六方：纳气丹/凝元丹/固元丹/筑基丹/培元丹/结金丹；后增玄元丹/引气丹/补气丹）：
///   炼制【丹房六方】：纳气丹＝灵米＋灵鱼肉（200 缕·公开方）；凝元丹＝地脉参×1（100·需凝元丹方）；
///   固元丹＝墨鳞芝＋地脉参（250·公开方）；筑基丹＝月魄莲＋墨鳞芝＋地脉参（450·公开方·门丹）；
///   培元丹＝月魄莲＋赤阳果＋墨鳞芝（650·公开方·三阶·筑基期层进丹）；
///   结金丹＝赤阳果×1＋紫髓芝×1＋玉髓莲×1（1350·需结金丹方·四阶门丹）；合炼守恒——
///   丹蕴灵＝各味之和（加工不增一缕：丹是包装，附加值在形态不在灵气）；
///   丹价＝蕴灵平价折灵晶×(1＋溢价)。
///   修士·丹药【生药与丹】：直接服用生药**慢而半损**（余缕吃时当场散佚归天，转化份额
///   蕴藏两年才化）；吃丹**一年炼化、全额到账**（药力蕴藏占盘不计战力）。
///   品种分仓：两味各自成仓。
/// </summary>
public class StageAlchemyTests
{
    /// <summary>造局：两味各一单位入仓合炼一粒纳气丹（灵米 1 束 100＋灵鱼肉 1 份 100＝200 含灵气）。
    /// 来路要正：自钱包注入捐客，Spend 出来再入仓——灵气账守恒。</summary>
    private static Pill CraftOne(WildsWorld world, ChiefMarket market)
    {
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 200);
        donor.Spend(Qi.Of(200));
        market.DonateGoodsForTest(Qi.Of(100), "灵米");
        market.DonateGoodsForTest(Qi.Of(100), "灵鱼肉");
        var alchemist = world.BirthMortal("丹师");
        alchemist.MasterCraftForTest("纳气丹");
        return market.CraftPill(alchemist, "纳气丹")!;
    }

    [Fact]
    public void 炼一_两味合炼_蕴灵守恒_缺一味不成丹()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(41));
        var townMarket = world.OpenMarket("炼制地");

        // 两味各一单位寄售上架（纯交易场所：市不垫灵晶；分仓托售——1 灵晶＝1 灵气：灵米 100 灵晶/束、灵鱼肉 100）
        var farmerA = world.BirthMortal("孟小楼");
        world.EndowForTest(farmerA, 100);
        Assert.Equal(1, townMarket.SellGoodsInUnits(farmerA, 1, "灵米").Units);
        var farmerB = world.BirthMortal("柳下客");
        world.EndowForTest(farmerB, 100);
        Assert.Equal(1, townMarket.SellGoodsInUnits(farmerB, 1, "灵鱼肉").Units);
        Assert.Equal(0, farmerA.Stones);                     // 还没人买——卖家未收钱
        Assert.Equal(0, farmerB.Stones);
        Assert.Equal(0, townMarket.StoneStock);
        Assert.Equal(100, townMarket.GranaryOf("灵米").Strands); // 两味各自成仓
        Assert.Equal(100, townMarket.GranaryOf("灵鱼肉").Strands);

        // 合炼：两味各扣一单位，一粒纳气丹
        var pill = townMarket.CraftPill(null, "纳气丹");
        Assert.NotNull(pill);
        Assert.Equal("纳气丹", pill!.Name);
        Assert.Equal(200, pill.Qi.Strands);                  // 100＋100——加工守恒不增一缕
        Assert.Equal(0, townMarket.Granary.Strands);         // 两味扣净
        Assert.Single(townMarket.PillShelf);                 // 上架待售
        Assert.Equal(1, townMarket.PillsCraftedTotal);
        Assert.True(world.Audit().Passed);                   // 丹架计入市持有（坊市本质是修士）

        // 缺一味不成丹
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 100);
        donor.Spend(Qi.Of(100));
        townMarket.DonateGoodsForTest(Qi.Of(100), "灵米");
        Assert.Null(townMarket.CraftPill(null, "纳气丹"));   // 灵鱼肉缺——不成丹
        Assert.Equal(100, townMarket.Granary.Strands);       // 原料还在仓里
        Assert.Equal(1, townMarket.PillsCraftedTotal);       // 没多炼出一粒
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 炼一_丹房六方_凝元九转需诀_固元筑基培元辟谷公开()
    {
        // 2026-12-24 二拍四方，三拍「结金丹 那你入册呀」补第五方，四拍「整个筑基期也需要，筑基期专门的丹药」补第六方：
        // 纳气丹（公开口粮）/凝元丹（需凝元丹方·地脉参）/固元丹（公开·墨鳞芝＋地脉参）/
        // 筑基丹（公开门丹·月魄莲＋墨鳞芝＋地脉参）；
        // 培元丹（公开·三阶筑基期丹·月魄莲＋赤阳果＋墨鳞芝＝650 缕）；
        // 结金丹（四阶门丹·赤阳果＋紫髓芝＋玉髓莲＝1350 缕·需结金丹方——无方不炼）。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(47));
        var market = world.OpenMarket("炼制地");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 1500); // 1000＋灵米再 500＝1500（配平捐料·账平）
        donor.Spend(Qi.Of(1500));
        market.DonateGoodsForTest(Qi.Of(300), "地脉参"); // 3 株（100 缕/株）
        market.DonateGoodsForTest(Qi.Of(300), "墨鳞芝"); // 2 朵（150 缕/朵）
        market.DonateGoodsForTest(Qi.Of(200), "月魄莲"); // 1 朵（200 缕/朵）
        market.DonateGoodsForTest(Qi.Of(100), "灵米");
        market.DonateGoodsForTest(Qi.Of(100), "灵鱼肉");
        market.DonateGoodsForTest(Qi.Of(500), "灵米");      // 再 5 束——凝元丹辅味（2 败×2＋成 1×2＝6 束）
        var highDonor = world.BirthMortal("高阶捐客");
        world.EndowForTest(highDonor, 3400); // 2000＋龙纹 900＋九叶 500＝3400（配平捐料·账平）
        highDonor.Spend(Qi.Of(3400));
        market.DonateGoodsForTest(Qi.Of(600), "赤阳果"); // 2 枚（300 缕/枚）——九转×1＋培元×1
        market.DonateGoodsForTest(Qi.Of(450), "紫髓芝"); // 1 株（450 缕/株）
        market.DonateGoodsForTest(Qi.Of(600), "玉髓莲"); // 1 朵（600 缕/朵）
        market.DonateGoodsForTest(Qi.Of(200), "月魄莲"); // 再 1 朵——培元×1（筑基丹另用前 1 朵）
        market.DonateGoodsForTest(Qi.Of(150), "墨鳞芝"); // 再 1 朵——培元×1（固元/筑基另用前 2 朵）
        market.DonateGoodsForTest(Qi.Of(900), "龙纹血参"); // 1 株（900·野生主药）——结金丹×1
        market.DonateGoodsForTest(Qi.Of(500), "九叶凝神芝"); // 1 株（500·野生主药）——筑基丹×1（散炼段）
        Assert.Equal(4900, market.Granary.Strands); // 3500＋龙纹 900＋九叶 500

        var alchemist = world.BirthMortal("丹师");
        // 九拍·手艺试错：配方公开但未掌握——必败（料入炉全废挂池、记一败；mastery 满后必成）
        Assert.Null(market.CraftPill(alchemist, "凝元丹"));   // 第 1 败（mastery 2——还差一败）
        Assert.Null(market.CraftPill(alchemist, "凝元丹"));   // 第 2 败——学费烧满，此后必成（料×2 已烧）
        Assert.Equal(0, market.PillsCraftedTotal);
        world.DrainMarketsCraftWaste();                       // 学费归天（审计口径）

        alchemist.MasterCraftForTest("结金丹");             // 造局：跳过九转学习期（直接掌握）
        var core = market.CraftPill(alchemist, "结金丹");
        Assert.NotNull(core);
        Assert.Equal(2250, core!.Qi.Strands);                // 龙纹血参 900＋赤阳果 300＋紫髓芝 450＋玉髓莲 600 守恒
        Assert.Equal(4, core.Grade);
        Assert.Equal(3375, ChiefMarket.PillPrice(AlchemyRules.Standard, core)); // 2250×1.5
        Assert.Equal(0, alchemist.Stones);                   // 纯交易场所不垫工费——成交时买家付款全数分给料主与丹师
        Assert.Equal(3375, core.AskPrice);                   // 挂价＝原料平价 2250＋工费 1125
        Assert.Null(market.CraftPill(alchemist, "结金丹")); // 高阶四味已尽——缺料不成丹
        Assert.Equal(2050, market.Granary.Strands);          // 4900−2250（结金丹料）−600（凝元 2 败学费：地脉参×2＋灵米×4 归天）

        var ning = market.CraftPill(alchemist, "凝元丹");     // 已烧满 2 败（上段）——手艺成，必出
        Assert.NotNull(ning);
        Assert.Equal(300, ning!.Qi.Strands);                 // 地脉参 100＋灵米 200 守恒（2026-12-27 多味化）
        Assert.Equal(1, ning.Grade);
        Assert.Equal(450, ChiefMarket.PillPrice(AlchemyRules.Standard, ning)); // 300×1.5

        var publicSmith = world.BirthMortal("散炼");         // 散炼丹师（九拍：配方公开——手艺过了学习期即人人可炼）
        foreach (var n in new[] { "固元丹", "筑基丹", "培元丹", "纳气丹" }) publicSmith.MasterCraftForTest(n);
        // 补料（地脉参已被学费×2 与凝元成丹耗尽——散炼段重备固元/筑基之料）
        world.EndowForTest(donor, 450); donor.Spend(Qi.Of(450));  // 配平捐料（Endow+Spend＝捐额）
        market.DonateGoodsForTest(Qi.Of(300), "地脉参"); // 3 株（固元 1＋筑基 1＋余 1）
        market.DonateGoodsForTest(Qi.Of(150), "墨鳞芝"); // 1 朵（固元 1——筑基/培元用原有）
        market.DonateGoodsForTest(Qi.Of(100), "灵米");      // 纳气丹尾炉 1 束（前 7 束已被凝元 tuition/成丹耗尽）
        world.EndowForTest(donor, 100); donor.Spend(Qi.Of(100));  // 配平
        var gu = market.CraftPill(publicSmith, "固元丹");
        Assert.NotNull(gu);
        Assert.Equal(400, gu!.Qi.Strands);                   // 墨鳞芝 2×150＋地脉参 100（七拍档位纠偏：高层更贵）
        Assert.Equal(2, gu.Grade);
        Assert.Equal(600, ChiefMarket.PillPrice(AlchemyRules.Standard, gu));

        var foundation = market.CraftPill(publicSmith, "筑基丹");
        Assert.NotNull(foundation);
        Assert.Equal(950, foundation!.Qi.Strands);           // 九叶凝神芝 500＋月魄莲 200＋墨鳞芝 150＋地脉参 100
        Assert.Equal(3, foundation.Grade);
        Assert.Equal(1425, ChiefMarket.PillPrice(AlchemyRules.Standard, foundation)); // 950×1.5

        var peiyuan = market.CraftPill(publicSmith, "培元丹"); // 无诀散炼亦可——公开方
        Assert.NotNull(peiyuan);
        Assert.Equal(650, peiyuan!.Qi.Strands);              // 月魄莲 200＋赤阳果 300＋墨鳞芝 150
        Assert.Equal(3, peiyuan.Grade);
        Assert.Equal(975, ChiefMarket.PillPrice(AlchemyRules.Standard, peiyuan)); // 650×1.5
        Assert.Equal(0, publicSmith.Stones);                // 工费不预售不垫付——三粒成交时归丹师（工费全额＝料价外溢价：125/475/325）

        var ration = market.CraftPill(publicSmith, "纳气丹");
        Assert.NotNull(ration);
        Assert.Equal(200, ration!.Qi.Strands);
        Assert.Equal(6, market.PillsCraftedTotal);
        var r = AlchemyRules.Standard;
        Assert.Equal(2, r.IngredientsOf("纳气丹").Count);    // 两味：灵米×1＋灵鱼肉×1
        Assert.Equal(2, r.IngredientsOf("凝元丹").Count);    // 地脉参×1＋灵米×2（2026-12-27 多味化）
        Assert.Equal(2, r.IngredientsOf("固元丹").Count);    // 墨鳞芝×1＋地脉参×1
        Assert.Equal(4, r.IngredientsOf("筑基丹").Count);    // 九叶凝神芝×1＋月魄莲×1＋墨鳞芝×1＋地脉参×1
        Assert.Equal(3, r.IngredientsOf("培元丹").Count);    // 月魄莲×1＋赤阳果×1＋墨鳞芝×1
        Assert.Equal(4, r.IngredientsOf("结金丹").Count);  // 龙纹血参×1＋赤阳果×1＋紫髓芝×1＋玉髓莲×1
        Assert.True(world.Audit().Passed);                   // 知识不入灵气账——账分毫不动
    }

    [Fact]
    public void 炼二_买丹_灵晶对价_丹易主修士()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(43));
        var townMarket = world.OpenMarket("炼制地");
        CraftOne(world, townMarket); // 架上一粒纳气丹（蕴灵 200）

        var buyer = world.BirthMortal("孟小楼");
        world.MintStonesForTest(buyer, 300); // 1 灵晶＝1 灵气：平价 200 × 1.5 溢价 ＝ 300 灵晶（封灵占盘走钱包）
        var bought = townMarket.BuyPill(buyer, "纳气丹");

        Assert.NotNull(bought);
        Assert.Equal(0, buyer.Stones);                     // 300 灵晶整付
        Assert.Single(buyer.Pills);                        // 丹易主——修士随身携带
        Assert.Equal("纳气丹", buyer.Pills[0].Name);
        Assert.Empty(townMarket.PillShelf);                // 架上出清
        Assert.Equal(0, townMarket.StoneStock);            // 纯交易场所——买家付的 300 灵晶全归卖家（工费 100）/无主料款归天，市不留一枚
        Assert.True(world.Audit().Passed);                 // 丹从市架到人袋——持有合计不变

        // 无此丹或灵晶不足：整笔不成（丹留架上）
        CraftOne(world, townMarket);
        var poor = world.BirthMortal("穷小子");
        world.MintStonesForTest(poor, 299); // 差一灵晶
        Assert.Null(townMarket.BuyPill(poor, "结金丹")); // 架上无此丹
        Assert.Null(townMarket.BuyPill(poor, "纳气丹"));   // 299 < 300 灵晶不足
        Assert.Equal(299, poor.Stones);                    // 分文未动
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
        mortal.ReceivePill(new Pill("纳气丹", Qi.Of(300), 0));
        Assert.Equal(100, mortal.Qi.Strands);
        Assert.True(world.Audit().Passed);                 // 丹蕴灵占盘（载体）

        var (eaten, wasteFree) = mortal.EatPill(mortal.Pills[0], 12, 100); // 服丹闭关：一年炼化期（对口效率 100 由聚合根段闸算好——直调即传终值）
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

        // 越级服药不折——收窄为「段差 ≤2 恒过」（2026-12-26 吃食侧段位校验）：初期（T0）吃
        // 一阶凝元丹（T2·差 2 卡线）——全额（贵是经济的事，天不打折）；超 +2 走错层强制折
        // （见 SourceTierTests——固元丹 T3 对初期即错层，生理规矩：低段人消化不动高段物）。
        world.EndowForTest(early, 200);                 // 造局来路同上
        early.Spend(Qi.Of(200));
        early.ReceivePill(new Pill("凝元丹", Qi.Of(200), 1));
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
    public void 药二_灵稻一作_播种收割账上带品种()
    {
        // 2026-12-24 拍板「QiCycle 只含 wiki（1~3 章）之物品」：六味灵药未入册——
        // 灵田只种灵稻（一地一作，肥瘠由地点禀赋定），秋收入仓即灵米
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plotA = new FarmPlot(FarmRules.Standard, wallet, "田一", "种植地一", "灵米");
        var plotB = new FarmPlot(FarmRules.Standard, wallet, "田二", "种植地二", "灵米");
        Assert.Equal("灵米", plotA.Crop); // 灵稻一作：田里只长这一味
        Assert.Equal("灵米", plotB.Crop);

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
        Assert.Equal("灵米", planted.Crop);    // 播种收割账上皆带品种
        Assert.Equal("灵米", harvested.Crop);
        Assert.True(plotA.Audit(Qi.Of(10_000), farmerA).Passed);
    }

    [Fact]
    public void 百工谱_八方_器料守恒_灵符改绘符引封_品阶价差_点对点付工费()
    {
        // 2026-12-24 拍板「QiCycle 只含 wiki（1~3 章）之物品」：工坊裁至 wiki 目录镜像——
        // 器（符笔/青锋剑）＋符（火球符）＋阵（阵旗/阵盘/护山阵/聚灵阵）＋法器（万魂幡，五拍回册）；
        // 丹房六方另在 AlchemyRules（成品十四方合计）。
        // 合炼同口径（器蕴灵＝各料之和，不增一缕）；火球符为净方（方上不记料——引灵 850 自自身灵气引出）；
        // 阵法组装亦守恒（旗盘是成品料）；万魂幡五料 2400 缕守恒。
        Assert.Equal(26, CraftCatalog.All.Count); // 2026-12-28 铁剑入册（凡剑第 0 阶）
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
                inputQi += GoodCatalog.QiFor(ing.Crop, ing.Units);
            }
            Assert.Equal(unit.QiPerUnit, inputQi); // 加工不增一缕（阵法组装亦守恒）
        }
        // 品阶溢价：一阶 70%——符笔 180×1.7＝306 · 青锋剑 600×1.7＝1020 · 阵旗 360×1.7＝612
        // 阵盘 660×1.7＝1122 · 聚灵阵 1020×1.7＝1734 · 护山阵 1380×1.7＝2346
        Assert.Equal(306, CraftCatalog.PriceOf(CraftCatalog.Of("符笔")!, 180));
        Assert.Equal(1020, CraftCatalog.PriceOf(CraftCatalog.Of("青锋剑")!, 600));
        Assert.Equal(612, CraftCatalog.PriceOf(CraftCatalog.Of("阵旗")!, 360));
        Assert.Equal(1122, CraftCatalog.PriceOf(CraftCatalog.Of("阵盘")!, 660));
        Assert.Equal(1734, CraftCatalog.PriceOf(CraftCatalog.Of("聚灵阵")!, 1020));
        Assert.Equal(2346, CraftCatalog.PriceOf(CraftCatalog.Of("护山阵")!, 1380));
        // 万魂幡（四阶·160%）：2400×2.6＝6240 灵晶；工费＝6240−2400＝3840 灵晶
        Assert.Equal(6240, CraftCatalog.PriceOf(CraftCatalog.Of("万魂幡")!, 2400));

        // 器方合造（以青锋剑为例——合炼守恒照旧）：铁矿石 10 块（10×60＝600 缕）→ 青锋剑 1 柄 600 缕
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(73));
        var market = world.OpenMarket("炼制地");
        var artisan = world.BirthMortal("器师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 600);
        donor.Spend(Qi.Of(600));
        market.DonateGoodsForTest(Qi.Of(600), "铁矿石");
        Assert.True(market.HasCraftIngredientsFor("青锋剑"));
        Assert.Null(market.CraftGood(artisan, "火球符")); // 灵符不走合炼——CraftGood 门禁挡下

        artisan.MasterCraftForTest("青锋剑");  // 造局掌握（九拍手艺律——器师已过学习期）
        var made = market.CraftGood(artisan, "青锋剑");
        Assert.NotNull(made);
        Assert.Equal(600, made!.Qi.Strands);
        Assert.Equal(1, made.Grade);
        Assert.Equal(0, market.GranaryUnitsOf("铁矿石"));
        Assert.Equal(1020, made.AskPrice);    // 挂价＝成品价 1020（原料平价 600＋工费 420）
        Assert.Equal(0, artisan.Stones);      // 纯交易场所不垫工费——成交时结算
        Assert.Equal(0, market.StoneStock);
        Assert.Single(market.PillShelf);

        // 买家付 1020：工费 420 点对点归器师，捐入原料的无主料款 600 归天
        var buyer = world.BirthMortal("买剑人");
        world.MintStonesForTest(buyer, 1020);
        var walletBeforeBuy = world.WalletBalance.Strands;
        Assert.NotNull(market.BuyPill(buyer, "青锋剑"));
        Assert.Equal(420, artisan.Stones);    // 工费＝成品价 1020 − 原料平价 600 ＝ 420 灵晶
        Assert.Equal(walletBeforeBuy + 600, world.WalletBalance.Strands);
        Assert.Equal(0, market.StoneStock);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 绘符_引灵封存_锁灵代价_符笔工费_买符挡劫归天()
    {
        // 2026-12-24 拍板「灵符是储能装置，但是消耗品，不是被吸收的」＋2026-12-25 拍板
        // 「改成从自己引灵才能画符，这样失败了材料+自己灵气就都没有了，当有足够吸收灵气的东西」：
        //   • 符含灵气＝引灵（自绘符人自身随身灵气 850 缕引出封存，不抽天地钱包）——封存守恒，一缕不多；
        //   • 绘符人锁灵 12 息（自身 850 缕已入符，可用性暂锁）；符笔一支终身可用、不磨废；
        //   • 对价＝符价 1445 − 符身料平价 0（净方）＝ 1445 灵晶，自市钱袋点对点付绘符人——
        //     自身引灵 850 按平价偿还＋附加值 595（符价−总蕴灵）；补气丹 850 补一画正好；
        //   • 买符者持符护身：遇劫符化做功归天（RobberyWarded），人袋两全——**不是被吸收的**。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(73));
        var market = world.OpenMarket("炼制地");
        var artisan = world.BirthMortal("器师");

        // 造笔（合炼守恒·净方）：妖筋 1 条＝180 缕 → 符笔 1 支 180 缕
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 180);
        donor.Spend(Qi.Of(180));
        market.DonateGoodsForTest(Qi.Of(180), "妖筋");
        Assert.True(market.HasCraftIngredientsFor(TalismanRules.BrushName));
        artisan.MasterCraftForTest(TalismanRules.BrushName);   // 造局掌握（九拍手艺律）
        var brush = market.CraftGood(artisan, TalismanRules.BrushName);
        Assert.NotNull(brush);
        Assert.Equal(180, brush!.Qi.Strands);

        // 器师买笔装笔：笔之灵气并入笔格（占盘不变），架上无笔、器师持笔（一支终身可用）
        world.MintStonesForTest(artisan, 1000);
        var boughtBrush = market.BuyPill(artisan, TalismanRules.BrushName);
        Assert.NotNull(boughtBrush);
        Assert.True(world.EquipBrush(artisan, boughtBrush!));
        Assert.Equal(180, artisan.BrushQi.Strands);
        Assert.True(artisan.HasBrush);

        // 绘符（火球符净方——方上不记料）：自己引灵 850 自绘符人自身随身灵气引出（不抽天地钱包）
        // （先给器师备 2000 缕随身灵气——850 入符、余 1150 验锁灵战力口径）
        world.EndowForTest(artisan, 2000);
        artisan.MasterCraftForTest("火球符");   // 造局掌握（十拍绘符手艺律——已过 2 败学习期）
        var walletBefore = world.WalletBalance.Strands;
        var talisman = world.CraftTalisman(market, artisan, "火球符");
        Assert.NotNull(talisman);
        Assert.Equal(850, talisman!.Qi.Strands);
        Assert.Equal(1, talisman.Grade);
        Assert.Equal(walletBefore, world.WalletBalance.Strands); // 自己引灵——天地钱包一缕未动
        Assert.Equal(820, artisan.Stones);     // 1000 − 笔价 306 ＋ 笔工费 126 回流（自售自买）＝820；符价 1445 挂架待成交
        Assert.Equal(1445, talisman.AskPrice);
        Assert.Equal(0, market.StoneStock);    // 纯交易场所——成交才结算
        Assert.Single(market.PillShelf);
        // 自己引灵：自身随身灵气 2000 − 850 ＝ 1150；锁灵：不再绘、战力伤员口径（只剩修为＋血气）
        Assert.True(artisan.QiLockedUntil > world.Tick);
        Assert.Equal(1150, artisan.Qi.Strands);
        Assert.Equal(5, world.StrengthOf(artisan)); // 战力伤员口径：随身灵气不计（0 修为＋5 血气）
        Assert.Null(world.CraftTalisman(market, artisan, "火球符")); // 锁灵期不再绘（一天一画）
        // 符笔一支终身可用、不磨废（灵气 180 缕与持笔状态不变）
        Assert.True(artisan.HasBrush);
        Assert.Equal(180, artisan.BrushQi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 买符护身（消耗品——持有待险，不是被吸收的）
        var buyer = world.BirthMortal("买家");
        world.MintStonesForTest(buyer, 1445);
        var bought = market.BuyPill(buyer, "火球符");
        Assert.NotNull(bought);
        Assert.Equal(0, buyer.Stones);
        Assert.Single(buyer.Pills);
        Assert.Equal(0, buyer.Qi.Strands);   // 符在身不入体——一缕未增（吸收的是丹，不是符）
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 用符挡劫：符化做功归天（850 缕回钱包），劫修空手而退、人袋两全
        var robber = world.BirthMortal("劫修");
        world.EndowForTest(robber, 100_000); // 劫修实力碾压——若非符挡，苦主必死
        var walletBeforeWard = world.WalletBalance.Strands;
        var rr = world.Ambush(robber, buyer);
        Assert.True(rr.Warded);
        Assert.False(rr.RobberWon);
        Assert.Equal(0, rr.StonesLooted);
        Assert.Empty(buyer.Pills);                                    // 符报废
        Assert.Equal(walletBeforeWard + 850, world.WalletBalance.Strands); // 做功归天——一缕不灭
        Assert.True(world.Cultivators.Contains(buyer));               // 人袋两全
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 绘符失败_直接扣材料_废符封存不回天地钱包_符笔不磨_二败后方成()
    {
        // 2026-12-25 拍板「符的失败帐，直接扣材料上，一个符师只需要一个笔啊」＋同日拍板
        // 「改成从自己引灵才能画符，这样失败了材料+自己灵气就都没有了，当有足够吸收灵气的东西」＋
        // 「失败不是归天啊，我画一个符归天还得了。这样加一个丹药吧，补气丹，这样画符配一个补气丹，就正好了」：
        //   • 符笔一支终身可用——成符/失败都不磨笔（笔之灵气 180 缕一直在笔格）；
        //   • 自身灵气不足 850 时画不成（不记败、不锁灵）——先吸足灵气才能画；
        //   • 失败账直接扣材料＋自己灵气：自身引灵 850 照出后作废、与废符封存于市废符残气格
        //     （耗损·**不回天地钱包**——不是归天），符身料按方扣仓；火球符净方无符身 →
        //     一败废自身灵气 850 缕；照常锁灵 12 息、记一败；
        //   • 满 2 败方掌握（每符方各自计），第三画成符上架（自身灵气 850 封入符）、对价 1445 灵晶照付。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(74));
        var market = world.OpenMarket("炼制地");
        var drawer = world.BirthMortal("符师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 180);
        donor.Spend(Qi.Of(180));
        market.DonateGoodsForTest(Qi.Of(180), "妖筋");
        var artisan = world.BirthMortal("器师");
        artisan.MasterCraftForTest(TalismanRules.BrushName);
        Assert.NotNull(market.CraftGood(artisan, TalismanRules.BrushName));

        world.MintStonesForTest(drawer, 1000);
        var boughtBrush = market.BuyPill(drawer, TalismanRules.BrushName);
        Assert.NotNull(boughtBrush);
        Assert.True(world.EquipBrush(drawer, boughtBrush!));
        Assert.True(drawer.HasBrush);

        // 自己灵气不足：画不成、不记败、不锁灵（须先吸收足够灵气）
        Assert.Equal(0, drawer.Qi.Strands);
        Assert.Null(world.CraftTalisman(market, drawer, "火球符"));
        Assert.Equal(0, drawer.CraftFailsOf("火球符"));
        Assert.Equal(0, drawer.QiLockedUntil);

        // 先吸足自身灵气：3000 缕（两败各耗 850、成符再封 850——三画后余 450）
        world.EndowForTest(drawer, 3000);

        // 第一败：自身引灵 850 照出后封存废符残气格——自身灵气少 850，废符耗损不回天地钱包
        var walletBefore = world.WalletBalance.Strands;
        Assert.Null(world.CraftTalisman(market, drawer, "火球符"));
        Assert.Equal(1, drawer.CraftFailsOf("火球符"));
        Assert.True(drawer.QiLockedUntil > world.Tick);
        Assert.Equal(2150, drawer.Qi.Strands);                          // 3000 − 850：自己灵气没了
        Assert.Equal(850, market.TalismanWasteStrands);                 // 封存废符（耗损载体占盘）
        Assert.Equal(walletBefore, world.WalletBalance.Strands);        // 不回天地钱包
        world.DrainMarketsCraftWaste();
        Assert.Equal(walletBefore, world.WalletBalance.Strands);        //  Drain 只结算丹/器/阵学费——绘符废符不回天
        Assert.Equal(850, market.TalismanWasteStrands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());    // 耗损载体占盘——账仍平
        Assert.True(drawer.HasBrush);
        Assert.Equal(180, drawer.BrushQi.Strands);                      // 符笔不磨
        // 锁灵期不画、不计败
        Assert.Null(world.CraftTalisman(market, drawer, "火球符"));
        Assert.Equal(1, drawer.CraftFailsOf("火球符"));

        // 第二败
        world.AdvanceTicksForTest(TalismanRules.LockTicks);
        var walletBefore2 = world.WalletBalance.Strands;
        Assert.Null(world.CraftTalisman(market, drawer, "火球符"));
        Assert.Equal(2, drawer.CraftFailsOf("火球符"));
        Assert.Equal(1300, drawer.Qi.Strands);                          // 2150 − 850
        Assert.Equal(1700, market.TalismanWasteStrands);
        Assert.Equal(walletBefore2, world.WalletBalance.Strands);
        world.DrainMarketsCraftWaste();
        Assert.Equal(walletBefore2, world.WalletBalance.Strands);
        Assert.True(drawer.HasBrush);
        Assert.Equal(180, drawer.BrushQi.Strands);

        // 满二败掌握：第三画成符上架（自身引灵 850 封存进符）、对价 1445 灵晶付符师
        world.AdvanceTicksForTest(TalismanRules.LockTicks);
        var walletBefore3 = world.WalletBalance.Strands;
        var made = world.CraftTalisman(market, drawer, "火球符");
        Assert.NotNull(made);
        Assert.Equal(850, made!.Qi.Strands);
        Assert.Equal(450, drawer.Qi.Strands);                           // 1300 − 850
        Assert.Equal(walletBefore3, world.WalletBalance.Strands);       // 成符不动天地钱包
        Assert.Single(market.PillShelf);
        Assert.Equal(694, drawer.Stones); // 1000 − 笔价 306＝694；符价 1445 挂架待买家成交后归符师
        Assert.Equal(0, market.StoneStock); // 纯交易场所——不垫对价
        Assert.Equal(1700, market.TalismanWasteStrands);                // 成功不添废符
        Assert.True(drawer.HasBrush);
        Assert.Equal(180, drawer.BrushQi.Strands);                      // 成符亦不磨笔
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 补气丹_850缕全额补自身灵气_不受层段折扣_一丹配一符正好()
    {
        // 2026-12-25 绘符再拍「失败不是归天啊……加一个丹药吧，补气丹，这样画符配一个补气丹，就正好了」：
        //   • 公开方·合炼守恒：灵米 7 束（700）＋墨鳞芝 1 朵（150）＝850 缕·二阶·mastery 3；
        //     价＝850×1.5＝1275 灵晶；工费 425 灵晶（＝丹价−原料平价）；
        //   • 服后全额补自身随身灵气 850 缕：不受层段折扣（高阶修士亦全额），不顶层进/破门；
        //   • 一符引灵 850＝一丹补气 850——画符配一丹正好（一画耗 850，一丹补 850）。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(75));
        var market = world.OpenMarket("炼制地");
        var alchemist = world.BirthMortal("丹师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 850);
        donor.Spend(Qi.Of(850));
        market.DonateGoodsForTest(Qi.Of(700), "灵米");
        market.DonateGoodsForTest(Qi.Of(150), "墨鳞芝");

        var recipe = AlchemyRules.Standard.IngredientsOf("补气丹");
        Assert.Equal(2, recipe.Count);
        Assert.Equal(850, recipe.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(850, GoodCatalog.QiFor("补气丹", 1));
        Assert.Equal(2, GoodCatalog.Of("补气丹").Grade);
        Assert.Equal(3, ContentPack.MasteryOf("补气丹"));

        alchemist.MasterCraftForTest("补气丹");
        var pill = market.CraftPill(alchemist, "补气丹");
        Assert.NotNull(pill);
        Assert.Equal(850, pill!.Qi.Strands);
        Assert.Equal(2, pill.Grade);
        Assert.Equal(0, alchemist.Stones);                         // 纯交易场所不垫工费——成交时才结算
        Assert.Equal(1275, ChiefMarket.PriceOfPill(AlchemyRules.Standard, pill)); // 挂价＝原料 850＋工费 425
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 练气后期（tier 2）服补气丹：全额 850（不受层段折扣）——一丹正好补一符引灵 850
        var drawer = world.BirthMortal("符师");
        for (var i = 0; i < 6; i++) drawer.AdvanceLayer();
        Assert.Equal(2, drawer.Tier);
        Assert.Equal(850, CraftCatalog.DrawnStrandsOf(CraftCatalog.Of("火球符")!)); // 一符引灵 850
        world.MintStonesForTest(drawer, 1275);
        var bought = market.BuyPill(drawer, "补气丹");
        Assert.NotNull(bought);
        Assert.Equal(0, drawer.Stones);
        var (ingested, wasted) = world.EatPill(drawer, bought!);
        Assert.Equal(850, ingested.Strands);
        Assert.Equal(0, wasted.Strands);
        Assert.Equal(850, drawer.Digesting.Strands);               // 蕴藏一年（凡根 12 息；伪根折半 24 息）
        for (var i = 0; i < 24; i++) { drawer.AgeOneTick(); drawer.TickDigest(); }
        Assert.Equal(850, drawer.Qi.Strands);                      // 到期全额到账——正好一画之引灵
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
