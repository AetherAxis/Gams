using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 死则袋律验收（DESIGN.md 修士章「死则袋律」——2026-12-23 拍板「修士死亡，储物袋掉落，
/// 过一段时间没人捡，就消失回归。不是立马回归」——悬空的「谁到谁拿」拾遗位就此关掉）：
///   气当场平账，物落地走钟——灵气/修为/蕴藏照旧立即归处；随身实物（灵晶/丹药）打包储物袋掉落；
///   坐化：袋落原地 12 息倒计时，计时内任何到达者整袋拾取（先到先得）；归零无人捡——袋消散，
///   袋内封灵全额归还钱包（消失即回归，不是立马回归）；兽杀：兽把袋舔走（挂兽身不计时，
///   毙兽者连袋尽得）；决斗：无袋——胜者直接全拿（实物不经袋）。
///   账：地面袋是第四格口袋——恒等式把袋内封灵计入载体持有（袋是躺着的载体）。
/// </summary>
public class StageBagTests
{
    private static WildsWorld NewWorld(ulong seed = 7)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(100_000), new SeededRng(seed));

    private static Cultivator NewMan(WildsWorld world, string name)
        => world.BirthMortal(name, "旷野", new SpiritRoot("凡品灵根", 1.0, 34));

    /// <summary>给修士注入灵晶（枚数账体外——但封灵占盘要走钱包：账才核得平）。</summary>
    private static void GiveStones(WildsWorld world, Cultivator mortal, int stones)
        => world.MintStonesForTest(mortal, stones);

    [Fact]
    public void 袋律_坐化袋落_倒计时_拾取者整袋尽得()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var owner = NewMan(world, "袋主");
        world.EndowForTest(owner, 800);
        owner.Spend(Qi.Of(300));                                  // 丹的来路（丹不凭空生——账才平）
        owner.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3));
        GiveStones(world, owner, 7);
        var picker = NewMan(world, "过路人");

        owner.AgeOneTick();
        while (owner.AgeInTicks < owner.LifespanInTicks - 1) owner.AgeOneTick();
        world.EvolveOneTick(); // 寿尽坐化——袋落（倒计时 12 息）

        Assert.Equal(1, world.PassedAwayTotal);
        var bag = Assert.Single(world.GroundBags);
        Assert.Equal(7, bag.Stones);
        Assert.Single(bag.Pills);
        Assert.Single(world.DequeueEvents().OfType<DeathBagDropped>()); // 袋落事件
        Assert.True(world.Audit().Passed);                             // 袋是躺着的载体——封灵占盘

        Assert.True(world.TakeBag(bag, picker)); // 任何到达者整袋拾取——先到先得
        Assert.Equal(7, picker.Stones);          // 灵晶随人走（枚数账）
        Assert.Single(picker.Pills);             // 丹易主
        Assert.Equal(0, picker.Qi.Strands);      // 灵气账分毫不动（袋内气未动——只是换了主人）
        Assert.Single(world.DequeueEvents().OfType<DeathBagTaken>());
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 袋律_归零无人捡_袋消散_封灵全额归还钱包()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var owner = NewMan(world, "袋主");
        world.EndowForTest(owner, 600);
        owner.Spend(Qi.Of(100));                                  // 丹的来路（丹不凭空生——账才平）
        owner.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));      // 丹蕴灵 100
        GiveStones(world, owner, 7);                              // 7 枚封灵 7 缕（1 灵晶＝1 灵气）
        var walletAfterDeath = 0L;

        owner.AgeOneTick();
        while (owner.AgeInTicks < owner.LifespanInTicks - 1) owner.AgeOneTick();
        world.EvolveOneTick(); // 坐化——袋落（灵气 500 已归还，袋在地面：7＋100 缕封灵占盘）
        Assert.Single(world.GroundBags);
        world.DequeueEvents();
        walletAfterDeath = world.WalletBalance.Strands;

        for (var t = 0; t < 10; t++) world.EvolveOneTick(); // 倒计时未满——袋还在
        Assert.Single(world.GroundBags);
        Assert.Equal(walletAfterDeath, world.WalletBalance.Strands); // 消散前钱包分毫不动

        world.EvolveOneTick(); // 倒计时走完——袋消散

        Assert.Empty(world.GroundBags);
        Assert.Equal(walletAfterDeath + 107, world.WalletBalance.Strands); // 封灵 107 缕全额归还（7 灵晶＋100 丹；消失即回归——不是立马回归）
        var dissolved = world.DequeueEvents().OfType<DeathBagDissolved>().Single();
        Assert.Equal(107, dissolved.Returned.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 袋律_兽杀袋挂兽身_毙兽者连袋尽得()
    {
        var rules = WildsRules.Standard with { WanderingBeastQiMin = 200, WanderingBeastQiMax = 200 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(31));
        world.DequeueEvents();
        var victim = NewMan(world, "带灵晶人");
        world.EndowForTest(victim, 100);
        victim.Spend(Qi.Of(100));                                 // 丹的来路（丹不凭空生——账才平）
        victim.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));
        GiveStones(world, victim, 7);

        for (var t = 0; t < 42; t++) world.EvolveOneTick(); // 第 40 息强兽噬人——袋被兽舔走

        Assert.Equal(1, world.DevouredTotal);
        Assert.Empty(world.GroundBags);                     // 不落地——挂兽身
        Assert.Single(world.DequeueEvents().OfType<DeathBagLicked>());
        var beast = Assert.Single(world.Beasts);
        Assert.NotNull(beast.CarriedBag);                   // 袋挂兽身不计时
        Assert.Equal(7, beast.CarriedBag!.Stones);

        // 强者毙兽——连袋尽得
        var slayer = NewMan(world, "猎兽人");
        world.EndowForTest(slayer, 1_000);
        beast.AttackCooldown = 0;
        world.EvolveOneTick(); // 兽袭最弱（猎兽人 1000 缕……兽 200 不敌）——人胜兽亡

        Assert.Equal(2, world.BeastsSlainTotal);            // 开场饿兽＋这头——毙兽者连袋尽得
        Assert.Equal(7, slayer.Stones);                     // 连袋尽得
        Assert.Single(slayer.Pills);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 袋律_决斗无袋_实物不经袋直拿()
    {
        var world = NewWorld();
        world.DequeueEvents();
        var loser = NewMan(world, "败者");
        world.EndowForTest(loser, 200);
        loser.Spend(Qi.Of(100));                                  // 丹的来路（丹不凭空生——账才平）
        loser.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));      // 丹蕴灵 100
        GiveStones(world, loser, 7);
        var winner = NewMan(world, "胜者");
        world.EndowForTest(winner, 2_000);

        world.Duel(winner, loser); // 胜者直接全拿

        Assert.Empty(world.GroundBags);                     // 决斗无袋——实物不经袋
        Assert.Equal(7, winner.Stones);                     // 灵晶直拿
        Assert.Single(winner.Pills);                        // 丹直拿（丹蕴灵 100 在胜者身上）
        Assert.True(world.Audit().Passed);
    }
}
