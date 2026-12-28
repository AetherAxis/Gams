using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」涌·一验收（DESIGN.md 市与交易·痛点生技艺——一条规则一组单元测试）：
///   知识不白给（功法不随位子、书架空架）——技艺进世界的唯一来路是**痛点显形，谁疼谁悟**
///   （2026-12-23 拍板：「矿死人→阵法、被妖兽杀→炼器、灵田→灵农、练气三层卡→炼丹——
///   这样到练气4层时4个职业就都涌现出来了」；吐纳诀节点同日「触发器换一种方式」——
///   带气者被噬撤换为**气满者本人憋出**）：
///   悟出记**一人**名册（一人独得，扩散靠上架售诀/传授）、一技一悟（首次触发之后不再生）、
///   知识不入灵气账（天地法则 4——恒等式分毫不动）。
/// </summary>
public class StageEmergenceTests
{
    /// <summary>剧本骰（掷骰确定性：按序出值、用尽粘滞末值）。</summary>
    private sealed class ScriptedRng(params double[] rolls) : IRng
    {
        private int _i;
        public double NextDouble() => rolls[Math.Min(_i++, rolls.Length - 1)];
        public double NextRange(double min, double max) => min;
        public long NextLong(long min, long max) => min;
    }

    /// <summary>测试用根（倍率定值——掷骰谱是 BirthMortal 的事）。</summary>
    private static SpiritRoot Root(double mult) => new($"测试根×{mult}", mult, 100);

    /// <summary>静世（无草无兽——只留岁月，专测单一痛点触发）。</summary>
    private static WildsRules QuietWorld => WildsRules.Standard with
    {
        FirstBeastAtTick = long.MaxValue,
        MaxWildBeasts = 0,
        MaxWildHerbs = 0,
    };
    [Fact]
    public void 修行之门_引气丹开脉_未服攒满不掷_开脉后口粮层进()
    {
        // 十拍（2026-12-25）「吐纳诀去掉，改成引气丹」：修行之门是丹药开脉——未服引气丹攒满也不掷
        var world = new WildsWorld(QuietWorld, Qi.Of(10_000), new ScriptedRng(0.1));
        var full = world.BirthMortal("孟气满", null, Root(1.0));
        world.EndowForTest(full, 160);                      // 攒满一层需求——压不动（无诀）

        var result = world.Cultivate(full);

        Assert.Equal(CultivateResult.NoIgnition, result);   // 修行未启——攒满也不掷（开脉靠药不靠诀）
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>()); // 十拍：气满不涌现「诀」——修行之门是引气丹
        Assert.Equal(160, full.Qi.Strands);                 // 账分毫不动
        Assert.True(world.Audit().Passed);

        // 服引气丹开脉（十拍「吃了引气丹踏上修行路」）——造局用测试后门直开脉
        full.StartCultivationForTest();
        world.EndowForTest(full, 320);
        world.EatRawHerb(full, Qi.Of(320), 50, "灵米"); // 灵米生食半额入体 160 缕
        while (full.Digesting.IsPositive) { full.AgeOneTick(); full.TickDigest(); } // 嚼化入对口气（生药炼化期）
        Assert.Equal(160, full.PillQiStrandsOf("灵米"));
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(full)); // 开脉即修行——下一息层进
        Assert.Equal(1, full.Layer);

        // 一技一悟：第二个气满者再无涌现（封死如旧——后来者只能靠交易得诀）
        var latecomer = world.BirthMortal("灵晶后来", null, Root(1.0));
        world.EndowForTest(latecomer, 160);
        Assert.Equal(CultivateResult.NoIgnition, world.Cultivate(latecomer));
        Assert.False(latecomer.HasStartedCultivation); // 后来者仍未开脉（吃引气丹才开）
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>());
        Assert.True(world.Audit().Passed);                  // 知识不入灵气账
    }
}
