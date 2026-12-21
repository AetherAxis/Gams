using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Flora;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain;

/// <summary>
/// 一方天地（聚合根）——组合①创世钱包、②万物（灵药）与③修士，
/// <b>钱包恒等式的唯一执法者</b>：
///
/// <code>立账之盘 == 钱包余额 + Σ灵药蕴灵 + Σ修士灵气（后续阶梯：+已炼修为等持有项）</code>
///
/// 不变式在构造中成立，且只在 <see cref="EvolveOneTick"/> 的域方法内变更——
/// 灵气移动只有两种：钱包 ⇄ 载体（Draw/Deposit 双入口记账）与
/// 载体/修士之间的易主（只记流水不动钱包）。<b>修士不得直接引天地灵气</b>
/// （DESIGN.md 一·3 铁律）：钱包的出口只有灵药吐纳一条路。
/// 外部拿不到可变状态：钱包、灵药、修士的写入口全部 internal，
/// <see cref="Audit"/> 独立重算恒等式以自证清白。
///
/// 一息之账（次序即规格）：
///   ① 浓度定格——本息一切吐纳共用的长势系数，先于任何走账算定；
///   ② 灵药长岁与枯亡——寿尽者蕴灵整株归还（归还的灵气下一息才滋养长势）；
///   ③ 灵药生发——名额有空则新株入田（寿限此刻掷定，新株龄零）；
///   ④ 灵药吐纳——未饱和的株自钱包吸灵（钱包唯一的出口，走 Draw）；
///   ⑤ 修士长岁与坐化——寿尽者体内灵气全额归还钱包（不采最后一息的药）；
///   ⑥ 修士采集——灵药 → 修士易主（浅采留青，植株存续；贪婪则割到死）；
///   ⑦ 凡人觉醒——名额有空则新修士入册（觉醒不走账，灵气从药上来）。
/// </summary>
public sealed class Region
{
    private readonly Rulebook _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly List<SpiritHerb> _herbs = new();
    private readonly List<Cultivator> _cultivators = new();
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();

    private double _spawnTimer;
    private double _awakenTimer;
    private long _nextHerbSerial = 1;
    private long _nextMortalSerial = 1;

    public string Name => _rules.RegionName;
    public Qi Total => Qi.Of(_rules.TotalStrands);
    public long Tick { get; private set; }
    public Rulebook Rules => _rules;
    public IReadOnlyList<SpiritHerb> Herbs => _herbs;
    public IReadOnlyList<Cultivator> Cultivators => _cultivators;
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;

    // ---- 叙事统计（口径只有一个：这些数不入账，只数事） ----
    public long SproutedTotal { get; private set; }
    public long WitheredTotal { get; private set; }
    public long StrippedTotal { get; private set; }
    public long AwakenedTotal { get; private set; }
    public long PassedAwayTotal { get; private set; }
    public long HarvestedStrandsTotal { get; private set; }
    public long WitherReturnStrandsTotal { get; private set; }
    public long MortalReturnStrandsTotal { get; private set; }

    public Region(Rulebook rules, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        _wallet = new GenesisWallet(Qi.Of(rules.TotalStrands)); // 开局即全额（演化开局：田从零生发，人从零觉醒）
        _spawnTimer = rules.Flora.HerbSpawnEvery;               // 首株约一个生发节律后破土
        _awakenTimer = rules.Mortals.AwakenEvery;               // 首位修士约一个觉醒节律后入道
    }

    /// <summary>演化一息（账的次序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        var factorMicro = GrowthFactorMicro();
        AgeAndWither();
        Sprout();
        Intake(factorMicro);
        AgeAndPassAway();
        Harvest();
        Awaken();
    }

    /// <summary>取出并清空自上次取以来的领域事件（生发/枯亡/觉醒/坐化……）。</summary>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        if (_events.Count == 0) return Array.Empty<IDomainEvent>();
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }

    /// <summary>钱包恒等式核验（从实体状态独立重算，不走任何累计数）。</summary>
    public AuditResult Audit()
    {
        long herbHoldings = 0, maxStored = 0;
        var saturated = 0;
        foreach (var herb in _herbs)
        {
            herbHoldings += herb.Stored.Strands;
            if (herb.Stored.Strands > maxStored) maxStored = herb.Stored.Strands;
            if (herb.IsSaturated(_rules.Flora.HerbStorageCap)) saturated++;
        }

        long mortalHoldings = 0;
        foreach (var mortal in _cultivators)
            mortalHoldings += mortal.Qi.Strands;

        var herbsWithinCap = _herbs.Count <= _rules.Flora.HerbSlots
                             && maxStored <= _rules.Flora.HerbStorageCap;
        var mortalsWithinCap = _cultivators.Count <= _rules.Mortals.PopCap;
        var error = _rules.TotalStrands - _wallet.Balance.Strands - herbHoldings - mortalHoldings;
        return new AuditResult(Tick, Name, Total, _wallet.Balance,
            Qi.Of(herbHoldings), _herbs.Count, saturated, Qi.Of(maxStored),
            Qi.Of(mortalHoldings), _cultivators.Count,
            error, herbsWithinCap && mortalsWithinCap,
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

    /// <summary>② 灵药长岁与枯亡：寿尽者蕴灵整株归还钱包、销名腾位。</summary>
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
            WitherReturnStrandsTotal += returned.Strands;
            _events.Add(new HerbWithered(Tick, herb.Id, returned));
        }
    }

    /// <summary>③ 灵药生发：节律到点且名额有空，新株入田（寿限掷定）。</summary>
    private void Sprout()
    {
        _spawnTimer -= 1.0;
        if (_spawnTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Flora.HerbSpawnJitter, 1.0 + _rules.Flora.HerbSpawnJitter);
        _spawnTimer = _rules.Flora.HerbSpawnEvery * jitter;
        if (_herbs.Count >= _rules.Flora.HerbSlots) return; // 田满则候（等枯亡腾位）
        var lifespan = _rng.NextLong(_rules.Flora.HerbLifespanMin, _rules.Flora.HerbLifespanMax);
        var herb = new SpiritHerb(new HerbId(_nextHerbSerial++), lifespan);
        _herbs.Add(herb);
        SproutedTotal++;
        _events.Add(new HerbSprouted(Tick, herb.Id));
    }

    /// <summary>④ 灵药吐纳：未饱和的株自钱包吸灵（想要 ≠ 拿到——天地按余额给）。</summary>
    private void Intake(long factorMicro)
    {
        var microPerTick = _rules.Flora.HerbIntakeStrands * factorMicro; // 缕 × 百万分比 = 百万分之一缕
        if (microPerTick <= 0) return;
        foreach (var herb in _herbs)
        {
            if (herb.IsSaturated(_rules.Flora.HerbStorageCap)) continue;
            var wanted = herb.AccumulateIntake(microPerTick);
            if (wanted <= 0) continue;
            var room = _rules.Flora.HerbStorageCap - herb.Stored.Strands;
            var amount = Math.Min(wanted, room);
            var got = DrawFromWallet(Qi.Of(amount), herb.Id.ToString());
            if (got.IsPositive) herb.Grow(got);
        }
    }

    /// <summary>⑤ 修士长岁与坐化：寿尽者体内灵气全额归还钱包、销名腾位。</summary>
    private void AgeAndPassAway()
    {
        for (var i = _cultivators.Count - 1; i >= 0; i--)
        {
            var mortal = _cultivators[i];
            mortal.AgeOneTick();
            if (!mortal.HasLivedOut()) continue;
            var returned = mortal.TakeAll();
            DepositToWallet(returned, mortal.LedgerName);
            _cultivators.RemoveAt(i);
            PassedAwayTotal++;
            MortalReturnStrandsTotal += returned.Strands;
            _events.Add(new CultivatorPassedAway(Tick, mortal.Id, mortal.LedgerName, returned));
        }
    }

    /// <summary>
    /// ⑥ 修士采集：灵药 → 修士易主（择肥而采）。浅采留青（下手线之下不动，
    /// 植株存续——产能前提，不是道德装饰）；贪婪则整株拿走、薅死销名。
    /// 供给不足则少吃（饥饿不致死——阶段二的凡人身板结实）。
    /// </summary>
    private void Harvest()
    {
        if (_cultivators.Count == 0 || _herbs.Count == 0) return;

        // 择肥而采：本息统一排序（采完一批株况已变，次序不重排——账的次序）
        var sorted = _herbs.OrderByDescending(h => h.Stored.Strands).ToArray();

        foreach (var mortal in _cultivators)
        {
            var want = mortal.AccumulateHarvestWant(_rules.Mortals.HarvestBaseStrands * mortal.Root.MultMicro);
            if (want <= 0) continue;
            var got = 0L;
            foreach (var herb in sorted)
            {
                if (want <= 0) break;
                var avail = _rules.Mortals.GreedyHarvest
                    ? herb.Stored.Strands
                    : herb.Stored.Strands - _rules.Mortals.ShallowLeaveStrands;
                if (avail <= 0) continue;
                var take = Math.Min(want, avail);
                herb.Withdraw(Qi.Of(take));
                got += take;
                want -= take;
            }
            if (got <= 0) continue;
            mortal.Receive(Qi.Of(got));
            HarvestedStrandsTotal += got;
            _ledger.RecordTransfer(Tick, "灵田", mortal.LedgerName, Qi.Of(got));
        }

        // 贪婪口径的账后清尸：被割到死的植株销名（蕴灵已整株易主，无归还）
        if (_rules.Mortals.GreedyHarvest)
        {
            for (var i = _herbs.Count - 1; i >= 0; i--)
            {
                if (!_herbs[i].Stored.IsZero) continue;
                var herb = _herbs[i];
                _herbs.RemoveAt(i);
                StrippedTotal++;
                _events.Add(new HerbStripped(Tick, herb.Id));
            }
        }
    }

    /// <summary>⑦ 凡人觉醒：节律到点，人满不收、保底必醒、常态掷骰（灵根与寿元掷定）。</summary>
    private void Awaken()
    {
        _awakenTimer -= 1.0;
        if (_awakenTimer > 0) return;
        _awakenTimer = _rules.Mortals.AwakenEvery;
        if (_cultivators.Count >= _rules.Mortals.PopCap) return; // 人满则候（坐化腾位）
        if (_cultivators.Count >= _rules.Mortals.PopFloor
            && _rng.NextDouble() >= _rules.Mortals.AwakenChance)
            return; // 常态机缘：约半数落空
        var root = RollRoot();
        var lifespan = _rng.NextLong(_rules.Mortals.MortalLifespanMin, _rules.Mortals.MortalLifespanMax);
        var serial = _nextMortalSerial++;
        var ledgerName = LedgerNameFor(serial);
        var mortal = new Cultivator(new CultivatorId(serial), ledgerName, root, lifespan);
        _cultivators.Add(mortal);
        AwakenedTotal++;
        _events.Add(new CultivatorAwakened(Tick, mortal.Id, ledgerName, root));
    }

    /// <summary>灵根掷骰（按权重——资质是命，不是选择）。</summary>
    private SpiritRoot RollRoot()
    {
        var roots = _rules.Mortals.Roots;
        var total = 0;
        foreach (var r in roots) total += r.Weight;
        var roll = _rng.NextDouble() * total;
        foreach (var r in roots)
        {
            roll -= r.Weight;
            if (roll < 0) return r;
        }
        return roots[^1];
    }

    /// <summary>名册落款：重名按代次加注（李青山·2）——账本另有编号，名册认人。</summary>
    private string LedgerNameFor(long serial)
    {
        var names = _rules.Mortals.AwakenerNames;
        if (names.Count == 0) return $"修士{serial}";
        var baseName = names[(int)((serial - 1) % names.Count)];
        var generation = (serial - 1) / names.Count + 1;
        return generation == 1 ? baseName : $"{baseName}·{generation}";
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

    /// <summary>载体/修士 → 钱包：归还（灵药枯亡、修士坐化——灵气回家）。</summary>
    private void DepositToWallet(Qi amount, string who)
    {
        if (amount.IsZero) return;
        _wallet.Receive(amount);
        _ledger.RecordDeposit(Tick, who, amount);
    }
}
