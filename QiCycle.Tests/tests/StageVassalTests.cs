using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 社·附庸验收（2026-12-24 自主拍板「直接全部干完」——一条一测）：
///   投靠自愿——同地投一主：一人一主（主可多附庸）、链各连各（非传递）、不互投；
///   岁贡一成——每年岁首点对点移灵晶（枚数账只移不增），身家不足 10 灵晶免贡；
///   人祸互保——拦路劫结算时苦主一侧计入同地主/附庸三成实力（天灾走聚落互保，
///   决斗/夺田是私约——附庸不插手，弱者翻盘的路不堵）；
///   去留自由（请辞零残留）；主亡自散（附庸之约随主灭——名分随人灭）。
/// 账：附庸之约是名分私契——投靠/岁贡/散约全程恒等式分毫不动（岁贡只移灵晶枚数）。
/// </summary>
public class StageVassalTests
{
    private static WildsWorld NewWorld(ulong seed = 7, long pool = 100_000)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(pool), new SeededRng(seed));

    private static Cultivator NewMan(WildsWorld world, string name)
        => world.BirthMortal(name, "旷野", new SpiritRoot("凡品灵根", 1.0, 34));

    [Fact]
    public void 附庸_投靠自愿一人一主_主亡自散_请辞零残留()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var vassal = NewMan(world, "寒门散修");
        var liege = NewMan(world, "产业主");
        var other = NewMan(world, "别家主");
        var killer = NewMan(world, "强者");
        world.EndowForTest(killer, 1000); // 决斗杀主用（实力碾压）

        // 投靠自愿成契：一人一主、链各连各
        Assert.True(world.SwearVassal(vassal, liege));
        Assert.Equal(liege, world.LiegeOf(vassal));
        Assert.Contains(vassal, world.VassalsOf(liege));

        // 一人一主：已投者再投他人整笔不成
        Assert.False(world.SwearVassal(vassal, other));
        // 不互投：主不可反投自己的附庸（两人互为主附是环）
        Assert.False(world.SwearVassal(liege, vassal));
        Assert.Single(world.DequeueEvents().OfType<VassalSworn>()); // 只成一契（两次拒投零事件）

        // 主亡自散：主被决斗杀死，附庸之约随主灭（名分随人灭，零残留）
        world.Duel(killer, liege);
        Assert.False(world.Cultivators.Contains(liege));
        Assert.Null(world.LiegeOf(vassal));

        // 去留自由：请辞零残留，改投他家立即可成
        Assert.True(world.SwearVassal(vassal, other));
        Assert.True(world.LeaveLiege(vassal));
        Assert.Null(world.LiegeOf(vassal));
        Assert.True(world.SwearVassal(vassal, other)); // 请辞后再投同一家也成（零残留不记仇）
        Assert.True(world.Audit().Passed);             // 附庸是名分——恒等式全程分毫不动
    }

    [Fact]
    public void 附庸_岁贡一成_点对点移灵晶_身家不足免贡()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var vassal = NewMan(world, "殷实附庸");
        var poor = NewMan(world, "穷附庸");
        var liege = NewMan(world, "产业主");
        world.MintStonesForTest(vassal, 100); // 身家 100 灵晶
        world.MintStonesForTest(poor, 5);     // 身家 5 灵晶——不足免贡线
        world.SwearVassal(vassal, liege);
        world.SwearVassal(poor, liege);
        var stonesBefore = vassal.Stones + poor.Stones + liege.Stones;

        var collected = world.CollectVassalTributes();

        Assert.Equal(10, collected);               // 100 × 10% ＝ 10 灵晶
        Assert.Equal(90, vassal.Stones);           // 附庸贡一成
        Assert.Equal(10, liege.Stones);            // 主收岁贡（点对点移灵晶）
        Assert.Equal(5, poor.Stones);              // 穷附庸免贡（不足 10 灵晶不掏）
        Assert.Equal(stonesBefore, vassal.Stones + poor.Stones + liege.Stones); // 枚数只移不增
        var ev = Assert.Single(world.DequeueEvents().OfType<VassalTributePaid>());
        Assert.Equal(vassal.Id, ev.VassalId);
        Assert.Equal(liege.Id, ev.LiegeId);
        Assert.Equal(10, ev.Stones);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 附庸_人祸互保_苦主侧计同地主三成实力_异地不出力()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var victim = NewMan(world, "苦主");
        var robber = NewMan(world, "劫修");
        var liege = NewMan(world, "产业主");
        world.EndowForTest(victim, 100);   // 苦主实力 100＋5 血气 ＝ 105
        world.EndowForTest(robber, 800);   // 劫修实力 805——无互保时碾压苦主
        world.EndowForTest(liege, 3000);   // 主实力 3005——三成 ＝ 901
        world.MintStonesForTest(victim, 37);
        Assert.True(world.SwearVassal(victim, liege));

        // 人祸互保：苦主一侧 ＝ 105 ＋ 901 ＝ 1006 ＞ 805——反杀劫修（附庸有主护身）
        var first = world.Ambush(robber, victim);
        Assert.True(first.Resolved);
        Assert.False(first.RobberWon);                              // 劫修失手伏诛
        Assert.True(world.Cultivators.Contains(victim));            // 苦主存活
        Assert.False(world.Cultivators.Contains(robber));           // 败者身死

        // 异地不出力：主迁走后同地无附庸可护——劫修再来得手（同地才出力）
        var robber2 = NewMan(world, "劫修二");
        world.EndowForTest(robber2, 800);
        world.MoveMortal(liege, "别处");
        var second = world.Ambush(robber2, victim);
        Assert.True(second.Resolved);
        Assert.True(second.RobberWon);                              // 无互保——弱苦主被劫
        Assert.False(world.Cultivators.Contains(victim));
        Assert.True(world.Audit().Passed);                          // 两场劫杀账皆平
    }
}
