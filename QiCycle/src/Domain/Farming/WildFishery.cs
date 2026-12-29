using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

using QiCycle.Domain.Audit;

namespace QiCycle.Domain.Farming;

/// <summary>
/// 野钓规则（DESIGN.md 2.11 第 4 条）：一次一竿、冷却一程，成功才得一尾
/// （草案成功率 15%、冷却 20 息）；所得多为下品/中品灵鱼，蕴灵上限按品阶 400/800/1200。
/// 野钓是零散外快，不是主粮——坑田鱼稻共生（FishRiceField）才是成片的养殖主路。
/// </summary>
public sealed record FishingRules(
    int CooldownTicks = 20,
    int SuccessPercent = 15,
    int FishSlots = 3,
    long FishIntakePerTick = 8,
    int RespawnEveryTicks = 40)
{
    public static FishingRules Standard => new();
}

/// <summary>野外一尾灵鱼（品阶决定蕴灵上限：下 400 / 中 800 / 上 1200）。</summary>
public sealed class WildFish
{
    private long _carryMicro;

    public int Grade { get; }
    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.FishCap(Grade));

    public WildFish(int grade) => Grade = GradeRules.Clamp(grade);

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

/// <summary>
/// 野钓水泽（独立聚合根·自带私有钱包，不接世界 GenesisWallet）——鱼自水泽钱包 Draw 吸灵，
/// 一竿一尾、15% 上钩，钓得整尾易主给钓者；空竿不产一丝灵气。
/// 恒等式：立账之盘 == 水泽钱包 + 水中灵鱼蕴灵 + 钓者持有（灵气＋修为）。
/// 定位（2026-12-29 审计注）：世界局渔路实际走 FishPond（接世界钱包）；本类是渔规则的
/// 独立迷你世界，现仅测试使用（StageBeastPenTests 野钓档）——应用层「镜像 WildFishery
/// 15% 成数」指其参数口径，非复用其账。
/// </summary>
public sealed class WildFishery
{
    private readonly FishingRules _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<WildFish> _fish = new();
    private int _cooldown;

    public Qi InitialPool { get; }
    public Qi ExternalIn { get; private set; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildFish> Fish => _fish;
    public long CastsTotal { get; private set; }
    public long CaughtTotal { get; private set; }
    public Qi CaughtQiTotal { get; private set; }

    public WildFishery(FishingRules rules, Qi initialPool, IRng rng)
    {
        _rules = rules;
        InitialPool = initialPool;
        _rng = rng;
        _wallet = new GenesisWallet(initialPool);
        for (var i = 0; i < rules.FishSlots; i++)
            _fish.Add(new WildFish(RollGrade()));
    }

    /// <summary>钓者带着随身灵气来下竿（外部带入——核账记入来源）。</summary>
    public void RegisterExternalWealth(Qi amount) => ExternalIn += amount;

    /// <summary>野鱼品阶：下品为主，中品偶见，上品稀少（75% / 20% / 5%）。</summary>
    private int RollGrade()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 75 ? 0 : roll <= 95 ? 1 : 2;
    }

    public void EvolveOneTick()
    {
        Tick++;
        if (_cooldown > 0) _cooldown--;
        foreach (var fish in _fish)
        {
            var want = fish.AccumulateIntake(_rules.FishIntakePerTick * Qi.MicroPerStrand);
            if (want <= 0) continue;
            var room = fish.Cap.Strands - fish.Stored.Strands;
            if (room <= 0) continue;
            var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
            if (give <= 0) continue;
            _wallet.Withdraw(Qi.Of(give));
            fish.Grow(Qi.Of(give));
            _ledger.RecordDraw(Tick, "野鱼", Qi.Of(give));
        }
        if (Tick % _rules.RespawnEveryTicks == 0 && _fish.Count < _rules.FishSlots)
            _fish.Add(new WildFish(RollGrade()));
    }

    /// <summary>下竿一钓：冷却中或没钓上（85% 空竿）皆无所得；钓上则整尾易主。</summary>
    public Qi Cast(Cultivator fisher)
    {
        if (_cooldown > 0) return Qi.Zero;
        _cooldown = _rules.CooldownTicks;
        CastsTotal++;
        if (_rng.NextLong(1, 100) > _rules.SuccessPercent)
            return Qi.Zero;

        // 挑一尾有蕴灵的鱼（优先小个体：钓得起）
        WildFish? pick = null;
        foreach (var f in _fish)
        {
            if (!f.Stored.IsPositive) continue;
            if (pick == null || f.Stored.Strands < pick.Stored.Strands) pick = f;
        }
        if (pick == null) return Qi.Zero;
        var qi = pick.TakeAll();
        _fish.Remove(pick);
        fisher.Receive(qi);
        CaughtTotal++;
        CaughtQiTotal += qi;
        _ledger.RecordTransfer(Tick, "野鱼", fisher.LedgerName, qi);
        return qi;
    }

    public FieldAudit Audit(Cultivator fisher)
    {
        long fishHold = 0;
        foreach (var f in _fish) fishHold += f.Stored.Strands;
        return new FieldAudit(Tick,
            InitialPool.Strands + ExternalIn.Strands
            - _wallet.Balance.Strands
            - fishHold
            - fisher.Qi.Strands - fisher.Invested.Strands);
    }
}
