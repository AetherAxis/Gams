using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 鬼修 · 万魂幡验收（2026-12-24 拍板「修仙小说最经典的万魂幡，鬼修。杀人吸取魂魄」）：
///   • 万魂幡为法器品种（杆·2400 含灵气·四阶）；
///   • 幡主杀人（决斗）或猎兽时摄魂——自亡者残灵截取一魂入幡（残灵 50，不增一缕）；
///   • 鬼修炼魂：化去一魂，残灵全额入体；无幡不摄、非鬼修不炼；
///   • 幡主身死，幡中残灵随 TakeAll 一并归天（魂散），账仍平。
/// </summary>
public class StageGhostCultivationTests
{
    [Fact]
    public void 万魂幡_鬼修_杀人摄魂_炼魂为气_账平()
    {
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(100_000), new SeededRng(13));
        var ghost = world.BirthMortal("鬼修");
        var victim = world.BirthMortal("散修");
        world.EndowForTest(ghost, 500);
        world.EndowForTest(victim, 260);
        Assert.True(world.AwakenGhostCultivator(ghost));
        Assert.True(ghost.HasSoulBanner);
        Assert.True(ghost.IsGhostCultivator);

        var settled = world.Duel(ghost, victim); // 鬼修强者胜——杀人摄魂
        Assert.Equal(ghost.Id, settled.WinnerId);
        Assert.Single(world.Cultivators);
        Assert.Equal(1, ghost.Souls);                         // 摄得一魂
        Assert.Equal(SoulRules.CarrierQiPerSoul, ghost.BannerQi.Strands); // 残灵 50 入幡
        Assert.Equal(260 - SoulRules.CarrierQiPerSoul, settled.Spoils.Strands); // 余下 210 归胜者
        Assert.Equal(500 + 210, ghost.Qi.Strands);
        var events = world.DequeueEvents();
        var captured = events.OfType<SoulCaptured>().Single();
        Assert.Equal(ghost.Id, captured.KillerId);
        Assert.Equal(SoulRules.CarrierQiPerSoul, captured.CarrierQi.Strands);
        Assert.True(world.Audit().Passed, world.Audit().ToString()); // 幡中残灵占盘——不增一缕

        // 炼魂：化去一魂，残灵全额入体（账内易主，不增一缕）
        var refined = world.RefineSoul(ghost);
        Assert.Equal(SoulRules.CarrierQiPerSoul, refined.Strands);
        Assert.Equal(0, ghost.Souls);
        Assert.Equal(0, ghost.BannerQi.Strands);
        Assert.Equal(500 + 210 + 50, ghost.Qi.Strands);
        Assert.Equal(SoulRules.CarrierQiPerSoul, world.DequeueEvents().OfType<SoulRefined>().Single().ReleasedQi.Strands);
        Assert.Equal(0, world.RefineSoul(ghost).Strands);     // 幡中无魂——炼不出
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 万魂幡_猎兽摄魂_无幡不摄_首例摄魂自悟鬼修诀()
    {
        // 持幡＋鬼修诀：猎杀妖兽摄魂，兽躯余灵仍按杀兽即吞入蕴藏
        var rules = WildsRules.Standard with { FirstBeastQi = 60 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(17));
        var ghost = world.BirthMortal("鬼修");
        world.AwakenGhostCultivator(ghost);
        world.EndowForTest(ghost, 200);
        world.EvolveOneTick(); // 第一息饿兽（60 含灵气）至——窥一息不袭（荒·二）
        world.EvolveOneTick(); // 次息上门——鬼修毙之
        var events = world.DequeueEvents();
        Assert.Equal(1, ghost.Souls);
        Assert.Equal(50, ghost.BannerQi.Strands);
        Assert.Equal(10, ghost.Digesting.Strands);            // 60 − 50 残魂 = 10 入兽躯蕴藏
        Assert.Equal(200, ghost.Qi.Strands);
        Assert.Equal(50, events.OfType<SoulCaptured>().Single().CarrierQi.Strands);
        Assert.Equal(60, events.OfType<WildsBeastSlain>().Single().Loot.Strands);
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

        // 有幡而无鬼修诀：摄魂照成（幡自摄魂）；首例摄魂即自悟鬼修诀（涌·一），入鬼修道后可炼魂
        var world3 = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(17));
        var bannerOwner = world3.BirthMortal("幡主");
        Assert.True(world3.GiveSoulBanner(bannerOwner));
        Assert.False(bannerOwner.IsGhostCultivator);
        world3.EndowForTest(bannerOwner, 200);
        world3.EvolveOneTick(); // 饿兽至——窥一息不袭（荒·二）
        world3.EvolveOneTick(); // 次息上门——幡主毙之摄魂
        Assert.Equal(1, bannerOwner.Souls);
        Assert.True(bannerOwner.IsGhostCultivator); // 怨魂入幡，自悟鬼修诀
        var emerged = world3.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.GhostManualName, emerged.ManualName);
        Assert.Equal(50, world3.RefineSoul(bannerOwner).Strands);
        Assert.Equal(0, bannerOwner.Souls);
        Assert.True(world3.Audit().Passed, world3.Audit().ToString());
    }

    [Fact]
    public void 鬼修_幡主身死_残魂随亡者归天_账平()
    {
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(100_000), new SeededRng(19));
        var ghost = world.BirthMortal("鬼修");
        var victim = world.BirthMortal("散修");
        var killer = world.BirthMortal("强者");
        world.EndowForTest(ghost, 100);
        world.EndowForTest(victim, 50);
        world.EndowForTest(killer, 1000);
        world.AwakenGhostCultivator(ghost);
        world.Duel(ghost, victim); // 鬼修胜，摄魂一（50 入幡；50 残灵恰被截完）
        Assert.Equal(1, ghost.Souls);
        Assert.Equal(50, ghost.BannerQi.Strands);

        // 幡主败于强者：随身灵气＋修为＋幡中残灵一并归胜者；幡中魂散（Souls 清零）
        var settled = world.Duel(killer, ghost);
        Assert.Equal(killer.Id, settled.WinnerId);
        Assert.Equal(0, ghost.Souls);
        Assert.Equal(0, ghost.BannerQi.Strands);
        Assert.Equal(1150, killer.Qi.Strands);                // 原有 1000 ＋ 100 随身 ＋ 50 残灵（不增一缕）
        Assert.Single(world.Cultivators);
        Assert.True(world.Audit().Passed, world.Audit().ToString());
    }

    [Fact]
    public void 品种表_万魂幡为四阶法器品种_杆含灵气2400()
    {
        Assert.Equal(("万魂幡", "杆", 2400, 4, GoodKind.Processed, "法器"),
            (GoodCatalog.SoulBanner.Crop, GoodCatalog.SoulBanner.Unit, GoodCatalog.SoulBanner.QiPerUnit,
             GoodCatalog.SoulBanner.Grade, GoodCatalog.SoulBanner.Kind, GoodCatalog.SoulBanner.Family));
        Assert.Contains(GoodCatalog.SoulBanner, GoodCatalog.Artifacts);
        Assert.Equal(7, GoodCatalog.Artifacts.Count);
        Assert.Equal(20, GoodCatalog.Processed.Count); // 丹4＋灵符4＋仙剑4＋法器7＋符笔1（2026-12-24 绘符拍板加笔）
        Assert.Equal(43, GoodCatalog.All.Count);
    }
}
