using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Industry;

/// <summary>
/// 野矿脉规则（DESIGN.md 2.11 第 7 条）：品阶决定凝石速率与矿容（×1/×2/×3）；
/// 每条矿脉有守护灵兽，先击杀才能占据；矿主不亲自挥镐，雇 NPC 矿工开采。
/// </summary>
public sealed record MineVeinRules(
    int Grade = 0,
    int BaseCapStones = 20,
    int CondenseEveryTicks = 20,
    long SealedQi = 100,
    int ExtractBatch = 1)
{
    public static MineVeinRules Low => new(0);
    public static MineVeinRules Mid => new(1);
    public static MineVeinRules High => new(2);
}

/// <summary>
/// 野矿脉（聚合根·矿脉争夺）——发现 → 斩守护兽 → 占据 → 雇矿工 → 守业。
///   • 守护兽蕴灵自矿脉钱包 Draw；战败则阵亡，蕴灵全额 Deposit 归还环境（不入胜者之体）；
///   • 占据后矿脉按节律自钱包 Draw 封灵凝石（每枚 SealedQi 缕），矿容 = BaseCap × 品阶倍数；
///   • 矿主不挥镐：雇工 WorkOneTick 把矿脉灵石转入雇主库房（矿脉→雇主，枚数易主），
///     雇主以灵气付工钱（雇主灵气→雇工）；雇工寿尽 Deposit 归还环境；
///   • 守业：外来修士/势力来抢，矿主实力（灵气＋修为）压不过则矿脉易主（Claimed=false，剩余矿藏仍在世界账上；
///     矿主随身之物仍归本人所有——账不吞任何人的灵气）。
/// 恒等式：立账之盘 + 外部带入（矿主/雇工入局时随身） == 环境钱包 + 矿脉封灵 + 守护兽蕴灵
///         + 矿主持有（灵气＋修为＋持石封灵） + 雇工持有（灵气＋修为）。
/// </summary>
public sealed class MineVein
{
    private readonly MineVeinRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<WorkerCultivator> _workers = new();

    public Qi InitialPool { get; }
    public Qi ExternalIn { get; private set; }
    public int Grade => GradeRules.Clamp(_rules.Grade);
    public long Tick { get; private set; }
    public bool HasGuardian { get; private set; }
    public int GuardianGrade { get; private set; }
    public Qi GuardianStored { get; private set; }
    public bool Claimed { get; private set; }
    public bool LostClaim { get; private set; }
    public Cultivator? Owner { get; private set; }
    public long VeinStones { get; private set; }
    public long CapStones => _rules.BaseCapStones * GradeRules.Multiplier(Grade);
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WorkerCultivator> Workers => _workers;
    public long GuardianDeathsTotal { get; private set; }
    public long ExtractedStonesTotal { get; private set; }
    public long WorkerDeathsTotal { get; private set; }
    public long RaidsRepelledTotal { get; private set; }
    public long RaidsLostTotal { get; private set; }
    public Qi WagesPaidTotal { get; private set; }

    public MineVein(MineVeinRules rules, Qi initialPool)
    {
        _rules = rules;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
    }

    /// <summary>发现矿脉并引出守护灵兽（守护兽蕴灵自环境钱包划入，按矿脉品阶或更高）。</summary>
    public Qi Discover(int guardianGrade, Qi guardianStored)
    {
        GuardianGrade = GradeRules.Clamp(guardianGrade);
        var actual = Qi.Min(guardianStored, _wallet.Balance);
        if (actual.IsPositive)
        {
            _wallet.Withdraw(actual);
            _ledger.RecordDraw(Tick, "守护兽", actual);
        }
        GuardianStored = actual;
        HasGuardian = true;
        return actual;
    }

    /// <summary>斩守护兽：实力（灵气＋修为）须压过守卫；胜则兽亡尸解归还环境并占据矿脉，败则不改账。</summary>
    public bool AttackGuardian(Cultivator challenger)
    {
        if (!HasGuardian || Claimed) return false;
        var power = challenger.Qi.Strands + challenger.Invested.Strands;
        if (power <= GuardianStored.Strands) return false;
        if (GuardianStored.IsPositive)
        {
            _wallet.Receive(GuardianStored);
            _ledger.RecordDeposit(Tick, "守护兽", GuardianStored);
            GuardianStored = Qi.Zero;
        }
        HasGuardian = false;
        GuardianDeathsTotal++;
        Claimed = true;
        LostClaim = false;
        Owner = challenger;
        // 矿主带着随身之物入局（外部带入——核账记入来源）
        ExternalIn += challenger.Qi + challenger.Invested
                      + Qi.Of((long)challenger.Stones * _rules.SealedQi);
        return true;
    }

    /// <summary>矿脉演化一息：占据后每 CondenseEveryTicks 自环境封一枚石入矿脉（受矿容与钱包余额钳制）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        if (!Claimed || VeinStones >= CapStones) return;
        if (Tick % Math.Max(1, _rules.CondenseEveryTicks) != 0) return;
        if (_wallet.Balance.Strands < _rules.SealedQi) return;
        _wallet.Withdraw(Qi.Of(_rules.SealedQi));
        VeinStones++;
        _ledger.RecordDraw(Tick, "矿脉", Qi.Of(_rules.SealedQi));
    }

    /// <summary>雇一名底层散修（入局时随身的灵气修为记为外部带入）。</summary>
    public void HireWorker(WorkerCultivator worker)
    {
        if (worker.Dead) return;
        worker.Job = WorkerJob.Mine;
        _workers.Add(worker);
        ExternalIn += worker.Qi + worker.Invested;
    }

    /// <summary>
    /// 雇工干活一息：发工钱（雇主灵气 → 雇工）、采矿（矿脉灵石 → 雇主库房）、
    /// 雇工长岁；寿尽者坐化 Deposit 归还环境并离岗。矿主不亲自挥镐。
    /// </summary>
    public void WorkOneTick()
    {
        if (!Claimed || Owner == null)
        {
            // 未占据/已失矿：雇工无活可干，但仍在长岁、仍会坐化（避免黑账）
        }
        for (var i = _workers.Count - 1; i >= 0; i--)
        {
            var worker = _workers[i];
            if (worker.Dead)
            {
                _workers.RemoveAt(i);
                continue;
            }

            // 工钱：雇主灵气 → 雇工（工钱是雇主的成本，也是底层修士的活路；矿主无灵气则欠薪）
            var due = worker.AccumulateWage();
            if (due > 0 && Owner != null && Claimed)
            {
                var pay = Math.Min(due, Owner.Qi.Strands);
                if (pay > 0)
                {
                    var wage = Qi.Of(pay);
                    Owner.Dissipate(wage);       // 雇主账内划出
                    worker.ReceiveWage(wage);
                    WagesPaidTotal += wage;
                    _ledger.RecordTransfer(Tick, Owner.LedgerName, worker.Name, wage);
                }
            }

            // 采矿：矿脉灵石载体 → 雇主库房（雇工只出劳力，不产灵气）
            if (Claimed && Owner != null && VeinStones > 0)
            {
                var take = (int)Math.Min(_rules.ExtractBatch, VeinStones);
                if (take > 0)
                {
                    VeinStones -= take;
                    Owner.ReceiveStones(take);
                    ExtractedStonesTotal += take;
                    _ledger.RecordTransfer(Tick, "矿脉", Owner.LedgerName + "库房",
                        Qi.Of((long)take * _rules.SealedQi));
                }
            }

            worker.AgeOneTick();
            if (worker.HasLivedOut())
            {
                worker.Die(_wallet, _ledger, Tick, "寿尽");
                WorkerDeathsTotal++;
                _workers.RemoveAt(i);
            }
        }
    }

    /// <summary>守业：外来修士/势力来抢矿——矿主实力（灵气＋修为）足够则守住，不足则失矿。</summary>
    public bool DefendAgainstRaid(long rivalPower)
    {
        if (!Claimed || Owner == null) return false;
        var ownPower = Owner.Qi.Strands + Owner.Invested.Strands;
        if (ownPower >= rivalPower)
        {
            RaidsRepelledTotal++;
            return true;
        }
        Claimed = false;
        LostClaim = true;
        RaidsLostTotal++;
        return false;
    }

    public FieldAudit Audit()
    {
        long workersHold = 0;
        foreach (var w in _workers)
            if (!w.Dead) workersHold += w.Qi.Strands + w.Invested.Strands;
        var ownerHold = 0L;
        if (Owner != null)
            ownerHold = Owner.Qi.Strands + Owner.Invested.Strands
                        + (long)Owner.Stones * _rules.SealedQi;
        var error = InitialPool.Strands + ExternalIn.Strands
                    - _wallet.Balance.Strands
                    - VeinStones * _rules.SealedQi
                    - GuardianStored.Strands
                    - ownerHold
                    - workersHold;
        return new FieldAudit(Tick, error);
    }
}
