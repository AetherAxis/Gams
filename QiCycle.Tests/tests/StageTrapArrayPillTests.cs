using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阵④-困兽阵＋丹⑰-聚气丹验收（2026-12-28 拍板「继续……符，器，阵，丹……要保持平衡」续批）：
///   • 困兽阵（守转猎阵·阵旗 360＋妖筋 2 条 360＝720 缕·价 1368 灵晶·阵眼 2 枚）：
///     游兽袭布阵据点时受困——不袭人亦不遁走，滞留阵中待人猎之（兽袭转狩猎机缘）；
///     阵力有尽：困 24 息自破——破困兽遁走、蕴灵归天（同迷雾迷失口径）；
///   • 聚气丹（小说《符道之祖》聚气丹·一阶补气族入门档·灵米×3＝300 缕·价 450 灵晶）：
///     补气族三档齐（聚气 300→补气 850→回灵 1500）——择丹「够补缺口最小丹优先」有了 T1 档。
/// </summary>
public class StageTrapArrayPillTests
{
    private static WildsWorld NewWorld(ulong seed = 7)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    /// <summary>注资入药（FeedPill 同构）：pill 入身先自钱包注资——随身丹是载体占盘，须有钱路来路，审计才平。</summary>
    private static void FundPill(WildsWorld world, Cultivator m, string name)
    {
        var spec = GoodCatalog.Of(name);
        world.EndowForTest(m, spec.QiPerUnit);
        m.Spend(Qi.Of(spec.QiPerUnit));
        m.ReceivePill(new Pill(name, Qi.Of(spec.QiPerUnit), spec.Grade));
    }

    /// <summary>兽袭单兽据点：每息来兽（上限 1）——来兽蕴灵 5000，凡人必败。</summary>
    private static WildsWorld NewBeastWorld(ulong seed)
    {
        var world = new WildsWorld(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));
        world.RegisterSite(new WildsSiteRules("困兽地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 5000, WanderingBeastQiMax: 5000));
        return world;
    }

    [Fact]
    public void 内容包_聚气丹与困兽阵_口径守恒_价随阶溢价()
    {
        // 聚气丹：灵米×3＝300 缕守恒——一阶补气族入门档；丹价＝蕴灵×1.5＝450 灵晶
        Assert.Equal(("聚气丹", "粒", 300, 1, GoodKind.Processed, "丹药"),
            (GoodCatalog.Of("聚气丹").Crop, GoodCatalog.Of("聚气丹").Unit, GoodCatalog.Of("聚气丹").QiPerUnit,
             GoodCatalog.Of("聚气丹").Grade, GoodCatalog.Of("聚气丹").Kind, GoodCatalog.Of("聚气丹").Family));
        var juQi = AlchemyRules.Standard.IngredientsOf("聚气丹");
        var ing = Assert.Single(juQi);
        Assert.Equal(("灵米", 3), (ing.Crop, ing.Units));
        Assert.Equal(300, juQi.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(2, ContentPack.MasteryOf("聚气丹"));
        Assert.Empty(RecipeTierRules.Validate("聚气丹", juQi)); // 配方对齐律——灵米 T1＝方段 T1
        Assert.True(AlchemyRules.IsReplenishPill("聚气丹")); // 补气族（pillRole=supplement）——择丹候选自动收录
        Assert.Equal(450, ChiefMarket.PriceOfPill(AlchemyRules.Standard, new Pill("聚气丹", Qi.Of(300), 1)));

        // 困兽阵：阵旗 360＋妖筋 2 条 360＝720 缕守恒——二阶 90% 溢价 → 价 1368、工费 648、阵眼 2 枚
        Assert.Equal(("困兽阵", "座", 720, 2, GoodKind.Processed, "阵法"),
            (GoodCatalog.TrapArray.Crop, GoodCatalog.TrapArray.Unit, GoodCatalog.TrapArray.QiPerUnit,
             GoodCatalog.TrapArray.Grade, GoodCatalog.TrapArray.Kind, GoodCatalog.TrapArray.Family));
        var trap = CraftCatalog.Of("困兽阵")!;
        Assert.Equal(720, trap.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(1368, CraftCatalog.PriceOf(trap, 720));
        Assert.Equal(648, ArrayRules.CraftFeeOf("困兽阵"));
        Assert.Equal(2, ArrayRules.EyeStonesOf("困兽阵"));
        Assert.True(ArrayRules.IsArray("困兽阵"));
    }

    [Fact]
    public void 困兽阵_游兽受困不袭人_滞留阵中待人猎之_猎户猎杀分解_账平()
    {
        var world = NewBeastWorld(3);
        var victim = world.BirthMortal("种田人", "困兽地");
        world.PlaceTrapArray("困兽地");
        // 三阵可共存（不同阵型不互斥——防威/防窥/困兽各管各的）
        Assert.True(world.PlaceGuardArray("困兽地"));
        Assert.True(world.PlaceMistArray("困兽地"));
        world.DequeueEvents();

        world.EvolveOneTick(); // 兽至窥一息
        world.EvolveOneTick(); // 次息欲袭——受困（不袭人不遁走）

        Assert.Contains(victim, world.Cultivators);   // 人无伤
        var beast = Assert.Single(world.Beasts);      // 兽滞留阵中
        Assert.True(beast.TrappedSinceTick >= 0);     // 受困起记
        for (var i = 0; i < 5; i++) world.EvolveOneTick(); // 困中滞留——不破困不袭人
        Assert.Contains(victim, world.Cultivators);
        Assert.Single(world.Beasts);

        // 困而猎之：猎户到场猎杀——杀兽分解照常（困阵不拦猎、只拦袭人）
        var hunter = world.BirthMortal("猎户", "困兽地");
        world.EndowForTest(hunter, 6000); // 实力压兽（蕴灵 5000）——猎得动
        Assert.True(world.HuntBeast(world.Beasts.Single(), hunter));
        Assert.DoesNotContain(beast, world.Beasts);   // 兽亡
        Assert.Contains(hunter, world.Cultivators);   // 猎户胜
        Assert.Contains(victim, world.Cultivators);   // 种田人始终无伤
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 困而猎之：蕴灵与掉落逐缕易主
    }

    [Fact]
    public void 困兽阵_困久自破_24息破困遁走_蕴灵归天_账平()
    {
        var world = NewBeastWorld(5);
        var victim = world.BirthMortal("种田人", "困兽地");
        world.PlaceTrapArray("困兽地");
        world.DequeueEvents();
        var walletBefore = world.WalletBalance.Strands;

        world.EvolveOneTick(); // 兽至窥一息
        world.EvolveOneTick(); // 次息欲袭——受困
        var beast = Assert.Single(world.Beasts);

        for (var i = 0; i < 23; i++) world.EvolveOneTick(); // 困中 23 息——阵力未尽仍滞留
        Assert.Contains(beast, world.Beasts);
        Assert.Contains(victim, world.Cultivators);   // 全程无人被袭
        world.EvolveOneTick();                        // 第 24 息——困久自破

        Assert.DoesNotContain(beast, world.Beasts);   // 破困兽遁走
        Assert.Contains(victim, world.Cultivators);
        // 兽躯蕴灵归天（同迷雾迷失口径）——兽来时自钱包 Draw 5000、破困时归还 5000：来去净零（守恒）
        Assert.Equal(walletBefore, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 聚气丹_服后全额补气300_蕴藏到期到账_不受层段折扣_账平()
    {
        var world = NewWorld(11);
        var m = world.BirthMortal("聚气客", "旷野");
        FundPill(world, m, "聚气丹");
        Assert.Equal(300, m.Pills.Single(p => p.Name == "聚气丹").Qi.Strands);
        Assert.True(world.Audit().Passed);
        world.DequeueEvents();

        // 凡人（Tier 0）服一阶聚气丹：错层食闸对补气丹族豁免——全额 300 入蕴藏、到期全额到账
        var (ingested, wasted) = world.EatPill(m, m.Pills.Single(p => p.Name == "聚气丹"));
        Assert.Equal(300, ingested.Strands);
        Assert.Equal(0, wasted.Strands);
        Assert.Equal(300, m.Digesting.Strands);
        for (var i = 0; i < 48; i++) { m.AgeOneTick(); m.TickDigest(); }
        Assert.Equal(300, m.Qi.Strands);              // 全额 300 缕到账（不受层段折扣）
        Assert.DoesNotContain(m.Pills, p => p.Name == "聚气丹");
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 丹入体＝载体易主，账分毫不动
    }
}
