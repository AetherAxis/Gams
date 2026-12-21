using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Flora;
using QiCycle.Domain.Commerce;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Stones;
using QiCycle.Domain.Wallet;
using HarvestPolicy = QiCycle.Domain.Rules.HarvestPolicy;

namespace QiCycle.Domain;

/// <summary>
/// 一方天地（聚合根）——组合①创世钱包、②万物（灵药·妖兽·灵石矿）与③修士（村民·游方修士），
/// <b>两条恒等式的唯一执法者</b>：
///
/// <code>钱包恒等式：立账之盘 == 钱包余额 + Σ灵药蕴灵 + Σ妖兽蕴灵 + 矿藏封灵
///                                + Σ修士持有（灵气 + 修为 + 持石封灵）</code>
/// <code>灵石枚数账：凝 − 炼 == 矿藏 + 修士持石（灵石不灭，唯炼化可销）</code>
///
/// 灵气移动只有四种：钱包 ⇄ 载体/修士（Draw/Deposit：吐纳、凝石、枯亡、坐化、溃散）、
/// 载体 → 修士的易主（采药、猎妖、挖石）、修士账户内的炼化（突破）与碎石（持石 → 灵气，
/// 持有总数不动——只有枚数账在动）。<b>修士不得直接引天地灵气</b>（铁律）：
/// 钱包的出口只有万物吐纳与矿脉凝灵。
/// 游方修士是玩家代理（压力位）：猎妖挑最弱的一头（整头易主）、挥镐挖矿、饥馑时碎石，
/// 皆按需行事（攀登时才动手）；寿尽坐化归还修为、转世重掷灵根、灵石随身传承。
///
/// 一息之账（次序即规格）：
///   ① 浓度定格——本息一切吐纳共用的长势系数，先于任何走账算定；
///   ② 灵药长岁与枯亡——寿尽者蕴灵整株归还（妖兽不死，无此忧）；
///   ③ 载体生发——灵药与妖兽各按名额节律入田入林；
///   ④ 载体吐纳——灵药与妖兽自钱包吸灵（想吸就吸，吸满冻结）；
///   ⑤ 矿脉凝石——钱包封灵入矿（矿容、市面软目标、余额三钳，不足一枚不凝）；
///   ⑥ 修士长岁与坐化——寿尽者全额归还；游方修士坐化即转世（灵根重掷、灵石传承）；
///   ⑦ 修士采集——灵田 → 修士易主（游方先采——他是第一个觉醒的凡人；按需割）；
///   ⑧ 修士突破——节律一掷：成功炼入修为（村民/游方各按其寿元表晋升），失败四成溃散；
///   ⑨ 游方猎妖——最弱的一头整头易主（攀登时才猎——不为猎而猎）；
///   ⑩ 游方挖矿——冷却一挥镐至多五枚（饥馑时才动手——矿是储备）；
///   ⑪ 游方碎石——捏碎灵石引出封灵（底牌：采药不足才烧）；
///   ⑫ 凡人觉醒——名额有空则新修士入册。
/// </summary>
public sealed class Region
{
    private readonly Rulebook _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly List<SpiritHerb> _herbs = new();
    private readonly List<SpiritBeast> _beasts = new();
    private readonly List<Cultivator> _cultivators = new();
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly RealmLadder _ladder;
    private readonly StoneMine _mine;
    private readonly Market _market = new();

    /// <summary>游方修士（玩家代理——天地间第一个觉醒的凡人，转世不灭）。</summary>
    private readonly Cultivator? _wanderer;

    private double _spawnTimer;
    private double _beastSpawnTimer;
    private double _mineTimer;
    private double _huntTimer;
    private double _digTimer;
    private double _haulTimer;
    private double _tradeTimer;
    private double _awakenTimer;
    private long _nextHerbSerial = 1;
    private long _nextBeastSerial = 1;
    private long _nextMortalSerial = 1;

    public string Name => _rules.RegionName;
    public Qi Total => Qi.Of(_rules.TotalStrands);
    public long Tick { get; private set; }
    public Rulebook Rules => _rules;
    public IReadOnlyList<SpiritHerb> Herbs => _herbs;
    public IReadOnlyList<SpiritBeast> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _cultivators;
    public Cultivator? Wanderer => _wanderer;
    public StoneMine Mine => _mine;
    public Market Market => _market;
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public RealmLadder Ladder => _ladder;

    // ---- 叙事统计（口径只有一个：这些数不入账，只数事） ----
    public long SproutedTotal { get; private set; }
    public long WitheredTotal { get; private set; }
    public long StrippedTotal { get; private set; }
    public long BeastSpawnedTotal { get; private set; }
    public long BeastIntakeStrandsTotal { get; private set; }
    public long HuntedBeastsTotal { get; private set; }
    public long HuntedStrandsTotal { get; private set; }
    public long MintedStonesTotal { get; private set; }
    public long CrushedStonesTotal { get; private set; }
    public long DugStonesTotal { get; private set; }
    public long WandererRebirthsTotal { get; private set; }
    public long HauledStonesTotal { get; private set; }
    public long SoldPlantsTotal { get; private set; }
    public long SoldStrandsTotal { get; private set; }
    public long StonesPaidTotal { get; private set; }
    public long ReliefStrandsTotal { get; private set; }
    public long ReliefsTotal { get; private set; }
    public long AwakenedTotal { get; private set; }
    public long PassedAwayTotal { get; private set; }
    public long BreakthroughsTotal { get; private set; }
    public long BreakthroughFailuresTotal { get; private set; }
    public long CappedTotal { get; private set; }
    public long HarvestedStrandsTotal { get; private set; }
    public long WitherReturnStrandsTotal { get; private set; }
    public long MortalReturnStrandsTotal { get; private set; }
    public long RefinedStrandsTotal { get; private set; }
    public long DissipatedStrandsTotal { get; private set; }

    public Region(Rulebook rules, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        _wallet = new GenesisWallet(Qi.Of(rules.TotalStrands)); // 开局即全额（演化开局：田林从零生发，人从零觉醒）
        _spawnTimer = rules.Flora.HerbSpawnEvery;               // 首株约一个生发节律后破土
        _beastSpawnTimer = rules.Beasts.BeastSpawnEvery;
        _mineTimer = rules.Stones.MineInterval;
        _huntTimer = rules.Wanderer.HuntEvery;
        _digTimer = rules.Stones.DigCooldown;
        _haulTimer = rules.Market.HaulEvery;                    // 商队首趟约一个运石节律后上路
        _tradeTimer = rules.Market.TradeEvery;                  // 开张后游方修士头一趟赶集
        _awakenTimer = rules.Mortals.AwakenEvery;               // 首位修士约一个觉醒节律后入道
        _ladder = new RealmLadder(rules.Mortals.Realms);

        // 天地初开：矿中已有露头的天然灵石（钱包→矿藏，走账——黑账必被恒等式当场抓住）。
        // 夹断守则：不足全额则不播——播一半的钱不能凭空蒸发（贫瘠小盘的潜伏账洞）。
        _mine = new StoneMine(0);
        if (rules.Stones.MineCap > 0 && rules.Stones.MineSeed > 0)
        {
            var seedQi = Qi.Of(rules.Stones.SealedQi * rules.Stones.MineSeed);
            if (_wallet.Balance.Strands >= seedQi.Strands)
            {
                DrawFromWallet(seedQi, "灵石矿");
                for (var i = 0; i < rules.Stones.MineSeed; i++) _mine.CondenseOne();
                MintedStonesTotal += rules.Stones.MineSeed;
            }
        }

        // 游方修士：天地间第一个觉醒的凡人（灵根掷定，转世重掷）
        if (rules.Wanderer.Present)
        {
            var root = RollRoot();
            _wanderer = new Cultivator(new CultivatorId(0), "游方修士", root,
                rules.Wanderer.LifespansInTicks[0]);
        }
    }

    /// <summary>演化一息（账的次序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        var factorMicro = GrowthFactorMicro();
        AgeAndWither();
        Sprout();
        SpawnBeasts();
        Intake(factorMicro);
        BeastsIntake(factorMicro);
        CondenseStones();
        HaulStones();
        AgeAndPassAway();
        WandererLifecycle();
        Harvest();
        Breakthrough();
        WandererHunt();
        WandererDig();
        WandererCrush();
        WandererSell();
        Awaken();
    }

    /// <summary>取出并清空自上次取以来的领域事件（生发/枯亡/觉醒/坐化/突破/猎妖/碎石……）。</summary>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        if (_events.Count == 0) return Array.Empty<IDomainEvent>();
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }

    /// <summary>钱包恒等式核验（从实体状态独立重算，不走任何累计数）。
    /// 含灵石枚数账：凝 − 炼 == 矿藏 + 修士持石。</summary>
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

        long beastHoldings = 0;
        foreach (var beast in _beasts)
            beastHoldings += beast.Stored.Strands;

        long mortalQi = 0, mortalInvested = 0, mortalStones = 0;
        foreach (var mortal in _cultivators)
        {
            mortalQi += mortal.Qi.Strands;
            mortalInvested += mortal.Invested.Strands;
            mortalStones += mortal.Stones;
        }
        if (_wanderer != null)
        {
            mortalQi += _wanderer.Qi.Strands;
            mortalInvested += _wanderer.Invested.Strands;
            mortalStones += _wanderer.Stones;
        }

        var sealedQi = _rules.Stones.SealedQi;
        var mineQi = (long)_mine.Count * sealedQi;
        var mortalStoneQi = mortalStones * sealedQi;
        var marketQi = _market.Granary.Strands + (long)_market.StoneStock * sealedQi;

        var herbsWithinCap = _herbs.Count <= _rules.Flora.HerbSlots
                             && maxStored <= _rules.Flora.HerbStorageCap;
        var beastsWithinCap = _beasts.Count <= _rules.Beasts.BeastSlots;
        var mortalsWithinCap = _cultivators.Count <= _rules.Mortals.PopCap;
        var mineWithinCap = _mine.Count <= _rules.Stones.MineCap;
        var error = _rules.TotalStrands - _wallet.Balance.Strands
                    - herbHoldings - beastHoldings - mineQi
                    - mortalQi - mortalInvested - mortalStoneQi - marketQi;
        // 枚数账：灵石不灭，唯炼化可销（凝 − 炼 == 矿 + 持石 + 坊市库存——皆已计入恒等式）
        var stoneCountError = MintedStonesTotal - CrushedStonesTotal - _mine.Count - mortalStones - _market.StoneStock;
        return new AuditResult(Tick, Name, Total, _wallet.Balance,
            Qi.Of(herbHoldings), _herbs.Count, saturated, Qi.Of(maxStored),
            Qi.Of(beastHoldings), _beasts.Count,
            _mine.Count, (int)mortalStones,
            _market.StoneStock, _market.Granary,
            Qi.Of(mortalQi + mortalInvested + mortalStoneQi), Qi.Of(mortalInvested), _cultivators.Count,
            error, stoneCountError,
            herbsWithinCap && beastsWithinCap && mortalsWithinCap && mineWithinCap,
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

    /// <summary>③ 妖兽出没：节律到点且名额有空，新兽入林（不死之身）。</summary>
    private void SpawnBeasts()
    {
        if (_rules.Beasts.BeastSlots <= 0) return; // 无妖兽之林（阶梯一~三：随机流不动）
        _beastSpawnTimer -= 1.0;
        if (_beastSpawnTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Beasts.BeastSpawnJitter, 1.0 + _rules.Beasts.BeastSpawnJitter);
        _beastSpawnTimer = _rules.Beasts.BeastSpawnEvery * jitter;
        if (_beasts.Count >= _rules.Beasts.BeastSlots) return; // 林满则候（妖兽不死，唯猎杀腾位）
        var beast = new SpiritBeast(new BeastId(_nextBeastSerial++));
        _beasts.Add(beast);
        BeastSpawnedTotal++;
        _events.Add(new BeastSpawned(Tick, beast.Id));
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

    /// <summary>④ 妖兽吐纳：未冻结的兽自钱包吸灵（吸满即冻成死期存款，唯猎杀可开）。</summary>
    private void BeastsIntake(long factorMicro)
    {
        if (_beasts.Count == 0) return;
        var microPerTick = _rules.Beasts.BeastIntakeStrands * factorMicro;
        if (microPerTick <= 0) return;
        foreach (var beast in _beasts)
        {
            if (beast.IsSaturated(_rules.Beasts.BeastStorageCap)) continue;
            var wanted = beast.AccumulateIntake(microPerTick);
            if (wanted <= 0) continue;
            var room = _rules.Beasts.BeastStorageCap - beast.Stored.Strands;
            var amount = Math.Min(wanted, room);
            var got = DrawFromWallet(Qi.Of(amount), beast.Id.ToString());
            if (got.IsPositive)
            {
                beast.Grow(got);
                BeastIntakeStrandsTotal += got.Strands;
            }
        }
    }

    /// <summary>⑤ 矿脉凝石：钱包封灵入矿（矿容、市面软目标、余额三钳；
    /// 夹断守则——不足一枚不凝，凝半枚的钱不能凭空蒸发）。</summary>
    private void CondenseStones()
    {
        if (_rules.Stones.MineCap <= 0) return; // 无矿之局（随机流不动）
        _mineTimer -= 1.0;
        if (_mineTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Stones.MineJitter, 1.0 + _rules.Stones.MineJitter);
        _mineTimer = _rules.Stones.MineInterval * jitter;

        var circulating = _mine.Count + TotalMortalStones() + _market.StoneStock;
        if (_mine.Count >= _rules.Stones.MineCap
            || circulating >= _rules.Stones.CirculatingSoftTarget
            || _wallet.Balance.Strands < _rules.Stones.SealedQi)
            return;

        var got = DrawFromWallet(Qi.Of(_rules.Stones.SealedQi), "灵石矿");
        if (got.IsZero) return; // 双保险（余额钳已在上方）
        _mine.CondenseOne();
        MintedStonesTotal++;
    }

    /// <summary>在册修士持石总数（枚）——市面灵石数的一翼（矿与坊市是另外两翼）。</summary>
    private int TotalMortalStones()
    {
        var stones = 0;
        foreach (var mortal in _cultivators) stones += mortal.Stones;
        if (_wanderer != null) stones += _wanderer.Stones;
        return stones;
    }

    /// <summary>⑥ 商队运石：矿藏 → 坊市库存（演化开张——村中修士渐多，集市自然成形；
    /// 库存低于软线才来抢运，乡下的钱是商队一枚枚背上来的）。</summary>
    private void HaulStones()
    {
        if (!_rules.Market.Enabled) return; // 无市之局（随机流不动）
        if (!_market.IsOpen)
        {
            if (_cultivators.Count >= _rules.Market.OpenThreshold)
            {
                _market.Open();
                _events.Add(new MarketOpened(Tick));
            }
            return;
        }
        _haulTimer -= 1.0;
        if (_haulTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Market.HaulJitter, 1.0 + _rules.Market.HaulJitter);
        _haulTimer = _rules.Market.HaulEvery * jitter;
        if (_market.StoneStock >= _rules.Market.StockSoftLine || _mine.Count <= 0) return;

        var got = _mine.Take(1);
        if (got <= 0) return;
        _market.ReceiveStones(got);
        HauledStonesTotal += got;
        _ledger.RecordTransfer(Tick, "灵石矿", "坊市", Qi.Of(got * _rules.Stones.SealedQi));
        _events.Add(new StonesHauled(Tick, got));
    }

    /// <summary>⑥ 修士长岁与坐化：寿尽者随身灵气＋修为全额归还钱包、销名腾位。</summary>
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

    /// <summary>⑥ 游方修士长岁与转世：寿尽坐化（灵气修为归还天地），转世重修
    /// （境界归零、灵根重掷、灵石随身传承——DESIGN.md 2.7 遗产存续）。</summary>
    private void WandererLifecycle()
    {
        if (_wanderer == null) return;
        _wanderer.AgeOneTick();
        if (!_wanderer.HasLivedOut()) return;

        var returned = _wanderer.TakeAll();
        DepositToWallet(returned, _wanderer.LedgerName);
        MortalReturnStrandsTotal += returned.Strands; // 坐化归还的同一科目（游方亦修士）
        var inherited = _wanderer.Stones;
        var newRoot = RollRoot();
        _wanderer.Rebirth(newRoot, _rules.Wanderer.LifespansInTicks[0]);
        WandererRebirthsTotal++;
        _events.Add(new WandererReborn(Tick, returned,
            Qi.Of(inherited * _rules.Stones.SealedQi), newRoot));
    }

    /// <summary>
    /// ⑦ 修士采集：灵田 → 修士易主（游方修士先采——他是第一个觉醒的凡人；择肥而采）。
    /// 按需割：采集意愿以「本层需求 − 随身灵气」为顶，攒够即停手等突破，封顶者不采。
    /// 浅采留青（下手线之下不动，植株存续）；贪婪则整株拿走、薅死销名。
    /// </summary>
    private void Harvest()
    {
        if (_cultivators.Count == 0 && _wanderer == null) return;
        if (_herbs.Count == 0) return;

        // 择肥而采：本息统一排序（采完一批株况已变，次序不重排——账的次序）
        var sorted = _herbs.OrderByDescending(h => h.Stored.Strands).ToArray();

        if (_wanderer != null) HarvestOne(sorted, _wanderer);
        foreach (var mortal in _cultivators)
            HarvestOne(sorted, mortal);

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

    /// <summary>单个修士的一采（按需/无界、浅采/贪婪由规则册定；
    /// 田荒（一缕未采到）且饥饿时，坊市放赈济粮——你卖的药在荒年养活全村）。</summary>
    private void HarvestOne(SpiritHerb[] sorted, Cultivator mortal)
    {
        var wantMicro = HarvestWantMicro(mortal);
        var want = mortal.AccumulateHarvestWant(wantMicro);
        if (want <= 0) return;

        long need = 0;
        if (_rules.Mortals.HarvestPolicy == HarvestPolicy.ByNeed)
        {
            if (mortal.IsCapped) return; // 封顶：无层可破，不采
            need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
            var room = need - mortal.Qi.Strands;
            if (room <= 0) return; // 攒够本层需求：停手等突破
            want = Math.Min(want, room);
        }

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
        if (got > 0)
        {
            mortal.Receive(Qi.Of(got));
            HarvestedStrandsTotal += got;
            _ledger.RecordTransfer(Tick, "灵田", mortal.LedgerName, Qi.Of(got));
            return;
        }

        // 田荒赈济：一缕未采到且饥饿（坊市开张、粮仓有粮）——单次至多 ReliefCap 缕
        if (need <= 0 || mortal.Qi.Strands >= need || !_market.IsOpen || !_market.Granary.IsPositive)
            return;
        var wantRelief = Math.Min(_rules.Market.ReliefCapStrands, need - mortal.Qi.Strands);
        var relief = _market.GiveRelief(wantRelief);
        if (relief.IsZero) return;
        mortal.Receive(relief);
        ReliefStrandsTotal += relief.Strands;
        ReliefsTotal++;
        _ledger.RecordTransfer(Tick, "坊市粮仓", mortal.LedgerName, relief);
        _events.Add(new GranaryRelief(Tick, mortal.LedgerName, relief));
    }

    /// <summary>采集意愿速率（百万分缕/息）：空天梯用基数×灵根；有天梯用境界采速×功法×灵根。</summary>
    private long HarvestWantMicro(Cultivator mortal)
    {
        if (_ladder.Count == 0)
            return _rules.Mortals.HarvestBaseStrands * mortal.Root.MultMicro; // 阶梯二口径（随机流不变）
        var cfg = _ladder.Realms[mortal.RealmIndex];
        return (long)Math.Round(cfg.HarvestRateStrands * cfg.GongfaMult * mortal.Root.Mult * 1_000_000.0);
    }

    /// <summary>
    /// ⑧ 修士突破：节律一掷（12~24 息一掷，攒够本层需求才尝试）。
    /// 成数 = 境界表 × 系数。成功：需求炼入修为、层进一；
    /// 层满则大境界之机——天梯未尽则晋升（村民寿元抬至 60 岁＋加成；游方修士抬至玩家寿元表），
    /// 天梯已尽则封顶钉层。失败：四成需求溃散归还钱包（封顶于随身灵气）。
    /// </summary>
    private void Breakthrough()
    {
        if (_ladder.Count == 0) return; // 无境界之局：无突破可谈
        foreach (var mortal in _cultivators)
            AttemptBreakthrough(mortal, nextRealm => 720 + _ladder.Realms[nextRealm].BonusLifeYears * 12);
        if (_wanderer != null)
            AttemptBreakthrough(_wanderer, nextRealm => _rules.Wanderer.LifespansInTicks[nextRealm]);
    }

    private void AttemptBreakthrough(Cultivator mortal, Func<int, long> nextRealmLifespanFloor)
    {
        if (mortal.IsCapped) return;
        mortal.BreakTimer -= 1.0;
        if (mortal.BreakTimer > 0) return;
        mortal.BreakTimer = _rng.NextRange(
            _rules.Mortals.BreakEvery - _rules.Mortals.BreakJitter,
            _rules.Mortals.BreakEvery + _rules.Mortals.BreakJitter);

        var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
        if (mortal.Qi.Strands < need) return; // 灵气攒满只是入场券

        var chance = _ladder.Realms[mortal.RealmIndex].BreakChance * _rules.Mortals.BreakChanceMult;
        if (_rng.NextDouble() < chance)
        {
            mortal.Refine(Qi.Of(need));
            mortal.AdvanceLayer();
            BreakthroughsTotal++;
            RefinedStrandsTotal += need;
            _ledger.RecordRefine(Tick, mortal.LedgerName, Qi.Of(need));

            if (mortal.Layer >= _ladder.LayerCount(mortal.RealmIndex))
            {
                if (_ladder.IsCap(mortal.RealmIndex))
                {
                    mortal.MarkCapped(_ladder.LayerCount(mortal.RealmIndex) - 1);
                    CappedTotal++;
                    _events.Add(new CultivatorCapped(Tick, mortal.Id, mortal.LedgerName,
                        _ladder.Describe(mortal.RealmIndex, mortal.Layer)));
                }
                else
                {
                    // 境界延寿：大境界一成，命数随之而宽（不延则上层境界算术上终生不可达）
                    mortal.AdvanceRealm(nextRealmLifespanFloor(mortal.RealmIndex + 1));
                }
            }
            _events.Add(new BreakthroughSucceeded(Tick, mortal.Id, mortal.LedgerName,
                mortal.RealmIndex, mortal.Layer, _ladder.Describe(mortal.RealmIndex, mortal.Layer),
                Qi.Of(need)));
        }
        else
        {
            var lost = Math.Min((long)Math.Round(need * 0.4), mortal.Qi.Strands); // 溃散四成（按需求计）
            if (lost <= 0) return;
            mortal.Dissipate(Qi.Of(lost));
            DissipateToWallet(Qi.Of(lost), mortal.LedgerName);
            BreakthroughFailuresTotal++;
            DissipatedStrandsTotal += lost;
            _events.Add(new BreakthroughFailed(Tick, mortal.Id, mortal.LedgerName, Qi.Of(lost)));
        }
    }

    /// <summary>⑨ 游方猎妖：节律一掷，挑最弱的一头整头易主（攀登时才猎——不为猎而猎）。</summary>
    private void WandererHunt()
    {
        if (_wanderer == null || _beasts.Count == 0 || _ladder.Count == 0) return;
        if (_wanderer.IsCapped || _wanderer.Qi.Strands >= _ladder.NeedOf(_wanderer.RealmIndex, _wanderer.Layer))
            return; // 攒够了不猎；封顶不猎

        _huntTimer -= 1.0;
        if (_huntTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Wanderer.HuntJitter, 1.0 + _rules.Wanderer.HuntJitter);
        _huntTimer = _rules.Wanderer.HuntEvery * jitter;

        // 挑最弱的一头下手（整头精气转移，妖兽销名——与割药同一笔：载体→修士）
        SpiritBeast? weakest = null;
        foreach (var beast in _beasts)
            if (weakest is null || beast.Stored.Strands < weakest.Stored.Strands)
                weakest = beast;
        if (weakest == null || weakest.Stored.IsZero) return;

        var qi = weakest.TakeAll();
        _beasts.Remove(weakest);
        _wanderer.Receive(qi);
        HuntedBeastsTotal++;
        HuntedStrandsTotal += qi.Strands;
        _ledger.RecordTransfer(Tick, weakest.Id.ToString(), _wanderer.LedgerName, qi);
        _events.Add(new BeastHunted(Tick, weakest.Id, _wanderer.LedgerName, qi));
    }

    /// <summary>⑩ 游方挖矿：冷却一挥镐至多五枚（饥馑时才动手——按需求封顶，矿是储备）。</summary>
    private void WandererDig()
    {
        if (_wanderer == null || _rules.Stones.MineCap <= 0 || _ladder.Count == 0) return;
        if (_wanderer.IsCapped || _wanderer.Qi.Strands >= _ladder.NeedOf(_wanderer.RealmIndex, _wanderer.Layer))
            return; // 不饿不挖

        _digTimer -= 1.0;
        if (_digTimer > 0) return;
        _digTimer = _rules.Stones.DigCooldown;

        var need = _ladder.NeedOf(_wanderer.RealmIndex, _wanderer.Layer);
        var room = need - _wanderer.Qi.Strands;
        var wanted = (int)Math.Min(_rules.Stones.DigBatch, (room + _rules.Stones.SealedQi - 1) / _rules.Stones.SealedQi);
        var dug = _mine.Take(wanted);
        if (dug <= 0) return;

        _wanderer.ReceiveStones(dug);
        DugStonesTotal += dug;
        _ledger.RecordTransfer(Tick, "灵石矿", _wanderer.LedgerName, Qi.Of(dug * _rules.Stones.SealedQi));
        _events.Add(new StonesDug(Tick, _wanderer.LedgerName, dug));
    }

    /// <summary>⑪ 游方碎石：捏碎灵石引出封灵（底牌——采药与猎妖仍不足，才烧石头）。</summary>
    private void WandererCrush()
    {
        if (_wanderer == null || _wanderer.Stones <= 0 || _ladder.Count == 0) return;
        if (_wanderer.IsCapped) return;

        var need = _ladder.NeedOf(_wanderer.RealmIndex, _wanderer.Layer);
        var room = need - _wanderer.Qi.Strands;
        if (room <= 0) return; // 不饿不烧

        var sealedQi = _rules.Stones.SealedQi;
        var crush = (int)Math.Min(_wanderer.Stones, (room + sealedQi - 1) / sealedQi);
        if (crush <= 0) return;

        _wanderer.CrushStones(crush, Qi.Of(sealedQi));
        CrushedStonesTotal += crush;
        _ledger.RecordCrush(Tick, _wanderer.LedgerName, Qi.Of(crush * sealedQi));
        _events.Add(new StonesCrushed(Tick, _wanderer.LedgerName, crush, Qi.Of(crush * sealedQi)));
    }

    /// <summary>⑬ 游方售药：盈余（攒够本层需求、候破之际）才赶集——整株售予至多 5 株最肥的药，
    /// 平价兑石（蕴灵 ÷ 封灵，无滑点往返无损——DESIGN.md 2.7）；药入粮仓（荒年放粮），
    /// 灵石由坊市库存支付（告罄则<b>整笔拒收</b>）。钱与药各走各的账。</summary>
    private void WandererSell()
    {
        if (_wanderer == null || !_market.IsOpen || _ladder.Count == 0) return;
        if (_wanderer.IsCapped || _wanderer.Qi.Strands < _ladder.NeedOf(_wanderer.RealmIndex, _wanderer.Layer))
            return; // 饥饿不卖——采药优先；封顶不卖

        _tradeTimer -= 1.0;
        if (_tradeTimer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Market.TradeJitter, 1.0 + _rules.Market.TradeJitter);
        _tradeTimer = _rules.Market.TradeEvery * jitter;

        if (_herbs.Count == 0) return;
        var batch = (int)_rng.NextLong(1, _rules.Market.SellBatchMax);
        var sealedQi = _rules.Stones.SealedQi;

        // 整株售予最肥的 batch 株（盈余之际，田里的熟药正是货）
        var order = _herbs.OrderByDescending(h => h.Stored.Strands).ToList();
        var plants = 0;
        long totalQi = 0;
        var take = new List<SpiritHerb>();
        foreach (var herb in order)
        {
            if (plants >= batch) break;
            if (herb.Stored.Strands < sealedQi) continue; // 不足一石成色，不收
            take.Add(herb);
            totalQi += herb.Stored.Strands;
            plants++;
        }
        if (plants <= 0) return;

        var stones = totalQi / sealedQi; // 平价：无滑点、往返无损
        if (stones < 1) return;
        if (_market.StoneStock < stones) return; // 库存告罄：整笔拒收（不折零头）

        foreach (var herb in take)
        {
            _herbs.Remove(herb);
            herb.TakeAll(); // 蕴灵全额易主（连根——玩家卖药是整株的）
        }
        _market.ReceiveGranary(Qi.Of(totalQi));   // 药入粮仓（荒年放赈济粮）
        _market.PayStones((int)stones);           // 坊市库存支付
        _wanderer.ReceiveStones((int)stones);     // 灵石是实物：钱到了人身上

        SoldPlantsTotal += plants;
        SoldStrandsTotal += totalQi;
        StonesPaidTotal += stones;
        _ledger.RecordTransfer(Tick, "灵田", "坊市粮仓", Qi.Of(totalQi));
        _ledger.RecordTransfer(Tick, "坊市", _wanderer.LedgerName, Qi.Of(stones * sealedQi));
        _events.Add(new HerbsSold(Tick, _wanderer.LedgerName, plants, Qi.Of(totalQi), (int)stones));
    }

    /// <summary>⑭ 凡人觉醒：节律到点，人满不收、保底必醒、常态掷骰（灵根与寿元掷定）。</summary>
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
        if (_ladder.Count > 0)
            mortal.BreakTimer = _rng.NextRange(
                _rules.Mortals.BreakEvery - _rules.Mortals.BreakJitter,
                _rules.Mortals.BreakEvery + _rules.Mortals.BreakJitter);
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

    /// <summary>钱包 → 载体/修士：按余额截断，返回实际转移量。</summary>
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

    /// <summary>修士 → 钱包：突破失败溃散四成（归还族——科目「溃散」单列）。</summary>
    private void DissipateToWallet(Qi amount, string who)
    {
        if (amount.IsZero) return;
        _wallet.Receive(amount);
        _ledger.RecordDissipate(Tick, who, amount);
    }
}
