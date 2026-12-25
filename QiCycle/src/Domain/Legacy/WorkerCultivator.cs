using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Legacy;

/// <summary>底层雇工岗位（DESIGN.md 2.11 第 11 条：只出力气，不做高附加值工作）。</summary>
public enum WorkerJob
{
    Idle,
    Mine,
    Field,
}

/// <summary>雇工被妖兽吃掉后的结算：转入妖兽的与溢出归还环境的各多少。</summary>
public sealed record WorkerEatResult(Qi EatenByBeast, Qi OverflowToEnvironment);

/// <summary>
/// 底层散修（雇工）——低成长、短寿、可召唤派工的劳力，工钱是微薄灵气。
///   • 品阶上限：下品终身止步炼气三层 / 中品六层 / 上品九层，永不筑基（MaxLayer = 3/6/9）；
///   • 寿元很短（默认 240–480 息，约 20–40 岁），到时自动坐化，随身灵气＋修为 Deposit 归还环境；
///   • 被妖兽吃掉：随身灵气＋修为转入妖兽，兽装不下的溢出 Deposit 归还环境——一缕不生；
///   • 突破同一般修士：成功炼入修为，失败四成 Deposit 归还环境；
///   • 工钱按息累加：下/中/上品 0.5 / 0.75 / 1 缕/息。
/// </summary>
public sealed class WorkerCultivator
{
    public long Id { get; }
    public string Name { get; }
    public int Grade { get; }
    public WorkerJob Job { get; set; }
    public int RealmIndex { get; private set; } // 雇工终身止步炼气（0）
    public int Layer { get; private set; }
    public Qi Qi { get; private set; }
    public Qi Invested { get; private set; }
    public long AgeInTicks { get; private set; }
    public long LifespanInTicks { get; }
    public bool Dead { get; private set; }
    public Qi WagesPaidTotal { get; private set; }

    private long _wageCarryMicro;

    public int MaxLayer => Grade switch { 0 => 3, 1 => 6, _ => 9 };

    /// <summary>工钱：下品 0.5 · 中品 0.75 · 上品 1 缕/息（百万分缕定点）。</summary>
    public long WageMicroPerTick => 500_000L + (long)Grade * 250_000L;

    public WorkerCultivator(long id, string name, int grade, long lifespanTicks, WorkerJob job = WorkerJob.Idle)
    {
        Id = id;
        Name = name;
        Grade = Math.Clamp(grade, 0, 2);
        LifespanInTicks = Math.Max(1, lifespanTicks);
        Job = job;
    }

    /// <summary>累加本息工钱，返回攒够的整缕数。</summary>
    public long AccumulateWage()
    {
        _wageCarryMicro += WageMicroPerTick;
        var whole = _wageCarryMicro / Qi.MicroPerStrand;
        _wageCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    public void ReceiveWage(Qi amount)
    {
        Qi += amount;
        WagesPaidTotal += amount;
    }

    public void AgeOneTick() => AgeInTicks++;

    public bool HasLivedOut() => AgeInTicks >= LifespanInTicks;

    public Qi Need() => Qi.Of(50L * (Layer + 1));

    /// <summary>
    /// 雇工尝试突破：只在本品阶上限（炼气三层/六层/九层）以内；
    /// 成功灵气炼入修为，失败四成溃散归还环境钱包。roll ∈ [0,1)。
    /// </summary>
    public bool TryBreakthrough(double roll, GenesisWallet wallet, Ledger ledger, long tick = 0)
    {
        if (Dead || Layer >= MaxLayer) return false;
        var need = Need();
        if (Qi < need) return false;
        if (roll < 0.8)
        {
            Qi -= need;
            Invested += need;
            Layer++;
            return true;
        }
        var lost = Math.Min((long)Math.Round(need.Strands * 0.4), Qi.Strands);
        if (lost > 0)
        {
            var loss = Qi.Of(lost);
            Qi -= loss;
            wallet.Receive(loss);
            ledger.RecordDeposit(tick, Name, loss);
        }
        return false;
    }

    /// <summary>寿尽/折损坐化：随身灵气＋已炼修为全额 Deposit 归还环境。</summary>
    public Qi Die(GenesisWallet wallet, Ledger ledger, long tick = 0, string reason = "坐化")
    {
        if (Dead) return Qi.Zero;
        Dead = true;
        var returned = Qi + Invested;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        if (returned.IsPositive)
        {
            wallet.Receive(returned);
            ledger.RecordDeposit(tick, Name, returned);
        }
        return returned;
    }

    /// <summary>
    /// 被妖兽吃掉：随身灵气＋修为转入那头妖兽（载体易主），妖兽装不下的溢出部分
    /// Deposit 归还环境——灵气只是换了个肚子，一缕不增不减。
    /// </summary>
    public WorkerEatResult BeEatenByBeast(ref Qi beastStored, Qi beastCap, GenesisWallet wallet, Ledger ledger, long tick = 0)
    {
        if (Dead) return new WorkerEatResult(Qi.Zero, Qi.Zero);
        Dead = true;
        var total = Qi + Invested;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        var room = Math.Max(0, beastCap.Strands - beastStored.Strands);
        var eatenStrands = Math.Min(total.Strands, room);
        var eaten = Qi.Of(eatenStrands);
        var overflow = Qi.Of(total.Strands - eatenStrands);
        if (eaten.IsPositive)
        {
            beastStored += eaten;
            ledger.RecordTransfer(tick, Name, "妖兽", eaten);
        }
        if (overflow.IsPositive)
        {
            wallet.Receive(overflow);
            ledger.RecordDeposit(tick, Name, overflow);
        }
        return new WorkerEatResult(eaten, overflow);
    }
}
