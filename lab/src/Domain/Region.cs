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
/// 阶梯六加跨区项：灵气不出本区——跨区唯人、货可携（区划是人类规则，账本只认各区各自立账）。
/// 恒等式两侧各加跨区入/出项（盘 + 入 == 钱包 + 持有 + 出；枚数账同构），
/// 单区之局（阶梯一~五·五）入出皆零，即原式。跨区入口一律 internal——唯 World 聚合根可唤。
///
/// 灵气移动只有四种：钱包 ⇄ 载体/修士（Draw/Deposit：吐纳、凝石、枯亡、坐化、溃散）、
/// 载体 → 修士的易主（采药、猎妖、挖石）、修士账户内的炼化（突破）与碎石（持石 → 灵气，
/// 持有总数不动——只有枚数账在动）。<b>修士不得直接引天地灵气</b>（铁律）：
/// 钱包的出口只有万物吐纳与矿脉凝灵。
/// 游方修士是玩家代理（压力位）：猎妖挑最弱的一头（整头易主）、挥镐挖矿、饥馑时碎石，
/// 皆按需行事（攀登时才动手）；寿尽坐化归还修为、转世重掷灵根、灵石随身传承。
/// 战争（阶梯五·五）是回流的<b>强制泵</b>：林压淤满则兽潮下山、饥馑淤积则修士内战，
/// 败者阵亡，精气全额尸解归还钱包（科目「阵亡」——没有战利品，胜者赢得的只是活着）。
///
/// 一息之账（次序即规格）：
///   ① 浓度定格——本息一切吐纳共用的长势系数，先于任何走账算定；
///   ② 灵药长岁与枯亡——寿尽者蕴灵整株归还（妖兽不死，无此忧）；
///   ③ 载体生发——灵药与妖兽各按名额节律入田入林；
///   ④ 载体吐纳——灵药与妖兽自钱包吸灵（想吸就吸，吸满冻结）；
///   ⑤ 矿脉凝石——钱包封灵入矿（矿容、市面软目标、余额三钳，不足一枚不凝）；
///   ⑥ 修士长岁与坐化——寿尽者全额归还；游方修士坐化即转世（灵根重掷、灵石传承）；
///   ⑦ 修士采集——灵田 → 修士易主（游方先采——他是第一个觉醒的凡人；按需割）；
///       v18 纯消费者层级（镇/市）：坊市放粮——粮仓即田（商路与保护费的灵药即口粮）；
///   ⑧ 修士突破——节律一掷：成功炼入修为（村民/游方各按其寿元表晋升），失败四成溃散；
///   ⑨ 游方猎妖——最弱的一头整头易主（攀登时才猎——不为猎而猎）；
///   ⑩ 游方挖矿——冷却一挥镐至多五枚（饥馑时才动手——矿是储备）；
///   ⑪ 游方碎石——捏碎灵石引出封灵（底牌：采药不足才烧）；
///   ⑫ 凡人觉醒——名额有空则新修士入册；
///   ⑬ 兽潮——林压淤满（饱和妖兽累计满阈值）群兽下山：一头对一人，力大者活，
///       败者阵亡全额归还（游方修士游历在外，不在此列）；
///   ⑭ 修士内战——荒田之下饥馑淤满，资源相争：力最弱者败亡，全额归还。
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

    /// <summary>游方修士（玩家代理——天地间第一个觉醒的凡人，转世不灭）。
    /// 阶梯六可在区间迁徙（村→镇→市→坐化→转世回村），故非 readonly。</summary>
    private Cultivator? _wanderer;

    /// <summary>本息游方修士是否坐化转世（World 取旗后送魂归乡——转世重修，回村再来一轮）。</summary>
    private bool _wandererReborn;

    private double _spawnTimer;
    private double _beastSpawnTimer;
    private double _mineTimer;
    private double _huntTimer;
    private double _digTimer;
    private double _haulTimer;
    private double _tradeTimer;
    private double _awakenTimer;
    private long _beastPressure;   // 兽潮压力（饱和妖兽·息——死期存款淤出来的林压）
    private long _faminePressure;  // 饥馑压力（荒田饥饿·人·息——荒年淤出来的怨气）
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

    /// <summary>浓度分母（自有局=本盘；共享局=全郡盘——v17 一郡一账）。</summary>
    public long ConcentrationTotalStrands => _concentrationTotal;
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
    public long FoundationEntriesTotal { get; private set; }   // 一生摸到筑基的流量（v16 门槛金字塔）
    public long GoldenCoreEntriesTotal { get; private set; }   // 一生摸到金丹的流量
    public long HarvestedStrandsTotal { get; private set; }
    public long WitherReturnStrandsTotal { get; private set; }
    public long MortalReturnStrandsTotal { get; private set; }
    public long RefinedStrandsTotal { get; private set; }
    public long DissipatedStrandsTotal { get; private set; }
    public long BeastTidesTotal { get; private set; }
    public long MortalsFellInTideTotal { get; private set; }
    public long BeastsFellInTideTotal { get; private set; }
    public long InfightingDeathsTotal { get; private set; }
    public long WarReturnStrandsTotal { get; private set; }

    // ---- 跨区项（阶梯六：灵气不出本区——人货可携，各区各自立账） ----
    /// <summary>跨区入项（缕：徙入者随身修为 + 商队到货封灵）。单区之局恒 0。</summary>
    public long XferInTotal { get; private set; }

    /// <summary>跨区出项（缕：徙出者随身修为 + 商队出货封灵）。</summary>
    public long XferOutTotal { get; private set; }

    /// <summary>跨区石入（枚）。</summary>
    public long StoneXferInTotal { get; private set; }

    /// <summary>跨区石出（枚）。</summary>
    public long StoneXferOutTotal { get; private set; }

    /// <summary>徙出人次（封顶束装上行——游方修士另计）。</summary>
    public long EmigratedTotal { get; private set; }

    /// <summary>徙入人次（新修士入册）。</summary>
    public long ImmigratedTotal { get; private set; }

    /// <summary>商队出货（缕——熟药与余石封灵之和）。</summary>
    public long CaravanStrandsOutTotal { get; private set; }

    /// <summary>商队出货（枚——余石）。</summary>
    public long CaravanStonesOutTotal { get; private set; }

    /// <summary>商队到货（缕）。</summary>
    public long CaravanStrandsInTotal { get; private set; }

    /// <summary>商队到货（枚）。</summary>
    public long CaravanStonesInTotal { get; private set; }

    // ---- 保护费（v18 实物化：受庇护居民按人头折灵物——药、兽、灵石，逐级上行入上级坊市） ----
    /// <summary>本区累计缴出的实物保护费（缕——药与兽，计入跨区出项）。</summary>
    public long PollTaxPaidTotal { get; private set; }

    /// <summary>本区累计缴出的保护费灵石（枚——计入跨区出项，枚数账另走 StoneXferOut）。</summary>
    public long PollTaxPaidStonesTotal { get; private set; }

    /// <summary>本区坊市累计收讫的实物保护费（缕——税粮入粮仓，计入跨区入项）。</summary>
    public long PollTaxReceivedTotal { get; private set; }

    /// <summary>本区坊市累计收讫的保护费灵石（枚——税石入库存）。</summary>
    public long PollTaxReceivedStonesTotal { get; private set; }

    /// <summary>本区累计起征人头（人次——按头折实物配额的在册人数）。</summary>
    public long PollTaxPayersTotal { get; private set; }

    /// <summary>本区累计缴税期数（有实缴的期）。</summary>
    public long PollTaxLeviesTotal { get; private set; }

    /// <summary>坊市放粮（缕——v18 消费者层级口粮：粮仓即田，商路与保护费养活全镇）。</summary>
    public long GrainFedStrandsTotal { get; private set; }

    /// <summary>坊市放粮（人次）。</summary>
    public long GrainFeedsTotal { get; private set; }

    /// <summary>共享钱包模式（v17 一郡一账）：本区只是地盘，钱包与浓度归全郡；
    /// 区级恒等式换为流量式（持有增量 == 本区钱包净流入 + 跨区入 − 跨区出）。</summary>
    private readonly bool _sharedWallet;
    private readonly long _concentrationTotal;   // 浓度分母（自有局=本盘；共享局=全郡总盘）
    private readonly long _initialHoldings;      // 共享局流量式的起点快照（构造末尾定格——
    private readonly long _initialDrawn;         // 含矿种子等开局走账，故账本计数一并快照，
    private readonly long _initialDeposited;     // 流量式用增量，避免开局播种被双计）

    public Region(Rulebook rules, IRng rng)
        : this(rules, rng, null, 0)
    {
    }

    /// <summary>共享钱包构造（v17 一郡一账——World 专用）：村⊂镇⊂市皆地盘，
    /// 唯一钱包归全郡（总盘随规模走——代表局 1045 万），区划不分账、灵气无墙；浓度用全郡口径。</summary>
    internal Region(Rulebook rules, IRng rng, GenesisWallet? sharedWallet, long worldTotal)
    {
        _rules = rules;
        _rng = rng;
        _sharedWallet = sharedWallet != null;
        _concentrationTotal = _sharedWallet ? worldTotal : rules.TotalStrands;
        _wallet = sharedWallet ?? new GenesisWallet(Qi.Of(rules.TotalStrands)); // 自有局：开局即全额（演化开局）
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
        _initialHoldings = TotalHoldingsSnapshot();
        _initialDrawn = _ledger.DrawnTotal;
        _initialDeposited = _ledger.DepositedTotal;
    }

    /// <summary>开局播种后的账本计数（v17 全图净流的基线——播种是开局存量、不计入运行期流量）。</summary>
    internal (long Drawn, long Deposited) OpeningLedger => (_initialDrawn, _initialDeposited);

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
        BeastTide();
        Infighting();
    }

    /// <summary>
    /// 无分配的恒等式检查（大世界用——逐息核账不造 AuditResult）：
    /// 区级流量式误差与枚数账误差，零即过。口径与 <see cref="Audit"/> 完全同式。
    /// </summary>
    public (long Error, long StoneCountError) CheckInvariant()
    {
        long herbHoldings = 0, beastHoldings = 0;
        foreach (var herb in _herbs) herbHoldings += herb.Stored.Strands;
        foreach (var beast in _beasts) beastHoldings += beast.Stored.Strands;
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
        var holdingsNow = herbHoldings + beastHoldings
                          + (long)_mine.Count * sealedQi
                          + mortalQi + mortalInvested + mortalStones * sealedQi
                          + _market.Granary.Strands + (long)_market.StoneStock * sealedQi;
        var error = _sharedWallet
            ? _initialHoldings + (_ledger.DrawnTotal - _initialDrawn)
              - (_ledger.DepositedTotal - _initialDeposited)
              + XferInTotal - XferOutTotal - holdingsNow
            : _rules.TotalStrands + XferInTotal - XferOutTotal
              - _wallet.Balance.Strands - holdingsNow;
        var stoneCountError = MintedStonesTotal - CrushedStonesTotal
                              + StoneXferInTotal - StoneXferOutTotal
                              - _mine.Count - mortalStones - _market.StoneStock;
        return (error, stoneCountError);
    }

    /// <summary>弃置事件（大世界非代表区——叙述只走代表区，账不走事件）。</summary>
    public void DiscardEvents() => _events.Clear();

    /// <summary>取出并清空自上次取以来的领域事件（生发/枯亡/觉醒/坐化/突破/猎妖/碎石……）。</summary>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        if (_events.Count == 0) return Array.Empty<IDomainEvent>();
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }

    /// <summary>钱包恒等式核验（从实体状态独立重算，不走任何累计数）。
    /// 含灵石枚数账：凝 − 炼 == 矿藏 + 修士持石。
    /// 阶梯六含跨区项：盘 + 跨区入 == 钱包 + 持有 + 跨区出（单区之局入出皆零，即原式）。</summary>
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
        // v17 一郡一账：共享局区级恒等式换流量式——
        // 持有 == 起点持有 + 本区累计转账（钱包净入）− 累计归还 + 跨区入 − 跨区出
        // （总量式归 World 全局核：全郡总盘 == 唯一钱包 + 三区持有之和）
        var holdingsNow = herbHoldings + beastHoldings + mineQi
                          + mortalQi + mortalInvested + mortalStoneQi + marketQi;
        var error = _sharedWallet
            ? _initialHoldings + (_ledger.DrawnTotal - _initialDrawn)
              - (_ledger.DepositedTotal - _initialDeposited)
              + XferInTotal - XferOutTotal - holdingsNow
            : _rules.TotalStrands + XferInTotal - XferOutTotal
              - _wallet.Balance.Strands - holdingsNow;
        // 枚数账：灵石不灭，唯炼化可销（凝 − 炼 + 跨区石入 == 矿 + 持石 + 坊市库存 + 跨区石出）
        var stoneCountError = MintedStonesTotal - CrushedStonesTotal
                              + StoneXferInTotal - StoneXferOutTotal
                              - _mine.Count - mortalStones - _market.StoneStock;
        return new AuditResult(Tick, Name, Qi.Of(_concentrationTotal), _wallet.Balance,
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
        var concentration = (double)_wallet.Balance.Strands / _concentrationTotal;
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
        _wandererReborn = true; // 立旗：World 每息查旗，转世之魂归乡回村（阶梯六）
        _events.Add(new WandererReborn(Tick, returned,
            Qi.Of(inherited * _rules.Stones.SealedQi), newRoot));
    }

    /// <summary>
    /// ⑦ 修士采集：灵田 → 修士易主（游方修士先采——他是第一个觉醒的凡人；择肥而采）。
    /// 按需割：采集意愿以「本层需求 − 随身灵气」为顶，攒够即停手等突破，封顶者不采。
    /// 浅采留青（下手线之下不动，植株存续）；贪婪则整株拿走、薅死销名。
    /// v18 强版·纯消费者层级（镇/市）：无田可采——坊市放粮（修士的田是粮仓，
    /// 商路与保护费运上来的灵药即口粮；镇市修士不吃钱包、不出自本区一丝一缕）。
    /// </summary>
    private void Harvest()
    {
        if (_cultivators.Count == 0 && _wanderer == null) return;
        if (_rules.PureConsumerTier) { HarvestFromGranary(); return; }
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
    /// 田荒（一缕未采到）且饥饿时，坊市放存药回流——你卖的药在荒年养活全村）。</summary>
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

        // 田荒存药回流：一缕未采到且饥饿（坊市开张、粮仓有粮）——单次至多 ReliefCap 缕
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

    /// <summary>v18 强版·坊市放粮（纯消费者层级的「采集」）：修士的田是粮仓——
    /// 商路与保护费运上来的灵药，按需领口粮（候破之需为顶、攒够即停手、封顶不领——
    /// 与采药同一按需口径）。粮 → 修士是坊市库房内的易主（账不动钱包、不出本区——
    /// 货进镇时已走过跨区账）。粮仓无粮则修行冻结：人无粮则饥，饥馑内战照常汰弱
    ///（消费者层级的死亡出口——消费者过剩，是它自己的死，不是天道的错）。</summary>
    private void HarvestFromGranary()
    {
        if (!_market.IsOpen) return;
        if (_wanderer != null) FeedFromGranary(_wanderer);
        foreach (var mortal in _cultivators)
            FeedFromGranary(mortal);
    }

    /// <summary>一名修士的一领（口粮按需：候破之需为顶、攒够即停手；封顶不领）。</summary>
    private void FeedFromGranary(Cultivator mortal)
    {
        var wantMicro = HarvestWantMicro(mortal);
        var want = mortal.AccumulateHarvestWant(wantMicro);
        if (want <= 0) return;
        if (_rules.Mortals.HarvestPolicy == HarvestPolicy.ByNeed)
        {
            if (mortal.IsCapped) return; // 封顶：无层可破，不领
            var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
            var room = need - mortal.Qi.Strands;
            if (room <= 0) return; // 攒够本层需求：停手等突破
            want = Math.Min(want, room);
        }
        var grain = _market.GiveGrain(want);
        if (grain.IsZero) return;
        mortal.Receive(grain);
        GrainFedStrandsTotal += grain.Strands;
        GrainFeedsTotal++;
        _ledger.RecordTransfer(Tick, "坊市粮仓", mortal.LedgerName, grain);
        _events.Add(new MarketGrainFed(Tick, mortal.LedgerName, grain));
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

        // v16 大境界之门：跨境界的那一掷（本境最后一层且天梯未尽）走门——
        // 窗口/限次/冷却（DESIGN 3.2 升格天地之法）。窗口外与限次用尽：命不给你掷。
        // 无门之局（旧阶梯）此径不进，随机流不动。
        RealmGate? gate = null;
        if (_rules.Mortals.HasGates
            && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)
            && !_ladder.IsCap(mortal.RealmIndex))
        {
            var target = mortal.RealmIndex + 1;
            var gates = _rules.Mortals.Gates!;
            if (target - 1 < gates.Count) gate = gates[target - 1];
        }
        if (gate != null)
        {
            if (mortal.AgeInTicks < gate.WindowMinTicks || mortal.AgeInTicks > gate.WindowMaxTicks)
                return; // 窗口外：时机未至，或已过——此路非此刻之路
            if (mortal.GateAttempts >= gate.MaxAttempts)
                return; // 一生限次已尽：此生无门（攒得再满，也无处使劲）
            if (mortal.GateCooldown > 0)
            {
                mortal.GateCooldown -= 1;
                return; // 门后疗伤
            }
        }

        var chance = gate != null
            ? gate.Chance
            : _ladder.Realms[mortal.RealmIndex].BreakChance * _rules.Mortals.BreakChanceMult;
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
                    if (!ReferenceEquals(mortal, _wanderer))
                    {
                        // 门槛流量只数凡人（游方转世会膨胀分母——那不是修仙路难，是主角多命）
                        if (mortal.RealmIndex == 1) FoundationEntriesTotal++;
                        else if (mortal.RealmIndex == 2) GoldenCoreEntriesTotal++;
                    }
                }
            }
            _events.Add(new BreakthroughSucceeded(Tick, mortal.Id, mortal.LedgerName,
                mortal.RealmIndex, mortal.Layer, _ladder.Describe(mortal.RealmIndex, mortal.Layer),
                Qi.Of(need)));
        }
        else
        {
            // 门内失败更狠（六成溃散、门后冷却、计一次一生限次）；小层仍是四成
            var rate = gate != null ? gate.FailDissipateRate : 0.4;
            var lost = Math.Min((long)Math.Round(need * rate), mortal.Qi.Strands);
            if (gate != null)
            {
                mortal.SpendGateAttempt();
                mortal.GateCooldown = gate.CooldownTicks;
            }
            if (lost <= 0) return;
            mortal.Dissipate(Qi.Of(lost));
            DissipateToWallet(Qi.Of(lost), mortal.LedgerName);
            BreakthroughFailuresTotal++;
            DissipatedStrandsTotal += lost;
            _events.Add(new BreakthroughFailed(Tick, mortal.Id, mortal.LedgerName, Qi.Of(lost)));
            if (gate != null && mortal.GateAttempts >= gate.MaxAttempts)
                _events.Add(new GateExhausted(Tick, mortal.Id, mortal.LedgerName,
                    _ladder.Describe(mortal.RealmIndex + 1, 0)));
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

    /// <summary>⑩ 游方挖矿：冷却一挥镐至多五枚（饥馑时才动手——按需求封顶，矿是储备）。
    /// v13「NpcMinersOnly」局：灵石矿只由 NPC 矿工/商队采运入坊市（HaulStones），游方不得挥镐——
    /// 玩家灵石只从卖灵物/知识来（DESIGN.md 2.11 第 5、7、9 条）。</summary>
    private void WandererDig()
    {
        if (_wanderer == null || _rules.Stones.MineCap <= 0 || _ladder.Count == 0) return;
        if (_rules.Stones.NpcMinersOnly) return; // 玩家不挥镐：矿由 NPC 矿工与商队采运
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
        _market.ReceiveGranary(Qi.Of(totalQi));   // 药入粮仓（荒年放存药回流）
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

    /// <summary>⑬ 兽潮：每头冻成死期存款的妖兽每息淤一分林压，淤满阈值则群兽下山。
    /// 一头对一人（骰子选人，战场无序），兽之力（蕴灵）对人之力（灵气＋修为），
    /// 力大者活：兽胜则修士阵亡，人胜则妖兽剿灭——败者精气全额尸解归还钱包，
    /// 没有战利品（战争不是猎杀——妖兽环的强制开环）。游方修士游历在外，不在此列。</summary>
    private void BeastTide()
    {
        if (!_rules.War.Enabled) return; // 无战争之局（阶梯一~五：随机流不动）

        foreach (var beast in _beasts)
            if (beast.IsSaturated(_rules.Beasts.BeastStorageCap))
                _beastPressure++;
        if (_beastPressure < _rules.War.TidePressureTicks || _beasts.Count == 0) return;

        _beastPressure = 0; // 泄洪：潮起即放压，战后重新淤
        BeastTidesTotal++;
        _events.Add(new BeastTideBroke(Tick, _beasts.Count));

        for (var i = _beasts.Count - 1; i >= 0; i--)
        {
            if (_cultivators.Count == 0) break; // 无人可战：群兽踏空，各自归林
            var beast = _beasts[i];
            var target = _cultivators[(int)_rng.NextLong(0, _cultivators.Count - 1)];
            var beastPower = beast.Stored.Strands;
            var mortalPower = target.Qi.Strands + target.Invested.Strands;
            if (beastPower > mortalPower)
            {
                // 兽胜人亡：随身灵气＋已炼修为全额尸解归还
                var returned = target.TakeAll();
                _cultivators.Remove(target);
                MortalsFellInTideTotal++;
                FallInWarToWallet(returned, target.LedgerName);
                _events.Add(new WarMortalFell(Tick, target.Id, target.LedgerName, returned, "兽潮"));
            }
            else
            {
                // 人胜兽毙：蕴灵尸解归天（不入胜者之体——战争不是猎杀）
                var returned = beast.TakeAll();
                _beasts.RemoveAt(i);
                BeastsFellInTideTotal++;
                FallInWarToWallet(returned, beast.Id.ToString());
                _events.Add(new WarBeastFell(Tick, beast.Id, target.LedgerName, returned));
            }
        }
    }

    /// <summary>⑭ 修士内战：荒田（无株可采）之下，每名饥饿修士每息淤一分怨气，
    /// 淤满阈值则资源相争——力（灵气＋修为）最弱的饥饿者败亡，精气全额尸解归还
    /// （汰弱是饥饿的账，不是天道的善）。田里有食或无人饿则怨气渐消。</summary>
    private void Infighting()
    {
        if (!_rules.War.Enabled) return; // 无战争之局（随机流不动）

        var hungry = 0;
        foreach (var mortal in _cultivators)
            if (IsHungry(mortal)) hungry++;
        if (hungry > 0 && FieldIsBarren()) _faminePressure += hungry;
        else if (_faminePressure > 0) _faminePressure--;
        if (_faminePressure < _rules.War.FaminePressureTicks) return;

        _faminePressure = 0;
        Cultivator? weakest = null;
        foreach (var mortal in _cultivators)
        {
            if (!IsHungry(mortal)) continue;
            if (weakest is null
                || mortal.Qi.Strands + mortal.Invested.Strands
                   < weakest.Qi.Strands + weakest.Invested.Strands)
                weakest = mortal;
        }
        if (weakest == null) return; // 泄了压却无人可汰（保底新血刚醒又饿是常态，下息再淤）

        var returned = weakest.TakeAll();
        _cultivators.Remove(weakest);
        InfightingDeathsTotal++;
        FallInWarToWallet(returned, weakest.LedgerName);
        _events.Add(new WarMortalFell(Tick, weakest.Id, weakest.LedgerName, returned, "内战"));
    }

    /// <summary>饥饿（候破之需未足——与采集/存药回流/挖矿同一饥饿口径）。</summary>
    private bool IsHungry(Cultivator mortal)
    {
        if (_ladder.Count == 0 || mortal.IsCapped) return false; // 无天梯无候破；封顶无饥
        return mortal.Qi.Strands < _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
    }

    /// <summary>荒田（浅采口径下一株都采不动——真饥馑，不是手慢）。
    /// v18 纯消费者层级：田就是粮仓——仓空即荒（人无粮则饥，内战照常汰弱）。</summary>
    private bool FieldIsBarren()
    {
        if (_rules.PureConsumerTier) return !_market.IsOpen || !_market.Granary.IsPositive;
        foreach (var herb in _herbs)
        {
            var avail = _rules.Mortals.GreedyHarvest
                ? herb.Stored.Strands
                : herb.Stored.Strands - _rules.Mortals.ShallowLeaveStrands;
            if (avail > 0) return false;
        }
        return true;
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

    /// <summary>区级持有总量快照（共享局流量式的起点）。</summary>
    private long TotalHoldingsSnapshot()
    {
        long holdings = 0;
        foreach (var herb in _herbs) holdings += herb.Stored.Strands;
        foreach (var beast in _beasts) holdings += beast.Stored.Strands;
        foreach (var mortal in _cultivators)
            holdings += mortal.Qi.Strands + mortal.Invested.Strands
                        + (long)mortal.Stones * _rules.Stones.SealedQi;
        if (_wanderer != null)
            holdings += _wanderer.Qi.Strands + _wanderer.Invested.Strands
                        + (long)_wanderer.Stones * _rules.Stones.SealedQi;
        holdings += _market.Granary.Strands + (long)_market.StoneStock * _rules.Stones.SealedQi;
        holdings += (long)_mine.Count * _rules.Stones.SealedQi;
        return holdings;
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

    /// <summary>阵亡者 → 钱包：战争死者的尸解归还（归还族——科目「阵亡」单列，全额无战利品）。</summary>
    private void FallInWarToWallet(Qi amount, string who)
    {
        if (amount.IsZero) return;
        _wallet.Receive(amount);
        WarReturnStrandsTotal += amount.Strands;
        _ledger.RecordWarReturn(Tick, who, amount);
    }

    // ================== 跨区走账（阶梯六——唯 World 聚合根可唤） ==================
    // 灵气不出本区：跨区唯人、货可携。一切跨区转移纯记出项/入项（不动钱包），
    // 两区各记一笔、数额同一——全图恒等式里互抵，恒等式不动分毫。

    /// <summary>封顶修士销名离册（束装上行）：修为与持石随身。本区记出项，
    /// 返回随身总额（World 持此数交予上级记入项——两笔同额，互抵有据）。</summary>
    internal Qi ReleaseEmigrant(Cultivator mortal, string toRegion)
    {
        var carried = mortal.Qi + mortal.Invested
                      + Qi.Of((long)mortal.Stones * _rules.Stones.SealedQi);
        _cultivators.Remove(mortal);
        XferOutTotal += carried.Strands;
        StoneXferOutTotal += mortal.Stones;
        EmigratedTotal++;
        _ledger.RecordEmigrate(Tick, mortal.LedgerName, toRegion, carried);
        _events.Add(new CultivatorEmigrated(Tick, mortal.Id, mortal.LedgerName, toRegion, carried));
        return carried;
    }

    /// <summary>新修士入册（徙入）：随身的修为与灵石即本区进项（编号仍是原区编号——
    /// 一人一生一编号，名册只认代次）。</summary>
    internal void ReceiveImmigrant(Cultivator mortal, string fromRegion, Qi carried)
    {
        _cultivators.Add(mortal);
        XferInTotal += carried.Strands;
        StoneXferInTotal += mortal.Stones;
        ImmigratedTotal++;
        _ledger.RecordImmigrate(Tick, fromRegion, mortal.LedgerName, carried);
        _events.Add(new CultivatorImmigrated(Tick, mortal.Id, mortal.LedgerName, fromRegion, carried));
    }

    /// <summary>游方修士销名离乡（封顶上行或转世归乡）：灵石随身。出项口径同徙出；
    /// World 负责把他交给下一区（或故乡）。</summary>
    internal Qi DepartWanderer(string toRegion)
    {
        if (_wanderer == null) return Qi.Zero;
        var carried = _wanderer.Qi + _wanderer.Invested
                      + Qi.Of((long)_wanderer.Stones * _rules.Stones.SealedQi);
        XferOutTotal += carried.Strands;
        StoneXferOutTotal += _wanderer.Stones;
        _ledger.RecordEmigrate(Tick, _wanderer.LedgerName, toRegion, carried);
        _events.Add(new WandererMigrated(Tick, Name, toRegion, carried));
        _wanderer = null;
        return carried;
    }

    /// <summary>游方修士入册（他乡或故乡）：随身的修为与灵石即进项。</summary>
    internal void ReceiveWanderer(Cultivator wanderer, string fromRegion, Qi carried)
    {
        _wanderer = wanderer;
        XferInTotal += carried.Strands;
        StoneXferInTotal += wanderer.Stones;
        _ledger.RecordImmigrate(Tick, fromRegion, wanderer.LedgerName, carried);
    }

    /// <summary>田头割熟药（浅采线之上、至多 cap 缕——乡下卖药不卖根，植株存续）。
    /// 纯田操作，账由调用方记（商队收购与保护费征收共用此刀）。</summary>
    private Qi CutMatureHerbs(long cap)
    {
        var got = 0L;
        foreach (var herb in _herbs) // 田头到田尾（顺序即账）
        {
            if (got >= cap) break;
            var avail = herb.Stored.Strands - _rules.Mortals.ShallowLeaveStrands;
            if (avail <= 0) continue;
            var take = Math.Min(cap - got, avail);
            herb.Withdraw(Qi.Of(take));
            got += take;
        }
        return Qi.Of(got);
    }

    /// <summary>粮仓出货（v18 纯消费者层级卖余粮）：软线之上的余粮才上市
    ///（口粮留镇——先保本镇人吃饭）；无市不开秤。纯仓操作，账由调用方记。</summary>
    private Qi CutSurplusGrain(long cap)
    {
        if (!_market.IsOpen) return Qi.Zero;
        var surplus = _market.Granary.Strands - _rules.Market.GrainSoftLine;
        if (surplus <= 0) return Qi.Zero;
        return _market.GiveGrain(Math.Min(cap, surplus));
    }

    /// <summary>商队收药（上级坊市下乡收购）：割田间熟株至多 cap 缕——只动浅采线之上
    ///（乡下卖药不卖根，植株存续）。v18 纯消费者层级（镇售市）：无田可割——
    /// 粮仓出货（软线之上的余粮，口粮留镇）。药以货之名跨区：纯出项，不动钱包；
    /// 对价（灵石货款下行）由买方另记，见 PayCaravanForHerbs。</summary>
    internal Qi SellMatureHerbsToCaravan(long cap, string buyerRegion)
    {
        var got = _rules.PureConsumerTier ? CutSurplusGrain(cap) : CutMatureHerbs(cap);
        if (!got.IsPositive) return Qi.Zero;
        XferOutTotal += got.Strands;
        CaravanStrandsOutTotal += got.Strands;
        _ledger.RecordCaravan(Tick, _rules.PureConsumerTier ? "坊市粮仓" : "灵田", buyerRegion + "商队", got);
        _events.Add(new CaravanHerbsCollected(Tick, buyerRegion, Name, got));
        return got;
    }

    /// <summary>商队货款付讫（v18 有对价）：按平价整枚折算（缕÷封灵，抹零归买方），
    /// 自坊市库存支付。钱以货之名下行：本区跨区出项（缕×封灵）＋枚数出项。</summary>
    internal int PayCaravanForHerbs(Qi herbQi, string sellerRegion)
    {
        var price = (int)(herbQi.Strands / _rules.Stones.SealedQi); // 平价：一枚封灵 100 缕
        if (price <= 0 || price > _market.StoneStock) return 0; // 不足一枚抹零；库存不够不赊账
        _market.PayStones(price);
        var qi = (long)price * _rules.Stones.SealedQi;
        XferOutTotal += qi;
        StoneXferOutTotal += price;
        CaravanStonesOutTotal += price;
        _ledger.RecordCaravan(Tick, "坊市库存", sellerRegion + "商队货款", Qi.Of(qi));
        _events.Add(new CaravanStonesPaid(Tick, Name, sellerRegion, price));
        return price;
    }

    /// <summary>收讫商队货款（v18 有对价）：卖药所得灵石入本区坊市库存——乡下的钱
    ///（v18 钱下行、货上行；余石上行的旧通道退役——市面上的钱靠卖货挣，不再靠商队拿）。</summary>
    internal void ReceiveCaravanPayment(int stones, string buyerRegion)
    {
        if (stones <= 0) return;
        _market.ReceiveStones(stones);
        var qi = (long)stones * _rules.Stones.SealedQi;
        XferInTotal += qi;
        StoneXferInTotal += stones;
        CaravanStonesInTotal += stones;
        _ledger.RecordCaravan(Tick, buyerRegion + "商队货款", "坊市库存", Qi.Of(qi));
    }

    /// <summary>商队到货·药（下级灵材入坊市粮仓——乡下的药气进城养城里的人）。</summary>
    internal void ReceiveCaravanHerbs(Qi herbQi, string sellerRegion)
    {
        _market.ReceiveGranary(herbQi);
        XferInTotal += herbQi.Strands;
        CaravanStrandsInTotal += herbQi.Strands;
        _ledger.RecordCaravan(Tick, sellerRegion + "灵材", "坊市粮仓", herbQi);
    }

    /// <summary>取走本息的游方转世旗（坐化转世了——World 送魂归乡回村）。</summary>
    internal bool ConsumeWandererRebirth()
    {
        var reborn = _wandererReborn;
        _wandererReborn = false;
        return reborn;
    }

    // ================== 保护费（v18 实物化——唯 World 聚合根可唤） ==================
    // 村社因众人聚拢挡住妖兽，受庇护的在册居民按人头缴实物（药、兽、灵石——不缴灵气，
    // 2026-12-22 拍板）。生产者（村）自田林缴：先割熟药（浅采留青）、荒年交兽（最肥整头）；
    // 纯消费者（镇/市）自坊市缴：税粮出自粮仓、税石出自库存。税粮入上级坊市粮仓
    //（镇民的口粮）、税石入上级坊市库存（镇的采购金）——坐镇者是收税权的门神
    //（无坐镇者税断），不是税款归属人。两区各记一笔、数额同一：本区记出项、
    // 上级记入项——全图恒等式分毫不动。

    /// <summary>受庇护判定（数人成村）：无妖兽之林天然安全；否则在册人数过线，
    /// 或合力（灵气＋修为）压过最强妖兽即兽不敢犯——税基只在庇护之下存在。</summary>
    public bool IsSheltered(int protectedCultivatorCount)
    {
        var strongest = 0L;
        foreach (var beast in _beasts)
            if (beast.Stored.Strands > strongest) strongest = beast.Stored.Strands;
        var groupPower = 0L;
        foreach (var mortal in _cultivators)
            groupPower += mortal.Qi.Strands + mortal.Invested.Strands;
        return PollTax.IsSheltered(_beasts.Count > 0, _cultivators.Count, groupPower, strongest,
            protectedCultivatorCount);
    }

    /// <summary>本地坐镇者（v18：坐镇=本地之巅，不唯封顶）：封顶修士中修为最厚者优先
    ///（金丹老爷坐镇）；无封顶者则取境界 ≥ 筑基的修为最厚者（镇子草创，筑基即天——
    /// 撤产后若唯封顶者可坐镇，镇会死锁在摇篮里：无人封顶 → 无人收税 → 无人得食 →
    /// 无人封顶）。炼气之辈压不住场子：无筑基以上者在册即权力真空，无人收税。</summary>
    public Cultivator? SeatedLord()
    {
        Cultivator? cappedBest = null;
        Cultivator? uncappedBest = null;
        foreach (var mortal in _cultivators)
        {
            if (mortal.IsCapped)
            {
                if (cappedBest is null || mortal.Invested.Strands > cappedBest.Invested.Strands)
                    cappedBest = mortal;
            }
            else if (mortal.RealmIndex >= 1) // 筑基起步——炼气不坐镇
            {
                if (uncappedBest is null || mortal.Invested.Strands > uncappedBest.Invested.Strands)
                    uncappedBest = mortal;
            }
        }
        return cappedBest ?? uncappedBest;
    }

    /// <summary>征收本区实物保护费：受庇护才开征；按头折实物配额（在册皆受庇护——
    /// 保护费保的是全村人的头）。生产者三段：先割田头熟药（浅采留青——税吏不刨根）、
    /// 不够交兽（挑最肥整头出栏、蕴灵随货——账上即宰）、另加每期 flat 枚灵石
    ///（自坊市库存、不足按实缴）。纯消费者两段：税粮自粮仓（口粮也要缴——
    /// 市吃镇不商量）、税石自库存。药兽以货之名出项（跨区），灵石走枚数账。
    /// 返回（实物缕，灵石枚）；不足则免（荒年无药无兽无钱，税吏空手而归）。</summary>
    internal (Qi Goods, int Stones) PayLevyInKind(
        long perHeadStrands, int flatStones, int protectedCultivatorCount, string collectorRegion)
    {
        if (perHeadStrands <= 0 && flatStones <= 0) return (Qi.Zero, 0);
        if (!IsSheltered(protectedCultivatorCount)) return (Qi.Zero, 0);

        var quota = perHeadStrands * _cultivators.Count; // 按头折实物配额
        var goods = Qi.Zero;
        if (_rules.PureConsumerTier)
        {
            goods = _market.GiveGrain(quota); // 税粮自粮仓（口粮也要缴——市吃镇不商量）
            if (goods.IsPositive)
            {
                XferOutTotal += goods.Strands;
                PollTaxPaidTotal += goods.Strands;
                _ledger.RecordLevy(Tick, "坊市粮仓", "→" + collectorRegion + "·保护费", goods);
            }
        }
        else
        {
            var herbs = quota > 0 ? CutMatureHerbs(quota) : Qi.Zero; // 先药：田头熟药（浅采留青）
            if (herbs.IsPositive)
            {
                XferOutTotal += herbs.Strands;
                PollTaxPaidTotal += herbs.Strands;
                _ledger.RecordLevy(Tick, "灵田", "→" + collectorRegion + "·保护费", herbs);
            }
            var beast = herbs.Strands < quota ? TakeFattestBeast() : Qi.Zero; // 再兽：最肥整头出栏
            if (beast.IsPositive)
            {
                XferOutTotal += beast.Strands;
                PollTaxPaidTotal += beast.Strands;
                _ledger.RecordLevy(Tick, "妖兽林", "→" + collectorRegion + "·保护费", beast);
            }
            goods = herbs + beast;
        }
        var stones = flatStones > 0 ? Math.Min(flatStones, _market.StoneStock) : 0; // 后石：不足按实缴

        if (stones > 0)
        {
            _market.PayStones(stones);
            var qi = (long)stones * _rules.Stones.SealedQi;
            XferOutTotal += qi;
            StoneXferOutTotal += stones;
            PollTaxPaidStonesTotal += stones;
            _ledger.RecordLevy(Tick, "坊市库存", "→" + collectorRegion + "·保护费", Qi.Of(qi));
        }
        if (goods.IsPositive || stones > 0)
        {
            PollTaxPayersTotal += _cultivators.Count; // 按头起征（人头口径）
            PollTaxLeviesTotal++;
            _events.Add(new LevyPaid(Tick, Name, collectorRegion, goods, stones, _cultivators.Count));
        }
        return (goods, stones);
    }

    /// <summary>交兽（实物税·第二段）：挑最肥整头出栏（上贡挑肥的），蕴灵随货——
    /// 妖兽林销名。无兽可交则免（不足免征）。</summary>
    private Qi TakeFattestBeast()
    {
        SpiritBeast? fattest = null;
        foreach (var beast in _beasts)
            if (fattest is null || beast.Stored.Strands > fattest.Stored.Strands)
                fattest = beast;
        if (fattest is null) return Qi.Zero;
        _beasts.Remove(fattest);
        return fattest.Stored;
    }

    /// <summary>收讫下级缴来的实物保护费：税粮入坊市粮仓（本镇人的口粮）、
    /// 税石入坊市库存（本镇的采购金）——税是转移，不增一缕。两区各记一笔，
    /// 数额同一（镜像），全图恒等式分毫不动。</summary>
    internal void ReceiveLevyInKind(Qi goods, int stones, string fromRegion)
    {
        if (goods.IsPositive)
        {
            _market.ReceiveGranary(goods);
            XferInTotal += goods.Strands;
            PollTaxReceivedTotal += goods.Strands;
            _ledger.RecordLevy(Tick, "←" + fromRegion + "·保护费", "坊市粮仓", goods);
        }
        if (stones > 0)
        {
            _market.ReceiveStones(stones);
            var qi = (long)stones * _rules.Stones.SealedQi;
            XferInTotal += qi;               // 枚数账之外，封灵折缕同入跨区入项（两本都记）
            StoneXferInTotal += stones;
            PollTaxReceivedStonesTotal += stones;
            _ledger.RecordLevy(Tick, "←" + fromRegion + "·保护费", "坊市库存", Qi.Of(qi));
        }
        if (goods.IsPositive || stones > 0)
            _events.Add(new LevyReceived(Tick, fromRegion, Name, goods, stones));
    }
}
