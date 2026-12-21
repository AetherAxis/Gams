using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Flora;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain;

/// <summary>
/// 一方天地（聚合根）——组合①创世钱包与②万物（灵药），
/// <b>钱包恒等式的唯一执法者</b>：
///
/// <code>立账之盘 == 钱包余额 + Σ灵药蕴灵（+ 后续阶梯：修士持有）</code>
///
/// 不变式在构造中成立，且只在 <see cref="EvolveOneTick"/> 的域方法内变更——
/// 每一次灵气移动都是「钱包 ⇄ 载体」的整笔转移（Draw/Deposit 双入口记账），
/// 账面上没有任何一条第三条路。外部拿不到可变状态：钱包与灵药的写入口全部
/// internal，<see cref="Audit"/> 独立重算恒等式以自证清白。
///
/// 一息之账（次序即规格）：
///   ① 浓度定格——本息一切吐纳共用的长势系数，先于任何走账算定；
///   ② 长岁与枯亡——寿尽者的蕴灵整株归还钱包（归还的灵气下一息才滋养长势）；
///   ③ 生发——名额有空则新株入田（寿限此刻掷定，新株龄零）；
///   ④ 吐纳——未饱和的株自钱包吸灵（定点余数攒够一缕才入账）。
/// </summary>
public sealed class Region
{
    private readonly Rulebook _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly List<SpiritHerb> _herbs = new();
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();

    private double _spawnTimer;
    private long _nextHerbSerial = 1;

    public string Name => _rules.RegionName;
    public Qi Total => Qi.Of(_rules.TotalStrands);
    public long Tick { get; private set; }
    public Rulebook Rules => _rules;
    public IReadOnlyList<SpiritHerb> Herbs => _herbs;
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;

    /// <summary>累计生发株数（叙事统计，不入账）。</summary>
    public long SproutedTotal { get; private set; }

    /// <summary>累计枯亡株数（叙事统计，不入账）。</summary>
    public long WitheredTotal { get; private set; }

    public Region(Rulebook rules, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        _wallet = new GenesisWallet(Qi.Of(rules.TotalStrands)); // 开局即全额（演化开局：田从零生发）
        _spawnTimer = rules.HerbSpawnEvery;                     // 首株约一个生发节律后破土
    }

    /// <summary>演化一息（账的次序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        var factorMicro = GrowthFactorMicro();
        AgeAndWither();
        Sprout();
        Intake(factorMicro);
    }

    /// <summary>取出并清空自上次取以来的领域事件（生发/枯亡……）。</summary>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        if (_events.Count == 0) return Array.Empty<IDomainEvent>();
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }

    /// <summary>钱包恒等式核验（从实体状态独立重算，不走累计数）。</summary>
    public AuditResult Audit()
    {
        long holdings = 0, maxStored = 0;
        var saturated = 0;
        foreach (var herb in _herbs)
        {
            holdings += herb.Stored.Strands;
            if (herb.Stored.Strands > maxStored) maxStored = herb.Stored.Strands;
            if (herb.IsSaturated(_rules.HerbStorageCap)) saturated++;
        }
        var withinCap = _herbs.Count <= _rules.HerbSlots && maxStored <= _rules.HerbStorageCap;
        var error = _rules.TotalStrands - _wallet.Balance.Strands - holdings;
        return new AuditResult(Tick, Name, Total, _wallet.Balance, Qi.Of(holdings),
            _herbs.Count, saturated, Qi.Of(maxStored), error, withinCap,
            _ledger.DrawnTotal, _ledger.DepositedTotal);
    }

    // ================== 一息之账（次序即规格） ==================

    /// <summary>① 浓度定格：余额占盘比 → 长势系数（百万分比定点数）。</summary>
    private long GrowthFactorMicro()
    {
        var concentration = (double)_wallet.Balance.Strands / _rules.TotalStrands;
        var factor = _rules.GrowthFloor + _rules.GrowthSpan * concentration; // 见底 ×0.2，满盘 ×1.5
        return Math.Clamp((long)Math.Round(factor * Qi.MicroPerStrand), 0, Qi.MicroPerStrand * 2);
    }

    /// <summary>② 长岁与枯亡：寿尽者蕴灵整株归还钱包、销名腾位。</summary>
    private void AgeAndWither()
    {
        for (var i = _herbs.Count - 1; i >= 0; i--)
        {
            var herb = _herbs[i];
            herb.AgeOneTick();
            if (!herb.HasLivedOut()) continue;
            var returned = herb.TakeAll();
            DepositToWallet(returned, herb.Id.ToString());
            _herbs.RemoveAt(i);
            WitheredTotal++;
            _events.Add(new HerbWithered(Tick, herb.Id, returned));
        }
    }

    /// <summary>③ 生发：节律到点且名额有空，新株入田（寿限掷定）。</summary>
    private void Sprout()
    {
        _spawnTimer -= 1.0;
        if (_spawnTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.HerbSpawnJitter, 1.0 + _rules.HerbSpawnJitter);
        _spawnTimer = _rules.HerbSpawnEvery * jitter;
        if (_herbs.Count >= _rules.HerbSlots) return; // 田满则候（等枯亡腾位）
        var lifespan = _rng.NextLong(_rules.HerbLifespanMin, _rules.HerbLifespanMax);
        var herb = new SpiritHerb(new HerbId(_nextHerbSerial++), lifespan);
        _herbs.Add(herb);
        SproutedTotal++;
        _events.Add(new HerbSprouted(Tick, herb.Id));
    }

    /// <summary>④ 吐纳：未饱和的株自钱包吸灵（想要 ≠ 拿到——天地按余额给）。</summary>
    private void Intake(long factorMicro)
    {
        var microPerTick = _rules.HerbIntakeStrands * factorMicro; // 缕 × 百万分比 = 百万分之一缕
        if (microPerTick <= 0) return;
        foreach (var herb in _herbs)
        {
            if (herb.IsSaturated(_rules.HerbStorageCap)) continue;
            var wanted = herb.AccumulateIntake(microPerTick);
            if (wanted <= 0) continue;
            var room = _rules.HerbStorageCap - herb.Stored.Strands;
            var amount = Math.Min(wanted, room);
            var got = DrawFromWallet(Qi.Of(amount), herb.Id.ToString());
            if (got.IsPositive) herb.Grow(got);
        }
    }

    // ================== 账本双入口（灵气转移仅此二门） ==================

    /// <summary>钱包 → 载体：按余额截断，返回实际转移量。</summary>
    private Qi DrawFromWallet(Qi amount, string who)
    {
        var actual = Qi.Min(amount, _wallet.Balance);
        if (actual.IsZero) return Qi.Zero;
        _wallet.Withdraw(actual);
        _ledger.RecordDraw(Tick, who, actual);
        return actual;
    }

    /// <summary>载体 → 钱包：归还（枯亡/后续的坐化、溃散）。</summary>
    private void DepositToWallet(Qi amount, string who)
    {
        if (amount.IsZero) return;
        _wallet.Receive(amount);
        _ledger.RecordDeposit(Tick, who, amount);
    }
}
