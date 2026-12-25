using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 万魂幡 · 劫修持幡验收（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）：
///   • 万魂幡为四阶法器品种（杆·2400 含灵气·法器）——百工谱八方之一（五料守恒 2400 缕·价 6240 石·工费 3840 石）；
///   • 劫修买幡装幡：幡身灵气并入幡格（SoulBannerQi），占盘计入恒等式；
///   • 幡主杀生（劫杀/决斗/猎兽）摄魂——自亡者残灵截取一魂入幡（残灵 50，不增一缕）；
///   • 鬼修炼魂：化去一魂，残灵全额入体；无幡不摄、非鬼修不炼；首例摄魂自悟鬼修诀；
///   • 幡主身死，幡中残魂与幡身灵气随 TakeAll 一并归天或归胜者，账仍平。
/// </summary>
public class StageSoulBannerTests
{
    private static WildsWorld NewWorld(ulong seed = 7)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    /// <summary>正路造幡：本人出 2400 缕捐料 → 器坊合造 → 6240 石买下 → 装幡（不额外生人）。</summary>
    private static void ArmWithBanner(WildsWorld world, ChiefMarket market, Cultivator owner)
    {
        var recipe = CraftCatalog.Of(SoulRules.BannerName);
        Assert.NotNull(recipe);
        world.EndowForTest(owner, 2400);
        owner.Spend(Qi.Of(2400));
        foreach (var ing in recipe!.Ingredients)
            market.DonateGoodsForTest(Qi.Of(GoodCatalog.QiFor(ing.Crop, ing.Units)), ing.Crop);
        var crafted = market.CraftGood(null, SoulRules.BannerName);
        Assert.NotNull(crafted);
        Assert.Equal(2400, crafted!.Qi.Strands);
        world.MintStonesForTest(owner, 6240);
        var bought = market.BuyPill(owner, SoulRules.BannerName);
        Assert.NotNull(bought);
        Assert.True(world.EquipSoulBanner(owner, bought!));
        Assert.True(owner.HasSoulBanner);
        Assert.Equal(2400, owner.SoulBannerQi.Strands);
        Assert.DoesNotContain(owner.Pills, p => p.Name == SoulRules.BannerName); // 已自丹格并入幡格
    }

    [Fact]
    public void 万魂幡_品种四阶法器_百工谱八方_五料守恒_价6240工费3840()
    {
        Assert.Equal(("万魂幡", "杆", 2400, 4, GoodKind.Processed, "法器"),
            (GoodCatalog.SoulBanner.Crop, GoodCatalog.SoulBanner.Unit, GoodCatalog.SoulBanner.QiPerUnit,
             GoodCatalog.SoulBanner.Grade, GoodCatalog.SoulBanner.Kind, GoodCatalog.SoulBanner.Family));
        Assert.Contains(GoodCatalog.SoulBanner, GoodCatalog.Artifacts);
        Assert.Contains(GoodCatalog.SoulBanner, GoodCatalog.Processed);

        var recipe = CraftCatalog.Of(SoulRules.BannerName);
        Assert.NotNull(recipe);
        Assert.Equal(4, recipe!.Grade);
        Assert.Equal(8, CraftCatalog.All.Count); // 百工谱八方
        long inputQi = recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));
        Assert.Equal(2400, inputQi);             // 妖丹600＋火狐皮480＋兽骨480＋妖筋720＋铁矿石120
        Assert.Equal(6240, CraftCatalog.PriceOf(recipe, 2400)); // 四阶 160% 溢价

        // 器坊合造：五料齐备 → 万魂幡 1 杆 2400 缕；工费 6240−2400＝3840 石点对点付器师
        var world = NewWorld(73);
        var market = world.OpenMarket("聚居地");
        var artisan = world.BirthMortal("器师");
        var donor = world.BirthMortal("捐客");
        world.EndowForTest(donor, 2400);
        donor.Spend(Qi.Of(2400));
        foreach (var ing in recipe.Ingredients)
            market.DonateGoodsForTest(Qi.Of(GoodCatalog.QiFor(ing.Crop, ing.Units)), ing.Crop);
        Assert.True(market.HasCraftIngredientsFor(SoulRules.BannerName));
        world.EndowMarketForTest(market, 3840);
        artisan.MasterCraftForTest(SoulRules.BannerName);   // 造局掌握（九拍手艺律——已过学习期）
        var made = market.CraftGood(artisan, SoulRules.BannerName);
        Assert.NotNull(made);
        Assert.Equal(2400, made!.Qi.Strands);
        Assert.Equal(4, made.Grade);
        Assert.Equal(3840, artisan.Stones);
        Assert.Equal(0, market.StoneStock);
        Assert.Equal(0, recipe.Ingredients.Sum(i => market.GranaryUnitsOf(i.Crop)));
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_劫修持幡劫杀摄魂_炼魂化气_账平()
    {
        var world = NewWorld(11);
        var market = world.OpenMarket("聚居地");
        var robber = world.BirthMortal("劫修");
        var victim = world.BirthMortal("苦主");
        world.EndowForTest(robber, 800);
        world.EndowForTest(victim, 300);
        world.MintStonesForTest(victim, 37);
        ArmWithBanner(world, market, robber);
        robber.MasterCraftForTest(SoulRules.BannerName); // 十二拍：用幡手艺已过学习期（三败门——另有专测锁定）
        Assert.True(world.Audit().Passed, world.Audit().ToString());
        world.DequeueEvents();

        var walletBefore = world.WalletBalance.Strands;
        var result = world.Ambush(robber, victim);
        Assert.True(result.Resolved);
        Assert.True(result.RobberWon);
        Assert.Equal(37, result.StonesLooted);
        Assert.DoesNotContain(victim, world.Cultivators);
        Assert.Equal(1, robber.Souls);                                   // 摄得一魂
        Assert.Equal(SoulRules.CarrierQiPerSoul, robber.BannerQi.Strands); // 残灵 50 入幡
        Assert.Equal(walletBefore + 300 - SoulRules.CarrierQiPerSoul, world.WalletBalance.Strands); // 亡者余灵归天，残魂入幡
        Assert.True(robber.IsGhostCultivator);                           // 十一拍：用幡手艺满数——入鬼修一途（「积累过后才入」）
        var events = world.DequeueEvents();
        var captured = Assert.Single(events.OfType<SoulCaptured>());
        Assert.Equal(robber.Id, captured.KillerId);
        Assert.Equal(SoulRules.CarrierQiPerSoul, captured.CarrierQi.Strands);
        // 十二拍：无诀涌现——用幡手艺入鬼修（无知识事件，涌·一目录已清空）
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 炼魂：化去一魂，残灵全额入体（账内易主，不增一缕）
        var before = robber.Qi.Strands;
        var refined = world.RefineSoul(robber);
        Assert.Equal(SoulRules.CarrierQiPerSoul, refined.Strands);
        Assert.Equal(before + 50, robber.Qi.Strands);
        Assert.Equal(0, robber.Souls);
        Assert.Equal(0, robber.BannerQi.Strands);
        Assert.Equal(50, world.DequeueEvents().OfType<SoulRefined>().Single().ReleasedQi.Strands);
        Assert.Equal(0, world.RefineSoul(robber).Strands);               // 幡中无魂——炼不出
        Assert.Equal(2400, robber.SoulBannerQi.Strands);                 // 幡身仍在
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_无幡不摄_幡主身死_残魂与幡身随亡者归胜者_账平()
    {
        var world = NewWorld(19);
        var market = world.OpenMarket("聚居地");
        var bannerOwner = world.BirthMortal("幡主");
        var victim = world.BirthMortal("散修");
        var killer = world.BirthMortal("强者");
        world.EndowForTest(bannerOwner, 100);
        world.EndowForTest(victim, 50);
        world.EndowForTest(killer, 1000);
        ArmWithBanner(world, market, bannerOwner);
        bannerOwner.MasterCraftForTest(SoulRules.BannerName); // 十二拍：用幡手艺已过学习期（三败门另有专测）

        // 持幡决斗胜：残灵 50 悉数入幡（victim 仅 50 缕）
        var first = world.Duel(bannerOwner, victim);
        Assert.Equal(bannerOwner.Id, first.WinnerId);
        Assert.Equal(0, first.Spoils.Strands);
        Assert.Equal(1, bannerOwner.Souls);
        Assert.Equal(50, bannerOwner.BannerQi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 无余气者不成魂：幡主决斗毙一无气凡人，残灵为零——不添空魂（Souls 仍 1）
        var pauper = world.BirthMortal("无气凡人");
        var bare = world.Duel(bannerOwner, pauper);
        Assert.Equal(bannerOwner.Id, bare.WinnerId);
        Assert.Equal(1, bannerOwner.Souls);
        Assert.Single(world.DequeueEvents().OfType<SoulCaptured>());
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 幡主败于无幡强者：随身 100 ＋ 幡身 2400 ＋ 残魂 50 一并归胜者；幡中魂散（Souls 清零）
        var settled = world.Duel(killer, bannerOwner);
        Assert.Equal(killer.Id, settled.WinnerId);
        Assert.Equal(0, bannerOwner.Souls);
        Assert.Equal(0, bannerOwner.BannerQi.Strands);
        Assert.Equal(0, bannerOwner.SoulBannerQi.Strands);
        Assert.Equal(3550, killer.Qi.Strands); // 原有 1000 ＋ 100 随身 ＋ 2400 幡身 ＋ 50 残灵（不增一缕）
        Assert.Single(world.Cultivators);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_旧藏承幡_自天地盘划出_守恒不增_账平()
    {
        var world = NewWorld(23);
        var robber = world.BirthMortal("劫修");
        var before = world.WalletBalance.Strands;
        Assert.True(world.SeedSoulBanner(robber, 2400, "劫修一脉旧藏万魂幡"));
        Assert.Equal(before - 2400, world.WalletBalance.Strands); // 自天地立账之盘划出，一缕不增
        Assert.True(robber.HasSoulBanner);
        Assert.Equal(2400, robber.SoulBannerQi.Strands);
        Assert.Equal(0, robber.Qi.Strands);
        Assert.False(world.SeedSoulBanner(robber, 2400, "重领不成")); // 已持幡者不再领
        Assert.Equal(before - 2400, world.WalletBalance.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_猎兽摄魂_兽躯余灵入蕴藏_无幡不摄()
    {
        var rules = WildsRules.Standard with { FirstBeastQi = 60 };
        // 持幡：猎杀妖兽摄魂，兽躯余灵仍按杀兽即吞入蕴藏
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(17));
        var market = world.OpenMarket("聚居地");
        var owner = world.BirthMortal("幡主");
        world.EndowForTest(owner, 200);
        ArmWithBanner(world, market, owner);
        owner.MasterCraftForTest(SoulRules.BannerName); // 十二拍：用幡手艺已过学习期（三败门另有专测）
        Assert.False(owner.IsGhostCultivator);
        world.EvolveOneTick(); // 第一息饿兽（60 含灵气）至——窥一息不袭（荒·二）
        world.EvolveOneTick(); // 次息上门——幡主毙之
        var events = world.DequeueEvents();
        Assert.Equal(1, owner.Souls);
        Assert.Equal(50, owner.BannerQi.Strands);
        Assert.Equal(10, owner.Digesting.Strands);            // 60 − 50 残魂 ＝ 10 入兽躯蕴藏
        Assert.Equal(200, owner.Qi.Strands);
        Assert.Equal(50, events.OfType<SoulCaptured>().Single().CarrierQi.Strands);
        Assert.Equal(60, events.OfType<WildsBeastSlain>().Single().Loot.Strands);
        Assert.True(owner.IsGhostCultivator);                 // 十一拍：用幡手艺满数——摄魂即入鬼修一途
        Assert.True(world.Audit().Passed, world.Audit().ToString());

        // 无幡不摄：普通修士猎兽，兽躯 60 全额入蕴藏，幡中无魂
        var world2 = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(17));
        var mortal = world2.BirthMortal("凡修");
        world2.EndowForTest(mortal, 200);
        world2.EvolveOneTick();
        world2.EvolveOneTick();
        Assert.Equal(0, mortal.Souls);
        Assert.Equal(0, mortal.BannerQi.Strands);
        Assert.Equal(60, mortal.Digesting.Strands);
        Assert.Empty(world2.DequeueEvents().OfType<SoulCaptured>());
        Assert.True(world2.Audit().Passed, world2.Audit().ToString());
    }

    /// <summary>
    /// 十二拍拍板原话：「世上没有『可传授的知识』这个类别。一切技能都是学习律（失败 N 次才会），
    /// 孤本/传授/书市整个概念作废」——用幡也是手艺：摄魂先败 <see cref="SoulRules.UseMasteryFails"/> 次
    ///（魂不截、灵气照旧尽归胜者——学费是「白杀一场没收到魂」），满数方摄魂得入、入鬼修一途。
    /// </summary>
    [Fact]
    public void 万魂幡_用幡手艺_三败入不了幡_满数方摄魂入鬼修_账平()
    {
        var world = NewWorld(31);
        var market = world.OpenMarket("聚居地");
        var owner = world.BirthMortal("幡主");
        world.EndowForTest(owner, 100);
        ArmWithBanner(world, market, owner);
        Assert.False(owner.IsGhostCultivator);

        // 前三杀：手艺未满——入不了幡（魂不截、无鬼修；灵气照旧尽归胜者，账分毫不动）
        for (var i = 1; i <= SoulRules.UseMasteryFails; i++)
        {
            var victim = world.BirthMortal($"苦主{i}");
            world.EndowForTest(victim, 50); // 幡主 105（气 100＋血气 5）＞ 55——实力碾压
            Assert.Equal(owner.Id, world.Duel(owner, victim).WinnerId);
            Assert.Equal(0, owner.Souls);
            Assert.Equal(0, owner.BannerQi.Strands);
            Assert.False(owner.IsGhostCultivator);
            Assert.Empty(world.DequeueEvents().OfType<SoulCaptured>());
            Assert.True(world.Audit().Passed, world.Audit().ToString());
        }

        // 第 4 杀：三败满数——摄魂得入、自动入鬼修一途（炼魂资格随之开通）
        var fourth = world.BirthMortal("苦主4");
        world.EndowForTest(fourth, 50);
        Assert.Equal(owner.Id, world.Duel(owner, fourth).WinnerId);
        Assert.Equal(1, owner.Souls);
        Assert.Equal(SoulRules.CarrierQiPerSoul, owner.BannerQi.Strands);
        Assert.True(owner.IsGhostCultivator); // 「积累过后才入」
        Assert.Equal(SoulRules.CarrierQiPerSoul, world.DequeueEvents().OfType<SoulCaptured>().Single().CarrierQi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }
}
