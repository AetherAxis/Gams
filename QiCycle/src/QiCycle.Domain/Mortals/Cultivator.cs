using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Mortals;

/// <summary>
/// 修士（③ 中转容器）——天地灵气的搬运工：<b>不直接引地脉</b>（铁律，DESIGN.md 一·3），
/// 只能采灵药炼化为体内灵气；寿尽坐化，蕴灵全额归还创世钱包。
///
/// 阶段二无境界无突破：体内灵气（<see cref="Qi"/>）即全部持有。采集速率 =
/// 基数 × 灵根倍率，常有非整数（2.2 倍根）——与灵药同理，小数留在
/// <see cref="_harvestCarryMicro"/> 里攒够一缕才入账，账面分毫不差。
/// 走账由聚合根执行：采集是「灵药 → 修士」的易主（不动钱包），
/// 坐化是「修士 → 钱包」的归还。
/// </summary>
public sealed class Cultivator
{
    public CultivatorId Id { get; }

    /// <summary>账本落款名（名册认人，重名按代次加注——账本另有编号）。</summary>
    public string LedgerName { get; }

    /// <summary>灵根（觉醒时掷定，一生不移——转世才重掷）。</summary>
    public SpiritRoot Root { get; }

    /// <summary>体内灵气（采自灵药、尚未炼化的持有，缕）。</summary>
    public Qi Qi { get; private set; }

    public long AgeInTicks { get; private set; }

    /// <summary>寿元（息，觉醒时掷定——凡人身板，不随境界延）。</summary>
    public long LifespanInTicks { get; }

    /// <summary>采集意愿余数（百万分之一缕）——攒够一缕才采。</summary>
    private long _harvestCarryMicro;

    internal Cultivator(CultivatorId id, string ledgerName, SpiritRoot root, long lifespanInTicks)
    {
        Id = id;
        LedgerName = ledgerName;
        Root = root;
        LifespanInTicks = lifespanInTicks;
    }

    /// <summary>寿尽（该坐化了——灵气全额归还，位子腾出）。</summary>
    public bool HasLivedOut() => AgeInTicks >= LifespanInTicks;

    internal void AgeOneTick() => AgeInTicks++;

    /// <summary>聚合根入账：采得的灵气入体。</summary>
    internal void Receive(Qi amount) => Qi += amount;

    /// <summary>坐化结算：体内灵气全额归还（聚合根送回钱包并销名）。</summary>
    internal Qi TakeAll()
    {
        var qi = Qi;
        Qi = Qi.Zero;
        _harvestCarryMicro = 0;
        return qi;
    }

    /// <summary>
    /// 累加本息的采集意愿（百万分缕），返回攒够的整缕数——
    /// 「想要」而非「拿到」：灵田给不给、给多少，聚合根说了算。
    /// </summary>
    internal long AccumulateHarvestWant(long microPerTick)
    {
        _harvestCarryMicro += microPerTick;
        var whole = _harvestCarryMicro / Qi.MicroPerStrand;
        _harvestCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
