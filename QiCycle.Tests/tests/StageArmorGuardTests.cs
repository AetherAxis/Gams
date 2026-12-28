using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 符-功能符＋器-防具位验收（2026-12-28 拍板「现在把符补上……如果器也可以补上，也OK的」）：
///   • 功能符：风行符（T1 纸符·引灵 500——入门口粮符）、摄魂符（T2·黄皮子皮 240＋引灵 660——
///     身怀此符者残灵有守，决斗败亡时符自焚护魂、残灵不得入万魂幡，符灵做功归天）；
///   • 防具：银罡甲（T3·玄银矿＋赤铜矿——战败保命失袋·破财免灾线，常驻无耗损）、
///     黑精盾（T4·岩精石＋玄银矿——兽袭战败人袋两全，盾耗自身蕴灵 1/3、挡三而碎；劫遇只保命）；
///   • 按势选符：符师候选按净势（符价−符含灵气）降序、蓄势目标取顶符引灵（AI 断点修复——
///     仿真验收见种子实测报告）。
/// </summary>
public class StageArmorGuardTests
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

    /// <summary>兽袭单兽据点：每息来兽（上限 1）——来兽蕴灵 5000 或 T2+ 掉落合计（800~1400），凡人必败。</summary>
    private static WildsWorld NewBeastWorld(ulong seed)
    {
        var world = new WildsWorld(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));
        world.RegisterSite(new WildsSiteRules("甲盾地", "测试",
            MaxWildHerbs: 0, HerbSproutEveryTicks: 99999,
            MaxWildBeasts: 1, BeastArriveEveryTicks: 1,
            WanderingBeastQiMin: 5000, WanderingBeastQiMax: 5000));
        return world;
    }

    [Fact]
    public void 内容包_功能符与防具_口径守恒_价随阶溢价()
    {
        // 风行符：纸符全额引灵 500——一阶 70% 溢价 → 价 850，净得 350
        Assert.Equal(("风行符", "张", 500, 1, GoodKind.Processed, "灵符"),
            (GoodCatalog.Of("风行符").Crop, GoodCatalog.Of("风行符").Unit, GoodCatalog.Of("风行符").QiPerUnit,
             GoodCatalog.Of("风行符").Grade, GoodCatalog.Of("风行符").Kind, GoodCatalog.Of("风行符").Family));
        Assert.Empty(CraftCatalog.Of("风行符")!.Ingredients);
        Assert.Equal(850, CraftCatalog.PriceOf(CraftCatalog.Of("风行符")!, 500));

        // 摄魂符：黄皮子皮 240＋引灵 660＝900——二阶 90% → 价 1710，净得 810
        Assert.Equal(900, GoodCatalog.QiFor("摄魂符", 1));
        var guard = CraftCatalog.Of("摄魂符")!;
        var guardIng = Assert.Single(guard.Ingredients);
        Assert.Equal(("黄皮子皮", 1), (guardIng.Crop, guardIng.Units));
        Assert.Equal(660, CraftCatalog.DrawnStrandsOf(guard));
        Assert.Equal(1710, CraftCatalog.PriceOf(guard, 900));

        // 银罡甲：玄银矿 300＋赤铜矿 360＝660——三阶 120% → 价 1452（合炼守恒）
        Assert.Equal(660, GoodCatalog.QiFor("银罡甲", 1));
        var armor = CraftCatalog.Of("银罡甲")!;
        Assert.Equal(660, armor.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(1452, CraftCatalog.PriceOf(armor, 660));

        // 黑精盾：岩精石 480＋玄银矿 300＝780——四阶 160% → 价 2028（合炼守恒）
        Assert.Equal(780, GoodCatalog.QiFor("黑精盾", 1));
        var shield = CraftCatalog.Of("黑精盾")!;
        Assert.Equal(780, shield.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        Assert.Equal(480, GoodCatalog.QiFor("岩精石", 1));

        // 净势阶梯有序：风行 350 < 火球 595 < 土遁 630 < 烈焰 666 < 摄魂 810 < 护身T3 1440 < 土罡 1512 <
        // 锐金 1548 < 破煞T4 2880 < 雷暴 3168（灵符十张·按势选符取顶）
        var nets = GoodCatalog.Talismans.ToDictionary(t => t.Crop,
            t => CraftCatalog.PriceOf(CraftCatalog.Of(t.Crop)!, t.QiPerUnit) - t.QiPerUnit);
        Assert.Equal(new[] { "风行符", "火球符", "土遁符", "烈焰符", "摄魂符", "护身符T3", "土罡符", "锐金符", "破煞符T4", "雷暴符" },
            nets.OrderBy(x => x.Value).Select(x => x.Key).ToArray());
        Assert.Equal(new long[] { 350, 595, 630, 666, 810, 1440, 1512, 1548, 2880, 3168 },
            nets.OrderBy(x => x.Value).Select(x => x.Value).ToArray());
    }

    [Fact]
    public void 防具_银罡甲_兽袭战败失袋保命_袋挂兽身_人不死_账平()
    {
        var world = NewBeastWorld(3);
        var victim = world.BirthMortal("持甲人", "甲盾地");
        FundPill(world, victim, CraftCatalog.ArmorName);
        world.MintStonesForTest(victim, 30);
        world.MintLingShiForTest(victim, 2); // 灵石实物化（2026-12-28）：失袋连灵石一起失——袋挂兽身
        world.EndowForTest(victim, 100); // 随身灵气 100——战败也不入兽腹（保命线）
        world.DequeueEvents();

        world.EvolveOneTick(); // 兽至窥一息
        world.EvolveOneTick(); // 次息袭——甲护人周全

        Assert.Contains(victim, world.Cultivators);       // 命在（不走死律）
        Assert.Equal(100, victim.Qi.Strands);             // 随身灵气带走（破财免灾——只失袋）
        Assert.Equal(0, victim.Stones);                   // 袋被兽舔走
        Assert.Equal(0, victim.LingShi);                  // 灵石随袋——实物传承同律
        Assert.Contains(victim.Pills, p => p.Name == CraftCatalog.ArmorName); // 甲常驻无耗损
        var beast = Assert.Single(world.Beasts);          // 兽饱食而去——袋挂兽身（同死律，兽未亡）
        Assert.Equal(30, beast.CarriedBag?.Stones);       // 失袋入兽腹（毙兽者连袋尽得）
        Assert.Equal(2, beast.CarriedBag?.LingShi);       // 灵石随袋挂兽身（毙兽者连袋尽得）
        var saved = Assert.Single(world.DequeueEvents().OfType<WildsArmorSaved>());
        Assert.Equal(victim.Id, saved.OwnerId);
        Assert.Equal(CraftCatalog.ArmorName, saved.Armor);
        Assert.Equal("兽袭", saved.Versus);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 防具_黑精盾_兽袭战败人袋两全_耗三分之一_挡三而碎_账平()
    {
        var world = NewBeastWorld(5);
        var victim = world.BirthMortal("持盾人", "甲盾地");
        var fullShieldQi = GoodCatalog.QiFor(CraftCatalog.ShieldName, 1);
        Assert.Equal(780, fullShieldQi);
        FundPill(world, victim, CraftCatalog.ShieldName);
        world.MintStonesForTest(victim, 30);
        world.DequeueEvents();

        // 三挡：每挡耗自身蕴灵 1/3（260 缕做功归天），第三挡盾碎——
        // 逐挡推进（兽至窥一息、次息袭；兽退即再来兽），以 WildsArmorSaved 事件为准不受节律影响
        var shieldQi = fullShieldQi;
        for (var i = 1; i <= 3; i++)
        {
            for (var guard = 0; guard < 8 && !world.DequeueEvents().OfType<WildsArmorSaved>().Any(); guard++)
            {
                world.EvolveOneTick();
            }
            Assert.Contains(victim, world.Cultivators);   // 人无伤
            Assert.Equal(30, victim.Stones);              // 袋未失（人袋两全）
            Assert.Empty(world.Beasts);                   // 兽被盾挡退
            var worn = fullShieldQi / 3;
            if (i < 3)
            {
                shieldQi -= worn;
                var shield = Assert.Single(victim.Pills.Where(p => p.Name == CraftCatalog.ShieldName));
                Assert.Equal(shieldQi, shield.Qi.Strands); // 盾裂——弱盾续用
            }
            else
            {
                Assert.Empty(victim.Pills.Where(p => p.Name == CraftCatalog.ShieldName)); // 第三挡——盾碎除名
            }
        }
        Assert.Empty(victim.Pills.Where(p => p.Name == CraftCatalog.ShieldName));
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 挡三而碎：780 缕耗损做功归天由审计守恒核
    }

    [Fact]
    public void 防具_劫遇战败_持甲持盾保命_袋照失_盾不护夺袋_账平()
    {
        var world = NewWorld(11);
        var robber = world.BirthMortal("劫修", "旷野");
        var victim = world.BirthMortal("持盾苦主", "旷野");
        world.EndowForTest(robber, 800);
        world.EndowForTest(victim, 300);
        world.MintStonesForTest(victim, 37);
        FundPill(world, victim, CraftCatalog.ShieldName);
        Assert.True(world.Audit().Passed);
        world.DequeueEvents();
        var walletBefore = world.WalletBalance.Strands;

        var result = world.Ambush(robber, victim);

        Assert.True(result.Resolved);
        Assert.True(result.RobberWon);
        Assert.True(result.SavedByArmor);                 // 防具保命线
        Assert.Equal(37, result.StonesLooted);            // 袋照失——盾护扑击不护夺袋
        Assert.Equal(37, robber.Stones);                  // 劫修夺袋得灵晶
        Assert.Contains(victim, world.Cultivators);       // 命在（重伤遁走）
        Assert.Equal(300, victim.Qi.Strands);             // 灵气修为随身带走（不走 PassAway）
        Assert.Equal(0, victim.Stones);
        Assert.Contains(victim.Pills, p => p.Name == CraftCatalog.ShieldName); // 盾仍在
        Assert.Equal(walletBefore, world.WalletBalance.Strands); // 无死无伤——钱包不动
        var events = world.DequeueEvents();
        var saved = Assert.Single(events.OfType<WildsArmorSaved>());
        Assert.Equal("劫", saved.Versus);
        Assert.Single(events.OfType<RobberyResolved>());
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 摄魂符_护魂_决斗败亡残灵不入幡_符灵归天_账平()
    {
        var world = NewWorld(11);
        var market = world.OpenMarket("聚居地");
        var winner = world.BirthMortal("幡主", "旷野");
        var loser = world.BirthMortal("护魂客", "旷野");
        world.EndowForTest(winner, 800);
        world.EndowForTest(loser, 300);

        // 胜者持幡且用幡手艺满数——若无摄魂符本应摄得一魂（对照 StageSoulBannerTests）
        var recipe = CraftCatalog.Of(SoulRules.BannerName)!;
        world.EndowForTest(winner, 2400);
        winner.Spend(Qi.Of(2400));
        foreach (var ing in recipe.Ingredients)
            market.DonateGoodsForTest(Qi.Of(GoodCatalog.QiFor(ing.Crop, ing.Units)), ing.Crop);
        var banner = market.CraftGood(null, SoulRules.BannerName);
        Assert.NotNull(banner);
        world.MintStonesForTest(winner, 6240);
        Assert.True(world.EquipSoulBanner(winner, market.BuyPill(winner, SoulRules.BannerName)!));
        winner.MasterCraftForTest(SoulRules.BannerName);

        // 败者身怀摄魂符——残灵有守
        FundPill(world, loser, SoulRules.GuardTalismanName);
        Assert.True(world.Audit().Passed);
        world.DequeueEvents();
        var walletBefore = world.WalletBalance.Strands;

        var settled = world.Duel(winner, loser);

        Assert.Equal(winner.Id, settled.WinnerId);
        Assert.DoesNotContain(loser, world.Cultivators);  // 败者身死如常
        Assert.Equal(0, winner.Souls);                    // 符自焚护魂——残灵不得入幡
        Assert.Equal(0, winner.BannerQi.Strands);
        Assert.DoesNotContain(winner.Pills, p => p.Name == SoulRules.GuardTalismanName); // 符不随胜者
        Assert.Equal(1100, winner.Qi.Strands);            // 败者随身灵气 300 照常易主（胜者本有 800）
        Assert.Equal(walletBefore + GoodCatalog.QiFor(SoulRules.GuardTalismanName, 1),
            world.WalletBalance.Strands);                 // 符灵 900 做功归天
        var used = Assert.Single(world.DequeueEvents().OfType<TalismanUsed>());
        Assert.Equal(SoulRules.GuardTalismanName, used.Product);
        Assert.Equal("护魂", used.Warded);
        Assert.Equal(loser.Id, used.UserId);
        Assert.Empty(world.DequeueEvents().OfType<SoulCaptured>());
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 兽表_同段多兽按掷数轮出_同种子确定性复现()
    {
        // 2026-12-28 拍板入册后 T2/T3/T4 各有 2~3 兽——物种择一改由调用方掷数（旧 UtcNow 口径不可复现）：
        Assert.Equal(3, BeastCatalog.Named.Count(b => b.Tier == 2));   // 火狐/黄皮子/五彩灵鹿
        Assert.Equal(3, BeastCatalog.Named.Count(b => b.Tier == 3));   // 铁背猪/蛮牛王/三纹穿山甲
        Assert.Equal(3, BeastCatalog.Named.Count(b => b.Tier == 4));   // 蛟龙/黑羚雷牛/独角青狼
        Assert.Equal("火狐", BeastCatalog.SpeciesOfTier(2, 0)!.Name);
        Assert.Equal("黄皮子", BeastCatalog.SpeciesOfTier(2, 1)!.Name);
        Assert.Equal("五彩灵鹿", BeastCatalog.SpeciesOfTier(2, 2)!.Name);
        Assert.Equal("铁背猪", BeastCatalog.SpeciesOfTier(3, 0)!.Name);
        Assert.Equal("蛮牛王", BeastCatalog.SpeciesOfTier(3, 1)!.Name);
        Assert.Equal("三纹穿山甲", BeastCatalog.SpeciesOfTier(3, 2)!.Name);
        Assert.Equal("蛟龙", BeastCatalog.SpeciesOfTier(4, 0)!.Name);
        Assert.Equal("黑羚雷牛", BeastCatalog.SpeciesOfTier(4, 1)!.Name);
        Assert.Equal("独角青狼", BeastCatalog.SpeciesOfTier(4, 2)!.Name);
        Assert.Null(BeastCatalog.SpeciesOfTier(9, 0));                 // 无该段兽——回落抽象游兽
    }
}
