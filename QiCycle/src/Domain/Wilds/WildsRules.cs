using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阶梯七「荒野垦殖」（DESIGN.md，2026-12-22 拍板：从零重立，逐条设定）总规则：
/// 撤掉预设区划与每息自动吐纳——天地只是一潭沉睡的灵气（唯一钱包），
/// 一切显性产出都是劳动的结果。
///
/// 荒·一【野草自生】：散生灵草慢自生（一息两缕）、限株封顶——野采是活路，不是主路。
/// 荒·二【饿兽上门 · 游兽噬人】：冷启动第一息必至一头饿兽（自走棋野怪波）；之后灵兽
/// 游荡而来、主动袭人——威胁催生修炼的需求。
/// 田·四【事实首领】（2026-12-23 拍板「没有村长——占多少灵田」）：兽波额外一头直冲
/// **该地田最多者**（冲的是田账上涌现的出头鸟不是实力）——枪打出头鸟，天地给
/// 土地兼并上自然反压；胜负仍只看实力。
/// 田·二【夺田】：同田可以力夺——实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却。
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
    long MortalBloodPower = 5,
    long ChiefHuntQiMin = 80,
    long ChiefHuntQiMax = 240)
{
    public static WildsRules Standard => new();

    /// <summary>
    /// 温世（2026-12-23 拍板「调一下兽祸强度，让人能活久点」）：
    /// 兽祸三闸一起松——**来稀**（节律 40→120 息，三年一头）、**来弱**（蕴灵 20~40 缕，
    /// 凡体血气 5＋几缕野气即可拒之）、**咬得少**（冷却 30→90 息，饱食期拉长）。
    /// 威胁仍在（饿兽首波照旧、冲头鸟兽不减）——需求引擎不熄火，只是人口磨盘放慢：
    /// 人均寿 5 岁 → 目标 20 岁上下，攒得动中期的饭。
    /// </summary>
    public static WildsRules Mild => new()
    {
        BeastArriveEveryTicks = 120,     // 三年一头（原 40 息）
        WanderingBeastQiMin = 20,
        WanderingBeastQiMax = 40,        // 弱兽（原上限 120——20~120 的骰子一半是绝杀）
        BeastAttackCooldownTicks = 90,   // 饱食三个月（原 30 息）
    };
}

/// <summary>
/// 地点禀赋（2026-12-23 世界局「几个带禀赋的地点」）：
/// 每个地点自带自己的野草容量/生发、游兽压力、田亩肥力、矿脉丰度、人口承载力与聚落互保。
/// **一地一禀赋不是锁**——禀赋只是天地给的底子；人能做什么仍由规则与劳动决定。
/// 未注册任何地点时，世界走旧版单一「旷野」口径（WildsRules 全局参数）——向后兼容。
/// </summary>
public sealed record WildsSiteRules(
    string Name,
    string Endowment = "荒地",
    int MaxWildHerbs = 3,
    int HerbSproutEveryTicks = 24,
    long WildHerbIntakePerTick = 2,
    int MaxWildBeasts = 2,
    int BeastArriveEveryTicks = 40,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    long OpeningBeastQi = 0,
    int FarmYieldPercent = 100,
    int MineYieldPercent = 100,
    int MineDepletionPerHarvestPercent = 0,
    int MortalCapacity = 8,
    int SettlementAidPercent = 0)
{
    /// <summary>地点的一行禀赋摘要（报告用）。</summary>
    public string Describe() =>
        $"{Name}（{Endowment}：野草{MaxWildHerbs}株·{HerbSproutEveryTicks}息生·每株每息吸灵气{WildHerbIntakePerTick}"
        + $" · 游兽{MaxWildBeasts}头·每{BeastArriveEveryTicks}息来·含灵气{WanderingBeastQiMin}~{WanderingBeastQiMax}"
        + (OpeningBeastQi > 0 ? $" · 开野饿兽含灵气{OpeningBeastQi}" : "")
        + (FarmYieldPercent != 100 ? $" · 田肥{FarmYieldPercent}%" : "")
        + (MineYieldPercent != 100 ? $" · 矿丰{MineYieldPercent}%" : "")
        + (MineDepletionPerHarvestPercent > 0 ? $" · 矿脉每采衰{MineDepletionPerHarvestPercent}%" : "")
        + (SettlementAidPercent > 0 ? $" · 聚落互保{SettlementAidPercent}%" : "")
        + $" · 人口承载{MortalCapacity}）";
}

/// <summary>
/// 荒野载体（一株野草 / 一头游兽）——蕴灵容器，上限按三品总表。
/// 草慢吸灵（荒·一）；兽不吐纳，只是荒野里的蕴灵行走者（荒·二）。
/// 死则袋律：兽把储物袋舔走——袋挂兽身不计时（毙兽者连袋尽得）。
/// </summary>
public sealed class WildsCarrier
{
    private long _carryMicro;

    public bool IsHerb { get; }
    public int Grade { get; }

    /// <summary>所在地点（地点禀赋：野草/游兽各归其地；null＝旧版不分区旷野）。</summary>
    public string? Location { get; }

    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    /// <summary>袭击冷却（息）——兽专用，草恒 0。</summary>
    internal int AttackCooldown { get; set; }

    /// <summary>冲出头鸟的兽记着要冲的人（田·四——冲的是田账；目标亡则退回袭最弱）。</summary>
    internal CultivatorId? HuntTarget { get; set; }

    /// <summary>兽舔走的储物袋（死则袋律——挂兽身不计时；毙兽者连袋尽得）。</summary>
    internal DeathBag? CarriedBag { get; set; }

    internal WildsCarrier(bool isHerb, int grade, string? location = null)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
        Location = location;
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
