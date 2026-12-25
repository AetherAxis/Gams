using QiCycle.Domain.Common;

namespace QiCycle.Domain.Legacy;

/// <summary>
/// 灵药（② 万物·载体）——从创世钱包吸灵、把灵气存成一株草。
///
/// 生发时掷定寿限（阶梯一规则）；蕴灵有上限（吸满冻结——「熟株」），
/// 寿尽枯亡、蕴灵全额归还钱包。它自己不动钱包：<b>吐纳的走账由聚合根
/// Region 执行</b>（先从钱包 Draw、再 Grow——金额对不上时天地一缕不多给）。
///
/// 吐纳速率 = 基数 × 浓度长势系数，常常不是整数缕。账本只认整数，
/// 于是速率的小数部分留在 <see cref="_intakeCarryMicro"/>（百万分之一缕的
/// 余数累加器）里慢慢攒——攒够一缕才走一次账。<b>账面因此分毫不差</b>，
/// 且同种子下完全可复现（无浮点累加漂移）。
/// </summary>
public sealed class SpiritHerb
{
    public HerbId Id { get; }

    /// <summary>蕴灵（已吸入并持有 1:1 的灵气，缕）。</summary>
    public Qi Stored { get; private set; }

    /// <summary>年龄（息）。</summary>
    public long AgeInTicks { get; private set; }

    /// <summary>寿限（息，生发时由天机骰掷定，一生不变）。</summary>
    public long LifespanInTicks { get; }

    /// <summary>吐纳余数（百万分之一缕）——攒够一缕才入账。</summary>
    private long _intakeCarryMicro;

    internal SpiritHerb(HerbId id, long lifespanInTicks)
    {
        Id = id;
        LifespanInTicks = lifespanInTicks;
    }

    /// <summary>蕴灵已到上限（熟株：冻结不再吐纳）。</summary>
    public bool IsSaturated(long storageCap) => Stored.Strands >= storageCap;

    /// <summary>寿尽（该枯亡了——蕴灵归还，位子腾出）。</summary>
    public bool HasLivedOut() => AgeInTicks >= LifespanInTicks;

    internal void AgeOneTick() => AgeInTicks++;

    /// <summary>聚合根入账：蕴灵增加（amount 已由聚合根按上限与钱包截断）。</summary>
    internal void Grow(Qi amount) => Stored += amount;

    /// <summary>聚合根易主：被修士采走（amount 已按浅采下手线/贪婪口径截断）。</summary>
    internal void Withdraw(Qi amount) => Stored -= amount;

    /// <summary>
    /// 累加本息的吐纳意愿（百万分缕），返回攒够的整缕数。
    /// 返回值是「想要」，不是「拿到」——聚合根还要过钱包。
    /// </summary>
    internal long AccumulateIntake(long microPerTick)
    {
        _intakeCarryMicro += microPerTick;
        var whole = _intakeCarryMicro / Qi.MicroPerStrand;
        _intakeCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    /// <summary>枯亡结算：蕴灵整株归还（聚合根负责把它送回钱包并销名）。</summary>
    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        _intakeCarryMicro = 0;
        return stored;
    }
}
