using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Mortals;

/// <summary>
/// 修士（③ 中转容器）——天地灵气的搬运工：<b>不直接引地脉</b>（铁律，DESIGN.md 一·3），
/// 只能采灵药炼化为体内灵气；寿尽坐化，随身灵气＋已炼修为一并归还创世钱包。
///
/// 账户两格（DESIGN.md 2.2）：<see cref="Qi"/>（随身灵气——可花）与
/// <see cref="Invested"/>（已炼修为——锁定，只随坐化归还）。突破成功把灵气炼入修为
/// （账户内转移，不动钱包），失败则四成溃散归还钱包。天梯见本地规则：
/// 修为沿「需求＝base×1.35^层」逐层攀爬，<see cref="IsCapped"/>＝本地封顶
/// （筑基圆满——再往上要更大的天地，那是后续阶梯的徙出）。
///
/// 走账由聚合根执行：采集是「灵药 → 修士」的易主，突破炼化是账户内转移，
/// 坐化与溃散是「修士 → 钱包」的归还。速率小数攒够一缕才入账（整数账纪律）。
/// </summary>
public sealed class Cultivator
{
    public CultivatorId Id { get; }

    /// <summary>账本落款名（名册认人，重名按代次加注——账本另有编号）。</summary>
    public string LedgerName { get; }

    /// <summary>灵根（觉醒时掷定，一生不移——转世才重掷）。</summary>
    public SpiritRoot Root { get; }

    /// <summary>随身灵气（采自灵药、尚未炼化，缕）。</summary>
    public Qi Qi { get; private set; }

    /// <summary>已炼修为（突破炼入、锁定至坐化，缕）。</summary>
    public Qi Invested { get; private set; }

    /// <summary>境界（天梯下标：0 炼气 · 1 筑基——空天梯局恒 0）。</summary>
    public int RealmIndex { get; private set; }

    /// <summary>层（境界内 0 起）。</summary>
    public int Layer { get; private set; }

    /// <summary>本地封顶（天梯之巅：修为到此为止，无层可破、无药可采）。</summary>
    public bool IsCapped { get; private set; }

    public long AgeInTicks { get; private set; }

    /// <summary>寿元（息，觉醒时掷定；大境界一成随之而宽）。</summary>
    public long LifespanInTicks { get; private set; }

    /// <summary>采集意愿余数（百万分之一缕）——攒够一缕才采。</summary>
    private long _harvestCarryMicro;

    /// <summary>突破尝试倒计时（息）——空天梯局不用。</summary>
    internal double BreakTimer { get; set; }

    internal Cultivator(CultivatorId id, string ledgerName, SpiritRoot root, long lifespanInTicks)
    {
        Id = id;
        LedgerName = ledgerName;
        Root = root;
        LifespanInTicks = lifespanInTicks;
    }

    /// <summary>寿尽（该坐化了——灵气与修为全额归还，位子腾出）。</summary>
    public bool HasLivedOut() => AgeInTicks >= LifespanInTicks;

    internal void AgeOneTick() => AgeInTicks++;

    /// <summary>聚合根入账：采得的灵气入体。</summary>
    internal void Receive(Qi amount) => Qi += amount;

    /// <summary>突破成功：本层需求灵气炼入修为（聚合根已保证 Qi ≥ need）。</summary>
    internal void Refine(Qi need)
    {
        Qi -= need;
        Invested += need;
    }

    /// <summary>突破失败：四成灵气溃散（聚合根负责送回钱包）。</summary>
    internal void Dissipate(Qi amount) => Qi -= amount;

    /// <summary>层进一（聚合根随后裁决境界晋升或封顶）。</summary>
    internal void AdvanceLayer() => Layer++;

    /// <summary>大境界晋升：层归零，寿元抬至新境界上限（取 max）。</summary>
    internal void AdvanceRealm(long lifespanFloorTicks)
    {
        RealmIndex++;
        Layer = 0;
        LifespanInTicks = Math.Max(LifespanInTicks, lifespanFloorTicks);
    }

    /// <summary>钉在最后一层、封顶（本地天梯之巅）。</summary>
    internal void MarkCapped(int lastLayer)
    {
        Layer = lastLayer;
        IsCapped = true;
    }

    /// <summary>坐化结算：随身灵气＋已炼修为全额归还（聚合根送回钱包并销名）。</summary>
    internal Qi TakeAll()
    {
        var total = Qi + Invested;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _harvestCarryMicro = 0;
        return total;
    }

    /// <summary>
    /// 累加本息的采集意愿（百万分缕），返回攒够的整缕数——
    /// 「想要」而非「拿到」：灵田给不给、需求让不让，聚合根说了算。
    /// </summary>
    internal long AccumulateHarvestWant(long microPerTick)
    {
        _harvestCarryMicro += microPerTick;
        var whole = _harvestCarryMicro / Qi.MicroPerStrand;
        _harvestCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
