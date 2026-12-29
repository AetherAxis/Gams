using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 社·三社义仓（R3·2026-12-29 规则自世界局下沉 <see cref="WildsWorld"/>——一条一测）：
///   会费流通律（不设封顶·留底不夺活命钱·当年回流枚数守恒）、猎妖悬赏（100/头·至多 3 头/年·
///   功劳多者先·余功跨年累计）、周济（100/手·最贫次序轮济·极端兜底）——
///   灵晶枚数账点对点只移不增，全程恒等式账平。
/// </summary>
public class StageFactionTests
{
    private static WildsWorld NewWorld() => new(WildsRules.Standard, Qi.Of(200_000), new SeededRng(7));

    [Fact]
    public void 义仓会费_不设封顶_留底不夺活命钱_周济回流枚数守恒()
    {
        var world = NewWorld();
        var rich = world.BirthMortal("钱大户");
        var poor = world.BirthMortal("穷寒门");
        world.MintStonesForTest(rich, 10_000);
        world.MintStonesForTest(poor, 2_000);
        var before = rich.LiquidStones + poor.LiquidStones;

        var pot = world.CollectFactionDues(new[] { rich, poor }, FactionRules.Guild);

        var due = 100 + (10_000 - 3_000) * 10 / 100;          // 流水基线＋身家一成（无帽）
        Assert.Equal(due, pot);                                // 富者纳 800：巨富不被千帽截流
        Assert.Equal(10_000 - due, rich.LiquidStones);
        Assert.Equal(2_000, poor.LiquidStones);                // 留底 3000 之下不夺活命钱

        // 当年回流（周济入本社最贫者）：全循环灵晶枚数只移不增
        var (paid, hands) = world.DistributeFactionRelief(new[] { rich, poor }, pot, FactionRules.Guild);
        Assert.Equal(pot, paid);
        Assert.Equal(8, hands);                                // 800＝八手 100
        Assert.Equal(before, rich.LiquidStones + poor.LiquidStones); // 枚数账守恒
        Assert.True(world.Audit().Passed, $"义仓循环后账违例：{world.Audit()}");
    }

    [Fact]
    public void 猎妖悬赏_百灵晶一头_年帽三头_功劳多者先_余功跨年累计()
    {
        var world = NewWorld();
        var payer = world.BirthMortal("会首");
        var hunter = world.BirthMortal("猎户甲");
        var hunter2 = world.BirthMortal("猎户乙");
        world.MintStonesForTest(payer, 5_000);
        var pot = world.CollectFactionDues(new[] { payer }, FactionRules.BountyGuild);
        Assert.Equal(500, pot);                                // 赏金行会：留底 200·20＋(5000−200)/10

        var kills = new Dictionary<Cultivator, long> { { hunter, 5 }, { hunter2, 2 } };
        var (paid, heads, remaining) = world.RedeemBeastBounties(new[] { hunter, hunter2 }, kills, pot, FactionRules.BountyGuild);

        Assert.Equal(500, paid);                               // 甲 3 头（年帽）＋乙 2 头＝5×100
        Assert.Equal(5, heads);
        Assert.Equal(0, remaining);                            // 会费当年流尽——无账外库
        Assert.Equal(300, hunter.LiquidStones);
        Assert.Equal(200, hunter2.LiquidStones);
        Assert.Equal(2, kills[hunter]);                        // 甲余 2 功留待来年（欠账不清零）
        Assert.Equal(0, kills[hunter2]);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 义仓周济_百灵晶一手_最贫次序轮济_非整手末手承接()
    {
        var world = NewWorld();
        var payer = world.BirthMortal("富会首");
        var poorA = world.BirthMortal("寒甲");
        var poorB = world.BirthMortal("寒乙");
        world.MintStonesForTest(payer, 5_000);
        var pot = world.CollectFactionDues(new[] { payer }, FactionRules.Guild);
        Assert.Equal(300, pot);                                // 100＋(5000−3000)/10

        var (paid, hands) = world.DistributeFactionRelief(new[] { payer, poorA, poorB }, pot, FactionRules.Guild);

        Assert.Equal(300, paid);
        Assert.Equal(3, hands);                                // 300＝三手 100
        Assert.Equal(4_700, payer.LiquidStones);               // 富者不入周济序（留底已足）
        Assert.Equal(200, poorA.LiquidStones);                 // 两手（并列最贫·编年在先先得）
        Assert.Equal(100, poorB.LiquidStones);                 // 一手
        Assert.True(world.Audit().Passed, $"周济后账违例：{world.Audit()}");

        // 再纳一轮 270（100＋(4700−3000)/10）：末手非整手由「min(手额, 余数)」自然承接——仍点对点守恒
        var odd = world.CollectFactionDues(new[] { payer }, FactionRules.Guild);
        Assert.Equal(270, odd);
        var (oddPaid, oddHands) = world.DistributeFactionRelief(new[] { poorA, poorB }, odd, FactionRules.Guild);
        Assert.Equal(odd, oddPaid);
        Assert.Equal(3, oddHands);                             // 100＋100＋70：末手 70 照发不滞留
        Assert.Equal(300, poorA.LiquidStones);                 // 首轮 200＋本轮一手（并列时编年在先）
        Assert.Equal(270, poorB.LiquidStones);                 // 首轮 100＋本轮 100＋70（末手承接余数）
        Assert.True(world.Audit().Passed);
        Assert.Equal(5_000, payer.LiquidStones + poorA.LiquidStones + poorB.LiquidStones); // 全循环枚数守恒
    }

    [Fact]
    public void 义仓周济_巨款守门_两千手防线后全额兜底给最贫_仍守恒()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(3_000_000), new SeededRng(7));
        var tycoon = world.BirthMortal("巨富");
        var pauper = world.BirthMortal("赤贫");
        world.MintStonesForTest(tycoon, 2_100_000);
        var pot = world.CollectFactionDues(new[] { tycoon }, FactionRules.Guild);
        Assert.Equal(209_800, pot);                            // 100＋(210万−3000)/10——超两千手防线

        var (paid, hands) = world.DistributeFactionRelief(new[] { tycoon, pauper }, pot, FactionRules.Guild);
        Assert.Equal(pot, paid);                               // 全额发出：防线内 2000 手＋兜底 1 手——无账外库
        Assert.Equal(2_001, hands);
        Assert.Equal(2_100_000, tycoon.LiquidStones + pauper.LiquidStones); // 枚数账守恒
        Assert.True(world.Audit().Passed, $"巨款周济后账违例：{world.Audit()}");
    }
}
