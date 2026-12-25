using QiCycle.Domain.Common;

namespace QiCycle.Domain.Legacy;

/// <summary>妖兽编号（区域内递增，永不复用）。</summary>
public readonly record struct BeastId(long Serial)
{
    public override string ToString() => $"妖兽#{Serial}";
}

/// <summary>
/// 妖兽（② 万物·载体）——与灵药同族的血肉形态：从创世钱包吸灵、存成一头兽。
///
/// 与灵药两处不同：吸灵更慢而稳（10 缕/息）但<b>不死</b>（万物不死不灭，DESIGN.md 2.2）
/// ——无人猎杀时冻结在蕴灵上限，成「死期存款」（DESIGN.md 六）；被猎即整头易主
/// （精气全额转入修士，妖兽销名——无归还，账上是与割药同一笔）。
/// 吐纳速率的小数与灵药同理攒在余数累加器里，账面只有整数。
/// </summary>
public sealed class SpiritBeast
{
    public BeastId Id { get; }

    /// <summary>蕴灵（已吸入并持有 1:1 的灵气，缕）。</summary>
    public Qi Stored { get; private set; }

    /// <summary>吐纳余数（百万分之一缕）——攒够一缕才入账。</summary>
    private long _intakeCarryMicro;

    internal SpiritBeast(BeastId id) => Id = id;

    /// <summary>蕴灵已到上限（冻结——无人猎时的死期存款形态）。</summary>
    public bool IsSaturated(long storageCap) => Stored.Strands >= storageCap;

    /// <summary>聚合根入账：蕴灵增加。</summary>
    internal void Grow(Qi amount) => Stored += amount;

    /// <summary>累加本息的吐纳意愿（百万分缕），返回攒够的整缕数。</summary>
    internal long AccumulateIntake(long microPerTick)
    {
        _intakeCarryMicro += microPerTick;
        var whole = _intakeCarryMicro / Qi.MicroPerStrand;
        _intakeCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    /// <summary>猎杀结算：蕴灵整头易主（聚合根送入修士并销名）。</summary>
    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        _intakeCarryMicro = 0;
        return stored;
    }
}
