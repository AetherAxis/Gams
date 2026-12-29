namespace QiCycle.Domain.Common;

/// <summary>
/// 亚缕吸收累加器——「一息慢吸」的小数由余数承接（见 <see cref="Qi"/>：账面永远只有整数缕，
/// 吐纳速率里的小数不进账本）。
/// 荒野载体（野草）与野钓灵鱼各持一份（R2·2026-12-29 合一——原两处同型拷贝）。
/// </summary>
internal struct MicroAccumulator
{
    private long _carryMicro;

    /// <summary>累加本息微额，返回折成的整数缕（余数留在累加器里等下一息）。</summary>
    public long Accumulate(long microPerTick)
    {
        _carryMicro += microPerTick;
        var whole = _carryMicro / Qi.MicroPerStrand;
        _carryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
