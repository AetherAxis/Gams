using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 练气三段套娃·中后期子门（破障丹）＋练气中后期防御阵（迷雾阵）验收（2026-12-28 拍板）：
///   • 子门：练气六层末→七层须破障丹——同境之内段与段之间的门（不换境）；
///     门成＝一粒子门丹丹气＋本层需求整笔炼入修为、层进一；门败＝子门丹白吃归天＋修为回吐六成（留层）＋限次记一＋冷却；
///     破障丹在临门层为对口丹（全额 550 缕），他层非对口折半；
///   • 迷雾阵：阵旗×1＋妖筋×1 合阵（妖筋为粮仓生料），mastery 3 败成阵、工费 378、阵眼灵晶 2 枚；
///     布于据点后兽袭 50% 概率迷失不袭（兽躯蕴灵归天、人不死）。
/// </summary>
public class StageSubGateMistTests
{
    private sealed class ScriptedRng(params double[] rolls) : IRng
    {
        private int _i;
        public double NextDouble() => rolls[Math.Min(_i++, rolls.Length - 1)];
        public double NextRange(double min, double max) => min;
        public long NextLong(long min, long max) => min;
    }

    private static SpiritRoot Root(double mult) => new($"测试根×{mult}", mult, 100);

    private static WildsWorld NewWorld(IRng rng)
        => new(WildsRules.Standard, Qi.Of(100_000), rng);

    private static Cultivator NewSixthLayer(WildsWorld world)
    {
        var m = world.BirthMortal("六层客", null, Root(1.0));
        m.StartCultivationForTest();
        for (var i = 0; i < 5; i++) m.AdvanceLayer(); // 炼气六层（index 5）
        while (m.AgeInTicks < 200) m.AgeOneTick();       // 子门窗口内（15~80 岁）
        return m;
    }

    private static void FeedPill(WildsWorld world, Cultivator m, string pillName)
    {
        var spec = GoodCatalog.Of(pillName);
        world.EndowForTest(m, spec.QiPerUnit);
        m.Spend(Qi.Of(spec.QiPerUnit));
        m.ReceivePill(new Pill(pillName, Qi.Of(spec.QiPerUnit), spec.Grade));
        world.EatPill(m, m.Pills.First(p => p.Name == pillName));
        while (m.Digesting.IsPositive) { m.AgeOneTick(); m.TickDigest(); }
    }

    [Fact]
    public void 子门_练气六层末_须破障丹_一粒化毕破门入七层_守恒()
    {
        var world = NewWorld(new ScriptedRng(0.1));
        var m = NewSixthLayer(world);
        Assert.True(world.Cultivation.IsAtSubGate(0, 5));
        Assert.Equal("破障丹", world.Cultivation.SubGatePillFor(0, 5));
        Assert.Null(world.Cultivation.SubGatePillFor(0, 4)); // 五层（入六层）无子门——子门只在段末层

        var need = world.RootNeedOf(m);
        world.EndowForTest(m, need + 550); // 普通灵气足够（含一粒子门丹分量）——但未服破障丹
        Assert.Equal(CultivateResult.AtSubGate, world.Cultivate(m)); // 层进封在子门：改走 SubGateBreakthrough
        Assert.Equal(BreakthroughResult.NoPill, world.SubGateBreakthrough(m));
        Assert.Equal(5, m.Layer);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        FeedPill(world, m, "破障丹"); // 临门对口：一粒丹气全额 550 化毕在手
        Assert.Equal(550, m.PillQiStrandsOf("破障丹"));
        var qiBefore = m.Qi.Strands;
        var invBefore = m.Invested.Strands;
        world.DequeueEvents();

        var result = world.SubGateBreakthrough(m);

        Assert.Equal(BreakthroughResult.Success, result);
        Assert.Equal(6, m.Layer);            // 层进一：七层（同境之内——不换境）
        Assert.Equal(0, m.RealmIndex);
        Assert.Equal(0, m.SubGateAttempts);
        Assert.Equal(0, m.SubGateCooldown);
        Assert.Equal(0, m.PillQiStrandsOf("破障丹"));
        Assert.Equal(qiBefore - need - 550, m.Qi.Strands);
        Assert.Equal(invBefore + need + 550, m.Invested.Strands);
        var ev = Assert.Single(world.DequeueEvents().OfType<SubGateBroken>());
        Assert.Equal(6, ev.NewLayer);
        Assert.Equal(need + 550, ev.Refined.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 子门_破障丹白吃_修为回吐六成_留层_限次记一_冷却一年()
    {
        var world = NewWorld(new ScriptedRng(0.9)); // 子门成数 80%——0.9 必败
        var m = NewSixthLayer(world);
        var need = world.RootNeedOf(m);
        world.EndowForTest(m, need * 2);
        m.Refine(Qi.Of(need)); // 造局：本层修为已炼入一份（闯门败回吐有据可扣）
        var invBefore = m.Invested.Strands;
        FeedPill(world, m, "破障丹");
        var qiBefore = m.Qi.Strands;
        var walletBefore = world.WalletBalance.Strands;
        world.DequeueEvents();

        var result = world.SubGateBreakthrough(m);

        var loss = need * 6 / 10;
        Assert.Equal(BreakthroughResult.Fail, result);
        Assert.Equal(5, m.Layer);                            // 留层（不跌层）
        Assert.Equal(1, m.SubGateAttempts);                  // 限次记一
        Assert.Equal(12, m.SubGateCooldown);                 // 门后冷却一年
        Assert.Equal(0, m.PillQiStrandsOf("破障丹"));        // 丹气白吃归天
        Assert.Equal(qiBefore - 550, m.Qi.Strands);          // 本层需求灵气留身（重修之资）
        Assert.Equal(invBefore - loss, m.Invested.Strands);  // 修为回吐六成
        Assert.Equal(walletBefore + 550 + loss, world.WalletBalance.Strands);
        var ev = Assert.Single(world.DequeueEvents().OfType<SubGateFailed>());
        Assert.Equal(550, ev.Dissipated.Strands);
        Assert.Equal(1, ev.AttemptNo);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        Assert.Equal(BreakthroughResult.Cooldown, world.SubGateBreakthrough(m)); // 冷却未过
        for (var i = 0; i < 5; i++) m.SpendSubGateAttempt();
        Assert.Equal(BreakthroughResult.OutOfAttempts, world.SubGateBreakthrough(m)); // 限次用尽
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 子门_破障丹临门对口全额_他层非对口折半()
    {
        // 临门层（六层末）：对口全额 550 缕
        var atGate = NewWorld(new ScriptedRng(0.1));
        var m6 = NewSixthLayer(atGate);
        FeedPill(atGate, m6, "破障丹");
        Assert.Equal(550, m6.PillQiStrandsOf("破障丹"));
        Assert.True(atGate.Audit().Passed, atGate.Audit().ToString());

        // 他层/他境（筑基 Tier 3 吃二阶破障丹·非对口）：层段折扣 50% → 275 缕
        var offGate = NewWorld(new ScriptedRng(0.1));
        var mHigh = offGate.BirthMortal("筑基客", null, Root(1.0));
        mHigh.AdvanceRealm(2400);
        mHigh.StartCultivationForTest();
        Assert.False(offGate.Cultivation.IsAtSubGate(mHigh.RealmIndex, mHigh.Layer));
        FeedPill(offGate, mHigh, "破障丹");
        Assert.Equal(275, mHigh.PillQiStrandsOf("破障丹"));
        Assert.True(offGate.Audit().Passed, offGate.Audit().ToString());
    }

    [Fact]
    public void 迷雾阵_阵旗加妖筋_三败成阵_买阵自布_与护山阵共存_账平()
    {
        Assert.True(ArrayRules.IsArray(ArrayRules.MistArrayName));
        Assert.Equal(2, ArrayRules.EyeStonesOf(ArrayRules.MistArrayName));
        Assert.Equal(3, ContentPack.MasteryOf(ArrayRules.MistArrayName));
        Assert.Equal(378, ArrayRules.CraftFeeOf(ArrayRules.MistArrayName));

        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(17));
        world.RegisterSite(new WildsSiteRules("聚居地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999, MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        var market = world.OpenMarket("聚居地");
        var artisan = world.BirthMortal("器师", "聚居地");
        artisan.MasterCraftForTest(ArrayRules.FlagName);
        artisan.MasterCraftForTest(ArrayRules.PlateName);
        var master = world.BirthMortal("阵法师", "聚居地");

        void StockMist()
        {
            // 阵旗×1（器坊成品上架）
            var flagRecipe = CraftCatalog.Of(ArrayRules.FlagName)!;
            foreach (var ing in flagRecipe.Ingredients)
            {
                var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                world.EndowForTest(artisan, qi);
                artisan.Spend(Qi.Of(qi));
                market.DonateGoodsForTest(Qi.Of(qi), ing.Crop);
            }
            Assert.NotNull(market.CraftGood(artisan, ArrayRules.FlagName));
            // 妖筋×1（粮仓生料——猎人卖入）
            var donor = world.BirthMortal("捐客", "聚居地");
            world.EndowForTest(donor, 180);
            donor.Spend(Qi.Of(180));
            market.DonateGoodsForTest(Qi.Of(180), "妖筋");
        }

        // 三败方成（mastery 3）：未掌握必败——料废归天、记一败
        for (var fail = 1; fail <= 3; fail++)
        {
            StockMist();
            var walletBefore = world.WalletBalance.Strands;
            Assert.Null(market.CraftArray(master, ArrayRules.MistArrayName));
            Assert.Equal(fail, master.CraftFailsOf(ArrayRules.MistArrayName));
            Assert.DoesNotContain(market.PillShelf, p => p.Name == ArrayRules.MistArrayName);
            world.DrainMarketsCraftWaste();
            Assert.Equal(walletBefore + 540, world.WalletBalance.Strands); // 阵旗 360＋妖筋 180 料废归天
            Assert.True(world.Audit().Passed, world.Audit().ToString());
        }
        Assert.True(master.IsCraftMastered(ArrayRules.MistArrayName, 3));

        // 成阵上架：挂价＝阵旗挂价 612＋妖筋平价 180＋工费 378＝1170
        StockMist();
        var crafted = market.CraftArray(master, ArrayRules.MistArrayName);
        Assert.NotNull(crafted);
        Assert.Equal(540, crafted!.Qi.Strands);
        Assert.Equal(1170, crafted.AskPrice);
        Assert.Equal(1, market.PillShelf.Count(p => p.Name == ArrayRules.MistArrayName));
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 住户买阵（1170＋阵眼灵晶 2）后自布于所在据点；与护山阵可共存（一防威一防窥）
        Assert.True(world.PlaceGuardArray("聚居地"));
        var owner = world.BirthMortal("住户", "聚居地");
        world.MintStonesForTest(owner, 1170 + 2);
        Assert.NotNull(market.BuyPill(owner, ArrayRules.MistArrayName));
        Assert.Equal(2, owner.Stones);
        var walletBeforePlace = world.WalletBalance.Strands;
        Assert.True(world.PlaceArrayFromBag(owner, ArrayRules.MistArrayName, site: "聚居地"));
        Assert.True(world.HasMistArrayAt("聚居地"));
        Assert.True(world.HasGuardArrayAt("聚居地"));
        Assert.Equal(0, owner.Stones);
        Assert.DoesNotContain(owner.Pills, p => p.Name == ArrayRules.MistArrayName);
        Assert.Equal(walletBeforePlace + 2, world.WalletBalance.Strands); // 阵眼灵晶做功归天
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 迷雾阵_布于据点_兽袭五成迷失不袭_兽灵归天_账平()
    {
        const int trials = 40;
        var survivors = 0;
        for (ulong seed = 1; seed <= trials; seed++)
        {
            var world = new WildsWorld(WildsRules.Standard, Qi.Of(1000), new SeededRng(seed));
            world.RegisterSite(new WildsSiteRules("迷雾地", "测试",
                MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
                MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
                WanderingBeastQiMin: 30, WanderingBeastQiMax: 30));
            var victim = world.BirthMortal("凡人", "迷雾地");
            Assert.True(world.PlaceMistArray("迷雾地"));
            world.EvolveOneTick(); // 兽至窥一息
            world.EvolveOneTick(); // 次息袭——五成概率迷失不袭
            if (world.Cultivators.Contains(victim))
            {
                survivors++;
                Assert.Equal(0, world.BeastsSlainTotal); // 迷失不袭——未杀兽、人未伤
            }
            Assert.True(world.Audit().Passed, world.Audit().ToString());
        }
        // 50% 迷失：40 局应约 20 人存活（宽松区间防随机抖动）
        Assert.InRange(survivors, 8, 32);
    }
}
