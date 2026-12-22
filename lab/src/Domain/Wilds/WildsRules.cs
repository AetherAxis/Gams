using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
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
/// 政·一【首领承威】（2026-12-23 拍板「兽波额外一头冲首领」）：有首领的地点，
/// 每次兽波额外多来一头直冲首领的兽——位子是实的：领功法之权，也顶更强的兽祸；
/// 兽冲首领看的是位子不是实力（被冲者恒为在位首领），胜负仍只看实力。
/// 挑战（政·二）：同地点决斗，实力高者胜——败者身亡，随身灵气＋修为尽数归胜者
/// （胜者装不下则溢出归还钱包），不添一缕。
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

    /// <summary>冲首领的兽记着要冲的人（政·一——冲的是位子；人亡则退回袭最弱）。</summary>
    internal CultivatorId? HuntTarget { get; set; }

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

/// <summary>聚落名分（政·一：名分跟随功能，跟着人走——不预设、不占账）。
/// 村长 / 镇长 / 市长同构，先立村长；镇市是后续规则位。</summary>
public enum ChiefKind
{
    None = 0,
    VillageChief = 1,
}

/// <summary>
/// 聚落名分册（政·一/政·二，2026-12-23 拍板「村长自带功法权」）——
/// 地点是事实存在，聚落自然形成，名分不占灵气账、不是灵气载体：
///   • <see cref="Claim"/>：人人都可自立为村长（谁都可以当——位子不认实力只认口气）；
///   • <see cref="Challenge"/>：同地点决斗挑战在位者，实力高者胜——败者身亡，
///     随身灵气＋修为尽数归胜者（装不下的溢出归还钱包），一缕不生不灭；
///   • 功法权是村子「自带的」：有了村长，村子就有功法可售（政·一之权，
///     知识不入灵气账——灵石枚数账对接传承目录，后续规则）。
/// </summary>
public sealed class SettlementRegistry
{
    private readonly Dictionary<string, ChiefSeat> _seats = new(StringComparer.Ordinal);

    /// <summary>某地的名分座（无册则空座）。</summary>
    public ChiefSeat SeatOf(string location)
        => _seats.TryGetValue(location, out var s) ? s : new ChiefSeat(ChiefKind.None, null);

    /// <summary>某地在位首领的编号（未设位则 null）。</summary>
    public CultivatorId? ChiefOf(string location) => SeatOf(location).Chief;

    /// <summary>某人在某地是否在位。</summary>
    public bool IsChief(string location, CultivatorId who)
        => _seats.TryGetValue(location, out var s) && s.HasChief && s.Chief == who;

    /// <summary>自立为王：村子的名分「自带」——谁都可以当，位子立刻生效。</summary>
    public ChiefSeat Claim(string location, CultivatorId who)
    {
        var seat = new ChiefSeat(ChiefKind.VillageChief, who); // 先立村长，镇市长同构后续规则
        _seats[location] = seat;
        return seat;
    }

    /// <summary>同地点决斗挑战（政·二）：实力高者胜——败者身亡，随身全数归胜者。
    /// 聚合根（WildsWorld）负责走账与除名；本册只裁决位子归属。
    /// 返回胜者编号；败者 ID 与战利品由事件带出。
    /// </summary>
    public CultivatorId Challenge(string location, CultivatorId challenger, CultivatorId chief,
        long challengerPower, long chiefPower)
    {
        var winner = challengerPower >= chiefPower ? challenger : chief;
        if (winner == challenger) _seats[location] = new ChiefSeat(ChiefKind.VillageChief, challenger);
        return winner;
    }

    /// <summary>首领亡故（被兽噬/坐化）：位子悬空——村子回归无主，谁都可以再当。</summary>
    public void Vacate(string location, CultivatorId who)
    {
        if (_seats.TryGetValue(location, out var s) && s.HasChief && s.Chief == who)
            _seats[location] = s with { Chief = null };
    }

    /// <summary>全部名分座快照（聚合根兽波冲首领用）。</summary>
    public IReadOnlyDictionary<string, ChiefSeat> Seats() => _seats;

    /// <summary>某人是否在任一地点在位；在则报出地名。</summary>
    public bool IsChiefAt(Cultivator who, out string location)
    {
        foreach (var (loc, s) in _seats)
        {
            if (s.HasChief && s.Chief == who.Id) { location = loc; return true; }
        }
        location = "";
        return false;
    }
}

/// <summary>聚落名分的在位记录（kind ＋ 人在——无人在即悬空）。</summary>
public sealed record ChiefSeat(ChiefKind Kind, CultivatorId? Chief)
{
    public bool HasChief => Chief is not null;
}
