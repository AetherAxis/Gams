using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阶梯七「荒野垦殖」（DESIGN.md 2.16，2026-12-22 拍板：从零重立，逐条设定）总规则：
/// 撤掉预设区划（村/镇/市留给将来涌现）与每息自动吐纳——天地只是一潭沉睡的灵气
/// （唯一钱包），一切显性产出都是劳动的结果。
///
/// 荒·一【野草自生】（2026-12-22 拍板「荒野留灵草，冷启动用」）：
/// 散生灵草慢自生（一息两缕）、限株封顶——野采是活路，不是主路。
/// 荒·二【饿兽上门 · 游兽噬人】（2026-12-22 拍板「荒野留灵兽，灵兽会攻击人类，
/// 逼人修炼、买功法」）：冷启动第一息必至一头饿兽（自走棋野怪波——上门被打死，
/// 蕴灵归人为冷启动首笔进项）；之后灵兽游荡而来、主动袭人——威胁催生修炼的需求。
/// </summary>
public sealed record WildsRules(
    int HerbSproutEveryTicks = 24,
    int MaxWildHerbs = 3,
    long WildHerbIntakePerTick = 2,
    long FirstBeastAtTick = 1,
    long FirstBeastQi = 3,
    int BeastArriveEveryTicks = 40,
    int MaxWildBeasts = 2,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    long MortalBloodPower = 5)
{
    public static WildsRules Standard => new();
}

/// <summary>
/// 荒野载体（一株野草 / 一头游兽）——蕴灵容器，上限按三品总表。
/// 草慢吸灵（荒·一）；兽不吐纳，只是荒野里的蕴灵行走者（荒·二）。
/// </summary>
public sealed class WildsCarrier
{
    private long _carryMicro;

    public bool IsHerb { get; }
    public int Grade { get; }
    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    /// <summary>袭击冷却（息）——兽专用，草恒 0。</summary>
    internal int AttackCooldown { get; set; }

    internal WildsCarrier(bool isHerb, int grade)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
    }

    internal long AccumulateIntake(long microPerTick)
    {
        _carryMicro += microPerTick;
        var whole = _carryMicro / Qi.MicroPerStrand;
        _carryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    internal void Grow(Qi amount) => Stored += amount;

    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        return stored;
    }
}
