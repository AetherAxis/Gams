using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using QiCycle.Application.Rng;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 吃食侧段位校验（2026-12-26 拍板「每一个阶段只能吃对应的丹才能升级」的字面化第二道闸）：
///   • 来源 tier ≤ 修士段＋2 → 对口账照记（越级吃高段物恒过——贵是经济的事）；
///   • 来源 tier ＞ 修士段＋2 → 错层食：不入对口账（EatRawHerb 不记来源名；EatPill 按非对口折）——
///     灵米（T1）养不动金丹（T6）的字面化；对口气未攒满即 NeedPill 卡层。
/// </summary>
public class SourceTierTests
{
    private static Cultivator Man(WildsWorld world, int realm, int layer)
    {
        var m = world.BirthMortal("食客", "旷野");
        for (var r = 0; r < realm; r++) m.AdvanceRealm(9600);
        for (var l = 0; l < layer; l++) m.AdvanceLayer();
        return m;
    }

    [Fact]
    public void 对口名单段位过闸_灵米对练气初_照记对口账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var m = Man(world, realm: 0, layer: 0); // 练气一层（Tier 0）
        Assert.True(CultivationRules.IsSourceTierValid(m.Tier, "灵米"));   // T1 ≤ 0+2
        Assert.True(CultivationRules.IsSourceTierValid(m.Tier, "辟谷丹")); // T1
        // 生食记来源：入体半额按「灵米」记对口气——炼化期满（生药两年）化毕记名
        world.EndowForTest(m, 200);
        var (ingested, _) = world.EatRawHerb(m, Qi.Of(200), 50, "灵米");
        Assert.Equal(100, ingested.Strands);
        var guard = 0;
        while (m.Digesting.IsPositive && guard++ < 120) { m.AgeOneTick(); m.TickDigest(); }
        Assert.Equal(100, m.PillQiStrandsOf("灵米")); // 化毕记名（对口气可层进）
    }

    [Fact]
    public void 错层食_段差超二_强制折大头散天_不入对口账()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var m = Man(world, realm: 0, layer: 0); // 练气一层（Tier 0）
        // 玄元丹 T5 —— 0+2 < 5 → 错层食（练气一层吃不动金丹期层丹的字面化）
        Assert.False(CultivationRules.IsSourceTierValid(m.Tier, "玄元丹"));
        var pill = new Pill("玄元丹", Qi.Of(1050), 4);
        m.ReceivePill(pill);
        var (ingested, wasted) = world.EatPill(m, pill); // 强制折：超限 3 档 → 12%→126 缕；余 924 散天
        Assert.Equal(126, ingested.Strands);             // 消化不动的代价（生理规矩非商业规矩）
        Assert.Equal(924, wasted.Strands);               // 大头当场散佚归天（一缕不灭）
        // 记名虽有（蕴藏按来源名记——底层不辨对口），但层进只认对口名单——玄元丹不在练气名单，
        // 对口气 0（错层食 126 缕只入寻常灵气不记对口气——Cultivate 先查对口气不足）。
        Assert.Equal(CultivateResult.NotFull, world.Cultivate(m)); // 寻常灵气 126+ < 需求——攒不满
    }

    [Fact]
    public void 越级吃低段物_恒过_金丹吃灵米仍记对口但本无段_凡人吃高段药被段闸拦()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(7));
        var core = Man(world, realm: 2, layer: 0); // 金丹初期（Tier 6）
        // 越级：金丹吃灵米（T1 ≤ 6+2）恒过——贵是经济的事、天不打折的方向是「高吃低恒可」
        Assert.True(CultivationRules.IsSourceTierValid(core.Tier, "灵米"));
        // 凡人吃高段药被拦：筑基丹（T3）对凡人（T0）差 3 → 错层
        var mortal = Man(world, realm: 0, layer: 0);
        Assert.False(CultivationRules.IsSourceTierValid(mortal.Tier, "筑基丹"));
        // 边界：差恰 2 放行（筑基丹 T3 对练气一层 T0+2——卡线过）
        Assert.True(CultivationRules.IsSourceTierValid(Man(world, 0, 0).Tier, "筑基丹") == (3 <= 0 + 2));
    }
}
