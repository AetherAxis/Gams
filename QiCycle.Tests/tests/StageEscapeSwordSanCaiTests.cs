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
/// 土遁符＋五霞剑＋三才防御阵验收（2026-12-28 拍板「土遁符需要，这样打不赢的局，不会死。
/// 五霞剑需要。三才防御阵 需要高阶的。独角青狼，五彩灵鹿 似乎也需要，先加上，未来怎么弄再说。丰富内容」）：
///   • 土遁符（T2·黄皮子皮 240＋引灵 460＝700·价 1330·净势 630）：打不赢的最后活路——
///     败路自焚做功归天、人弃袋遁地脱身（兽袭/猎兽败袋挂兽身·劫遇袋归劫修），人不死带灵气修为走；
///     非挡符——打得赢的仗不烧它（BurnWardTalisman 不在挡步烧），决斗是约战不适用；
///   • 五霞剑（T4·五矿各一＝1140·价 2964）：五行伪法器——持剑加成按品阶 30%＋5%×(grade−1)，
///     仙剑线青锋 30%→玄铁 35%→灵纹 40%→五霞 45%（力从器出·促买剑）；
///   • 三才防御阵（T4·阵旗×3＋阵盘×2＝2400·价 6240·眼 4）：守地兽威 ×50%（护山 ×75% 之上的
///     守地顶阵·同地三才优先计效），与护山/迷雾/困兽不互斥（不同阵型不互斥）。
/// </summary>
public class StageEscapeSwordSanCaiTests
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

    /// <summary>兽袭单兽据点：每息来兽（上限 1）——来兽蕴灵 5000，凡人必败（三才阵可翻盘）。</summary>
    private static WildsWorld NewBeastWorld(ulong seed)
    {
        var world = new WildsWorld(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));
        world.RegisterSite(new WildsSiteRules("遁走地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 5000, WanderingBeastQiMax: 5000));
        return world;
    }

    [Fact]
    public void 遁走符五霞剑三才阵_内容包守恒_价与工费与阵眼()
    {
        // 土遁符：黄皮子皮 240＋引灵 460＝700——二阶 90% 溢价 → 价 1330，净得 630
        var escapeSpec = GoodCatalog.Of("土遁符");
        Assert.Equal(("土遁符", "张", 700, 2, 2, GoodKind.Processed, "灵符"),
            (escapeSpec.Crop, escapeSpec.Unit, escapeSpec.QiPerUnit,
             escapeSpec.Grade, escapeSpec.Tier, escapeSpec.Kind, escapeSpec.Family));
        Assert.Equal("土遁符", CraftCatalog.EscapeTalismanName);
        var escapeRecipe = CraftCatalog.Of("土遁符")!;
        Assert.True(CraftCatalog.IsTalisman("土遁符"));
        var escapeIng = Assert.Single(escapeRecipe.Ingredients);
        Assert.Equal(("黄皮子皮", 1), (escapeIng.Crop, escapeIng.Units));
        Assert.Equal(460, CraftCatalog.DrawnStrandsOf(escapeRecipe)); // 引灵 460——配聚气丹 300＋余灵自足
        Assert.Equal(1330, CraftCatalog.PriceOf(escapeRecipe, 700));
        Assert.Empty(RecipeTierRules.Validate("土遁符", escapeRecipe.Ingredients));
        Assert.Equal(3, ContentPack.MasteryOf("土遁符"));

        // 五霞剑：五矿各一＝60＋120＋180＋300＋480＝1140——四阶 160% 溢价 → 价 2964，工费 1824
        var swordSpec = GoodCatalog.Of("五霞剑");
        Assert.Equal(("五霞剑", "柄", 1140, 4, 4, GoodKind.Processed, "仙剑"),
            (swordSpec.Crop, swordSpec.Unit, swordSpec.QiPerUnit,
             swordSpec.Grade, swordSpec.Tier, swordSpec.Kind, swordSpec.Family));
        var swordRecipe = CraftCatalog.Of("五霞剑")!;
        Assert.Equal(5, swordRecipe.Ingredients.Count);
        foreach (var (crop, qi) in new[] { ("铁矿石", 60L), ("灵铁矿", 120L), ("赤铜矿", 180L), ("玄银矿", 300L), ("岩精石", 480L) })
        {
            var ing = Assert.Single(swordRecipe.Ingredients, i => i.Crop == crop);
            Assert.Equal(1, ing.Units);
            Assert.Equal(qi, GoodCatalog.QiFor(crop, 1));
        }
        Assert.Equal(1140, swordRecipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(2964, CraftCatalog.PriceOf(swordRecipe, 1140)); // 工费 2964−1140＝1824
        Assert.Empty(RecipeTierRules.Validate("五霞剑", swordRecipe.Ingredients));
        Assert.Equal(5, ContentPack.MasteryOf("五霞剑"));

        // 三才防御阵：阵旗×3（1080）＋阵盘×2（1320）＝2400——四阶 160% 溢价 → 价 6240，工费 3840，阵眼 4 枚
        var arraySpec = GoodCatalog.Of(ArrayRules.SanCaiArrayName);
        Assert.Equal(("三才防御阵", "座", 2400, 4, 4, GoodKind.Processed, "阵法"),
            (arraySpec.Crop, arraySpec.Unit, arraySpec.QiPerUnit,
             arraySpec.Grade, arraySpec.Tier, arraySpec.Kind, arraySpec.Family));
        var arrayRecipe = CraftCatalog.Of(ArrayRules.SanCaiArrayName)!;
        Assert.Equal(2, arrayRecipe.Ingredients.Count);
        Assert.Equal(1080, GoodCatalog.QiFor("阵旗", 3));
        Assert.Equal(1320, GoodCatalog.QiFor("阵盘", 2));
        Assert.Equal(2400, arrayRecipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(6240, CraftCatalog.PriceOf(arrayRecipe, 2400)); // 工费 6240−2400＝3840
        Assert.True(ArrayRules.IsArray(ArrayRules.SanCaiArrayName));
        Assert.Equal(4, ArrayRules.EyeStonesOf(ArrayRules.SanCaiArrayName)); // 高阶守阵眼更重（聚灵/迷雾/困兽 2·护山 3·三才 4）
        Assert.Empty(RecipeTierRules.Validate(ArrayRules.SanCaiArrayName, arrayRecipe.Ingredients));
        Assert.Equal(5, ContentPack.MasteryOf(ArrayRules.SanCaiArrayName));
    }

    [Fact]
    public void 土遁符_兽袭战败遁走_弃袋挂兽身_符灵归天_人不死_账平()
    {
        var world = NewBeastWorld(3);
        var victim = world.BirthMortal("遁走人", "遁走地");
        FundPill(world, victim, CraftCatalog.EscapeTalismanName);
        world.MintStonesForTest(victim, 30);
        world.EndowForTest(victim, 100); // 随身灵气 100——遁走带走（不死线）
        world.EvolveOneTick();           // 兽至窥一息
        var walletBefore = world.WalletBalance.Strands;
        world.DequeueEvents();
        world.EvolveOneTick();           // 次息袭——105 < 5000 打不赢：土遁符自焚、弃袋遁地

        Assert.Contains(victim, world.Cultivators);            // 命在（打不赢也不死）
        Assert.Equal(100, victim.Qi.Strands);                  // 灵气修为随身带走
        Assert.Equal(0, victim.Stones);                        // 袋弃与兽（袋挂兽身同死律）
        Assert.DoesNotContain(victim.Pills, p => p.Name == CraftCatalog.EscapeTalismanName); // 符已焚
        var beast = Assert.Single(world.Beasts);               // 兽未死——得袋饱食（冷却重置）
        Assert.Equal(30, beast.CarriedBag?.Stones);
        Assert.Empty(beast.CarriedBag!.Pills);                 // 符自焚不入袋——只有灵晶随袋弃
        Assert.Equal(walletBefore + 700, world.WalletBalance.Strands); // 符灵 700 做功归天
        var events = world.DequeueEvents();
        var used = Assert.Single(events.OfType<TalismanUsed>());
        Assert.Equal(victim.Id, used.UserId);
        Assert.Equal(CraftCatalog.EscapeTalismanName, used.Product);
        Assert.Equal(700, used.ReleasedQi.Strands);
        Assert.Equal("遁走", used.Warded);
        var saved = Assert.Single(events.OfType<WildsArmorSaved>());
        Assert.Equal(CraftCatalog.EscapeTalismanName, saved.Armor);
        Assert.Equal("兽袭", saved.Versus);
        Assert.Single(events.OfType<DeathBagLicked>());        // 弃袋兽舔——袋挂兽身
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 土遁符_猎兽败亦遁走_弃袋挂兽身_猎户不死_账平()
    {
        var world = NewBeastWorld(5);
        var hunter = world.BirthMortal("猎手", "遁走地");
        FundPill(world, hunter, CraftCatalog.EscapeTalismanName);
        world.MintStonesForTest(hunter, 30);
        world.EndowForTest(hunter, 100);
        world.EvolveOneTick();                    // 兽至
        var beast = Assert.Single(world.Beasts);

        Assert.True(world.HuntBeast(beast, hunter)); // 主动猎——105 < 5000 打不赢：遁走保命（返回活着）

        Assert.Contains(hunter, world.Cultivators);
        Assert.Equal(100, hunter.Qi.Strands);
        Assert.Equal(0, hunter.Stones);
        Assert.DoesNotContain(hunter.Pills, p => p.Name == CraftCatalog.EscapeTalismanName);
        Assert.Single(world.Beasts);              // 兽未死——得袋饱食
        Assert.Equal(30, beast.CarriedBag?.Stones);
        var used = Assert.Single(world.DequeueEvents().OfType<TalismanUsed>());
        Assert.Equal((CraftCatalog.EscapeTalismanName, "遁走"), (used.Product, used.Warded));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 土遁符_劫遇遁走_袋归劫修_人命在_账平()
    {
        var world = NewWorld(11);
        var robber = world.BirthMortal("劫修");
        var victim = world.BirthMortal("苦主");
        world.EndowForTest(robber, 800);
        world.EndowForTest(victim, 100);
        world.MintStonesForTest(victim, 37);
        FundPill(world, victim, CraftCatalog.EscapeTalismanName);
        world.DequeueEvents();
        var walletBefore = world.WalletBalance.Strands;

        var result = world.Ambush(robber, victim); // 805 ≥ 105 打不赢——符自焚遁走、袋归劫修

        Assert.True(result.Resolved);
        Assert.True(result.RobberWon);
        Assert.True(result.SavedByArmor);          // 保命线（遁走保命与甲盾同口径）
        Assert.Equal(37, result.StonesLooted);     // 袋照失——劫修夺袋如常
        Assert.Contains(victim, world.Cultivators); // 命在（不走 PassAway）
        Assert.Equal(100, victim.Qi.Strands);      // 灵气修为随身带走
        Assert.Equal(37, robber.Stones);           // 劫修夺袋得灵晶
        Assert.DoesNotContain(victim.Pills, p => p.Name == CraftCatalog.EscapeTalismanName);
        Assert.Equal(walletBefore + 700, world.WalletBalance.Strands); // 符灵归天
        var events = world.DequeueEvents();
        var used = Assert.Single(events.OfType<TalismanUsed>());
        Assert.Equal(("土遁符", "遁走"), (used.Product, used.Warded));
        var saved = Assert.Single(events.OfType<WildsArmorSaved>());
        Assert.Equal(("土遁符", "劫"), (saved.Armor, saved.Versus));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 土遁符_打得赢不烧_决斗约战不适用_账平()
    {
        // 打得赢的仗不烧土遁符——它是败路的最后活路，不是遇险即烧的挡符
        var world = NewBeastWorld(7);
        var strong = world.BirthMortal("豪杰", "遁走地");
        FundPill(world, strong, CraftCatalog.EscapeTalismanName);
        world.EndowForTest(strong, 6000); // 6005 ≥ 5000——打得赢
        world.EvolveOneTick();            // 兽至窥一息——不烧符
        Assert.Contains(strong.Pills, p => p.Name == CraftCatalog.EscapeTalismanName);
        world.EvolveOneTick();            // 次息袭——人胜兽亡，符仍在身
        Assert.Contains(strong.Pills, p => p.Name == CraftCatalog.EscapeTalismanName);
        Assert.Empty(world.Beasts);
        Assert.Empty(world.DequeueEvents().OfType<TalismanUsed>());
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 决斗是约战（赌身家的公平斗）——土遁符不护：败者身死、符随袋归胜者
        var world2 = NewWorld(11);
        var winner = world2.BirthMortal("强者");
        var loser = world2.BirthMortal("弱者");
        world2.EndowForTest(winner, 800);
        world2.EndowForTest(loser, 100);
        FundPill(world2, loser, CraftCatalog.EscapeTalismanName);
        world2.DequeueEvents();
        var settled = world2.Duel(winner, loser);
        Assert.Equal(winner.Id, settled.WinnerId);
        Assert.DoesNotContain(loser, world2.Cultivators);
        Assert.Empty(world2.DequeueEvents().OfType<TalismanUsed>()); // 符未自焚（实物直拿归胜者）
        Assert.Contains(winner.Pills, p => p.Name == CraftCatalog.EscapeTalismanName);
        Assert.True(world2.Audit().Passed, world2.Audit().ToString());
    }

    [Fact]
    public void 五霞剑_持剑加成按品阶_五霞45压青锋30_账平()
    {
        var world = NewWorld();
        var bare = world.BirthMortal("赤手");
        var qingfeng = world.BirthMortal("青锋人");
        var wuxia = world.BirthMortal("五霞人");
        foreach (var m in new[] { bare, qingfeng, wuxia }) world.EndowForTest(m, 1000);
        FundPill(world, qingfeng, "青锋剑");
        FundPill(world, wuxia, "五霞剑");

        // 裸实力 1005（气 1000＋血气 5）——武装差距就是战力差距（力从器出·促买剑）
        Assert.Equal(1005, world.StrengthOf(bare));
        Assert.Equal(1005 + 1005 * 30 / 100, world.StrengthOf(qingfeng)); // 青锋T1 +30% → 1306
        Assert.Equal(1005 + 1005 * 45 / 100, world.StrengthOf(wuxia));   // 五霞T4 +45% → 1457
        Assert.True(world.StrengthOf(wuxia) > world.StrengthOf(qingfeng));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 铁剑_凡剑第0阶_守恒价序_凡人持剑25加成_T1段不送命_账平()
    {
        // 内容包（2026-12-28 拍板「器，似乎可以加一个铁剑，增加凡人打妖兽的能力」）：
        // 铁矿石×1＝60 缕守恒·价 102 灵晶（60×1.7·grade 0 与青锋同档 70% 溢价）·mastery 2·family 仙剑
        var spec = GoodCatalog.Of("铁剑");
        Assert.Equal((60, 0, "仙剑", "柄"), (spec.QiPerUnit, spec.Grade, spec.Family, spec.Unit));
        var recipe = CraftCatalog.Of("铁剑")!;
        var ing = Assert.Single(recipe.Ingredients);
        Assert.Equal(("铁矿石", 1), (ing.Crop, ing.Units));
        Assert.Equal(60, recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units))); // 合炼守恒
        Assert.Equal(102, CraftCatalog.PriceOf(recipe, 60));            // 凡铁 60×1.7＝102（grade 0 与青锋同档 70%）
        Assert.Equal(2, ContentPack.MasteryOf("铁剑"));

        // 战力：凡剑第 0 阶 +25%（25＋5×grade 公式的 grade 0 档——代码零改动天然成立）
        var world = NewWorld();
        var bare = world.BirthMortal("赤手凡人");
        var armed = world.BirthMortal("持剑凡人");
        world.EndowForTest(bare, 25);
        world.EndowForTest(armed, 25);
        FundPill(world, armed, "铁剑");
        Assert.Equal(30, world.StrengthOf(bare));                       // 气 25＋血气 5
        Assert.Equal(30 + 30 * 25 / 100, world.StrengthOf(armed));      // 铁剑 +25% → 37
        // 门前 C 路安全投资：血气丹（血气 10）＋铁剑＋随身 25 缕＝35 → 43——T1 游兽 40 缕顶段不再送命
        armed.LianTiHalfUp(1);
        Assert.True(world.StrengthOf(armed) >= 40);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 三才防御阵_守地兽威五折_打不赢变打得赢_账平()
    {
        // 对照组（无阵）：3005 < 5000——兽威压顶，人亡
        var worldA = NewBeastWorld(3);
        var weakA = worldA.BirthMortal("无阵人", "遁走地");
        worldA.EndowForTest(weakA, 3000);
        worldA.EvolveOneTick();
        worldA.EvolveOneTick();
        Assert.DoesNotContain(weakA, worldA.Cultivators);
        Assert.True(worldA.Audit().Passed, worldA.Audit().ToString());

        // 实验组（布三才）：兽威 5000×50%＝2500 < 3005——人胜兽亡
        var worldB = NewBeastWorld(3);
        Assert.True(worldB.PlaceSanCaiArray("遁走地"));
        Assert.True(worldB.HasSanCaiArrayAt("遁走地"));
        var weakB = worldB.BirthMortal("守阵人", "遁走地");
        worldB.EndowForTest(weakB, 3000);
        worldB.EvolveOneTick();
        worldB.EvolveOneTick();
        Assert.Contains(weakB, worldB.Cultivators);        // 命在
        Assert.Empty(worldB.Beasts);                       // 兽亡——三才五折后打赢得了
        Assert.Single(worldB.DequeueEvents().OfType<WildsBeastSlain>());
        Assert.True(worldB.Audit().Passed, worldB.Audit().ToString());
    }

    [Fact]
    public void 三才防御阵_与护山迷雾困兽不互斥_阵眼四枚做功归天_账平()
    {
        var world = NewWorld();
        Assert.True(world.PlaceGuardArray("聚居地"));
        Assert.True(world.PlaceMistArray("聚居地"));
        Assert.True(world.PlaceTrapArray("聚居地"));
        Assert.True(world.PlaceSanCaiArray("聚居地")); // 不同阵型不互斥——四阵同地各司其职
        var holder = world.BirthMortal("阵主", "聚居地");
        world.MintStonesForTest(holder, 4);
        var walletBefore = world.WalletBalance.Strands;

        var burned = world.BurnArrayEyeStones(holder, 4, ArrayRules.SanCaiArrayName); // 阵眼 4 枚封灵归天

        Assert.Equal(4, burned.Strands);
        Assert.Equal(0, holder.Stones);
        Assert.Equal(walletBefore + 4, world.WalletBalance.Strands); // 1 灵晶＝1 缕封灵——做功归天
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
