using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」政·一/政·二验收（DESIGN.md 2.16——一条规则一组单元测试）：
///   政·一【村长名分 · 自带功法权 · 兽波冲首领】：自立即刻生效（谁都可以当）；
///   兽波额外一头直冲在位村长（冲的是位子不是实力——被冲者恒为村长）；
///   弱村长被噬则位子悬空、强村长毙之得战利品。
///   政·二【决斗挑战 · 败者身亡】：实力高者胜，败者随身全数归胜者，位子随之易主/保位。
/// </summary>
public class StageChiefTests
{
    /// <summary>聚落名分自带——有村长的地点兽波额外多一头（不占游荡上限）。</summary>
    private static void RunToWave(WildsWorld world, int waveTick)
    {
        for (var t = 0; t < waveTick; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");
        }
    }

    [Fact]
    public void 政一_自立即刻生效_谁都可以当()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var mortal = world.BirthMortal("陈守拙"); // 凡体 0 灵气——位子不认实力只认口气

        var seat = world.ClaimChief("青禾村", mortal);

        Assert.Equal(ChiefKind.VillageChief, seat.Kind);
        Assert.True(world.Registry.IsChief("青禾村", mortal.Id));
        Assert.Equal(mortal.Id, world.Registry.ChiefOf("青禾村"));
        Assert.Equal("青禾村", world.LocationOf(mortal)); // 立名分即落脚此村
        Assert.Single(world.DequeueEvents().OfType<ChiefClaimed>());
    }

    [Fact]
    public void 政一_兽波额外一头直冲村长_普通兽仍袭最弱()
    {
        var rules = WildsRules.Standard;
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(41));
        var chief = world.BirthMortal("陈守拙");
        var villager = world.BirthMortal("孟小楼");
        world.ClaimChief("青禾村", chief);

        RunToWave(world, (int)rules.BeastArriveEveryTicks); // 第 40 息：第一波

        var hunts = world.DequeueEvents().OfType<ChiefHuntArrived>().ToList();
        Assert.Single(hunts);                          // 额外一头：冲首领
        Assert.Equal(chief.Id, hunts[0].ChiefId);      // 直冲在位村长
        Assert.Equal("青禾村", hunts[0].Location);
        Assert.True(hunts[0].Qi.Strands >= rules.ChiefHuntQiMin, "冲首领的兽蕴灵高于普通游兽下限");
        Assert.Equal(1, world.ChiefHuntsTotal);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 政一_弱村长被冲兽噬_位子悬空()
    {
        var rules = WildsRules.Standard with { ChiefHuntQiMin = 200, ChiefHuntQiMax = 200 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(43));
        var chief = world.BirthMortal("陈守拙"); // 凡体 5 缕血气
        world.ClaimChief("青禾村", chief);

        RunToWave(world, (int)rules.BeastArriveEveryTicks + 1); // 第 40 息兽至，41 息到点即冲

        // 凡体村长挡不住冲位子的兽：人亡位悬
        Assert.Empty(world.Cultivators);
        Assert.Null(world.Registry.ChiefOf("青禾村"));   // 位子悬空——谁都可以再当
        Assert.False(world.Registry.IsChief("青禾村", chief.Id));
        Assert.Equal(1, world.DevouredTotal);
        Assert.Contains(world.DequeueEvents(), e => e is WildsCultivatorDevoured);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 政一_强村长毙冲兽_得战利品_保位()
    {
        var rules = WildsRules.Standard with { ChiefHuntQiMin = 100, ChiefHuntQiMax = 100 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(47));
        var chief = world.BirthMortal("武大器");
        world.ClaimChief("青禾村", chief);
        world.EndowForTest(chief, 300); // 灵气 300＋血气 5 ＞ 冲首领的兽 100

        RunToWave(world, (int)rules.BeastArriveEveryTicks + 1);

        // 时间线：第 1 息饿兽上门被毙；第 40 息游兽与冲首领兽同至、到点皆冲村长——全部被毙
        Assert.NotEmpty(world.Cultivators);                    // 村长还在
        Assert.True(world.Registry.IsChief("青禾村", chief.Id)); // 位子保住
        Assert.Equal(3, world.BeastsSlainTotal);               // 饿兽＋游兽＋冲首领兽
        var slainLoot = world.DequeueEvents().OfType<WildsBeastSlain>()
            .Aggregate(0L, (sum, e) => sum + e.Loot.Strands);
        Assert.Equal(300 + slainLoot, chief.Qi.Strands + chief.Digesting.Strands); // 战利品全数归村长（已化＋在化——杀兽即吞）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 政二_决斗实力高者胜_败者身亡_位子易主()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(53));
        var chief = world.BirthMortal("陈守拙");
        var challenger = world.BirthMortal("武大器");
        world.ClaimChief("青禾村", chief);
        world.EndowForTest(challenger, 50);  // 挑战者 55 缕之力
        world.EndowForTest(chief, 10);       // 村长 15 缕之力——弱

        var settled = world.ChallengeChief("青禾村", challenger, chief);

        Assert.Equal(challenger.Id, settled.WinnerId);
        Assert.Equal(chief.Id, settled.LoserId);
        Assert.Equal(10, settled.Spoils.Strands);              // 败者随身全数归胜者
        Assert.Single(world.Cultivators);                      // 败者除名
        Assert.DoesNotContain(chief, world.Cultivators);
        Assert.Equal(60, challenger.Qi.Strands);               // 50 ＋ 战利品 10
        Assert.True(world.Registry.IsChief("青禾村", challenger.Id)); // 位子易主
        Assert.Equal(10_000 - 60, world.WalletBalance.Strands);  // 钱包不动（Endow 60 已出；易主不添一缕）
        Assert.Single(world.DequeueEvents().OfType<ChiefChallengeSettled>());
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 政二_挑战失败_村长保位_挑战者身亡()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(59));
        var chief = world.BirthMortal("武大器");
        var challenger = world.BirthMortal("陈守拙");
        world.ClaimChief("青禾村", chief);
        world.EndowForTest(chief, 100);       // 村长 105 缕之力
        world.EndowForTest(challenger, 10);   // 挑战者 15 缕——不自量力

        var settled = world.ChallengeChief("青禾村", challenger, chief);

        Assert.Equal(chief.Id, settled.WinnerId);
        Assert.Equal(challenger.Id, settled.LoserId);
        Assert.Equal(10, settled.Spoils.Strands);
        Assert.Single(world.Cultivators);
        Assert.DoesNotContain(challenger, world.Cultivators);
        Assert.Equal(110, chief.Qi.Strands);                        // 100 ＋ 战利品 10
        Assert.True(world.Registry.IsChief("青禾村", chief.Id));     // 位子保住
        Assert.True(world.Audit().Passed);
    }
}
