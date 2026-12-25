using QiCycle.Domain.Accounting;
using QiCycle.Domain.Commerce;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Farming;

/// <summary>坑田账的核验结果（恒等式误差必须精确为零——整数账，无浮点噪声）。</summary>
public sealed record FieldAudit(long Tick, long IdentityError)
{
    public bool Passed => IdentityError == 0;
    public override string ToString() => $"[{Tick,6}] 坑田恒等式误差 {IdentityError}";
}

/// <summary>
/// 坑田（聚合根·玩家侧产业）——河对岸开垦出的鱼稻共生田，田主是玩家代理。
///
/// 这是<b>一方小天地的完整账</b>：泉源盘（试验之初自村钱包划来的立账之盘）＋
/// 万物（灵稻·宝鱼·灵牛）＋田主（收割所得）。灵气转移只有两条路——
/// 泉眼吐纳（钱包 → 稻/鱼/牛，Draw 双入口）与易主（稻→鱼吃穗、稻/鱼→田主秋收、
/// 牛→旱地灵粪），一律过账本流水。
///
/// 恒等式（逐息核验，必须精确为零）：
/// <code>立账之盘 == 泉源余额 + 灵稻蕴灵 + 宝鱼蕴灵 + 旱地改土沉淀 + 灵稻仓 + 宝鱼仓 + 田主持石封灵</code>
///
/// 一息之账（次序即规格）：
///   ① 灵稻吐纳——泉眼分流之稻份自泉源入稻株（两剂品阶轨：灵鱼肥升中品、灵牛肥升上品）；
///   ② 宝鱼吐纳——泉眼分流之鱼份直入鱼群（带籽宝鱼开局为零，全凭潭中自吸长大）；
///   ③ 灵牛吐纳——（若已入栏）牛吸灵即转灵粪，尽数沉淀入旱地改土（旱地产物留白）；
///   ④ 季满结算——鱼吃三成穗（稻→鱼易主）→ 宝鱼繁殖（带籽成群：条数翻倍至潭容上限，
///       新鱼苗不带灵，一缕不增）→ 秋收（稻全割入灵稻仓、鱼捞大留小入宝鱼仓）→
///       留种鱼苗在潭续季，稻籽无蕴灵、来春从零再吸。
/// 田主粮仓出产可售予坊市（灵稻、宝鱼皆按封灵量平价兑灵石，整枚成交、余缕留仓）；
/// 吐纳速率按百万分缕累加、攒够整缕才走账（余数累加器，账面分毫不差）。
/// </summary>
public sealed class FishRiceField
{
    private readonly FishRiceRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();

    private long _riceCarryMicro;
    private long _fishCarryMicro;
    private long _oxCarryMicro;

    /// <summary>立账之盘（试验之初划来的泉源总额——恒等式的左侧）。</summary>
    public Qi InitialPool { get; }

    public long Tick { get; private set; }

    /// <summary>灵稻蕴灵（株内持有，缕）。</summary>
    public Qi RiceStored { get; private set; }

    /// <summary>宝鱼蕴灵（鱼群持有，缕——季末留种后归 <see cref="FishRiceRules.FishSeedKeep"/>）。</summary>
    public Qi FishStored { get; private set; }

    /// <summary>旱地改土沉淀（灵牛之粪累积改土的灵气，缕——山上旱地，产物留白）。</summary>
    public Qi DryFarmSoil { get; private set; }

    /// <summary>田主灵稻仓（秋收稻谷入此，缕——可售予坊市或取回炼化）。</summary>
    public Qi RiceHarvested { get; private set; }

    /// <summary>田主宝鱼仓（秋收宝鱼入此，缕——可售予坊市或取回炼化）。</summary>
    public Qi FishHarvested { get; private set; }

    /// <summary>田主收成（灵稻仓 + 宝鱼仓合计，缕）。</summary>
    public Qi OwnerHarvested => RiceHarvested + FishHarvested;

    /// <summary>田主售出坑田出产换得的灵石（枚——与粮仓同为田主资产，计入恒等式）。</summary>
    public int OwnerStones { get; private set; }

    /// <summary>潭中宝鱼条数（带籽宝鱼开局 1 尾；季末繁殖，翻倍至潭容上限 16 尾）。</summary>
    public int FishCount { get; private set; }

    /// <summary>灵牛是否已入栏（第六回机缘之后）。</summary>
    public bool OxPresent { get; private set; }

    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public FishRiceRules Rules => _rules;

    /// <summary>本局有鱼（带籽宝鱼已入潭）——无鱼之局稻株恒低品、无吃穗无留种。</summary>
    private bool HasFish => _rules.FishBiteNumerator > 0;

    /// <summary>
    /// 坑田品阶（2026-12-25 十拍两剂）：灵稻默认下品；灵鱼肥一剂（鱼粪在田）升中品、
    /// 灵牛肥一剂（牛在栏）升上品——一剂一档、封顶上品（无鱼之田，牛粪亦是肥）。
    /// </summary>
    public int Grade => GradeRules.Clamp((HasFish ? 1 : 0) + (OxPresent ? 1 : 0));

    /// <summary>稻株蕴灵上限（照三品总表：下 800 / 中 1600 / 上 2400——品阶不是价格魔法）。</summary>
    public long RiceCap => GradeRules.RiceCap(Grade);

    /// <summary>鱼群蕴灵上限（灵鱼随稻同品阶：下 400 / 中 800 / 上 1200——中品饱和不食则钳吃穗）。</summary>
    public long FishSchoolCap => GradeRules.FishCap(Grade);

    public FishRiceField(FishRiceRules rules, Qi initialPool)
    {
        _rules = rules;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool); // 开局即全额（泉源之盘）
        FishCount = HasFish ? 1 : 0;              // 带籽宝鱼一条入潭
    }

    /// <summary>灵牛入栏（机缘·第六回）：自此每息牛吸灵转灵粪，改土山上旱地。</summary>
    public void BringOx()
    {
        if (OxPresent)
            return;
        OxPresent = true;
        _events.Add(new OxArrived(Tick));
    }

    /// <summary>演化一息（账的次序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;

        // ① 灵稻吐纳（泉眼分流·稻）：两剂品阶轨——灵鱼肥（鱼粪在田）一剂升中品、
        // 灵牛肥（牛在栏）一剂升上品；稻株蕴灵上限照三品总表（800/1600/2400）
        var riceCap = GradeRules.RiceCap(Grade);
        var riceWant = Accumulate(ref _riceCarryMicro, _rules.RiceIntakeMicroPerTick);
        var riceGive = Qi.Min(Qi.Of(riceWant), Qi.Min(Qi.Of(riceCap) - RiceStored, _wallet.Balance));
        if (riceGive.IsPositive)
        {
            _wallet.Withdraw(riceGive);
            RiceStored += riceGive;
            _ledger.RecordDraw(Tick, "灵稻", riceGive);
        }

        // ② 宝鱼吐纳（泉眼分流·鱼：带籽宝鱼开局为零，自吸长大；灵鱼随稻同品阶——
        // 鱼群蕴灵上限照三品总表 400/800/1200）
        var fishWant = Accumulate(ref _fishCarryMicro, SpringFishMicro());
        var fishGive = Qi.Min(Qi.Of(fishWant), Qi.Min(Qi.Of(FishSchoolCap) - FishStored, _wallet.Balance));
        if (fishGive.IsPositive)
        {
            _wallet.Withdraw(fishGive);
            FishStored += fishGive;
            _ledger.RecordDraw(Tick, "宝鱼", fishGive);
        }

        // ③ 灵牛吐纳（牛是过手管道：吸多少先改土多少——灵粪即旱地改土的沉淀）
        if (OxPresent)
        {
            var oxWant = Accumulate(ref _oxCarryMicro, _rules.OxIntakeMicroPerTick);
            var oxGive = Qi.Min(Qi.Of(oxWant), _wallet.Balance);
            if (oxGive.IsPositive)
            {
                _wallet.Withdraw(oxGive);
                _ledger.RecordDraw(Tick, "灵牛", oxGive);
                DryFarmSoil += oxGive; // 经牛即转灵粪——改土山上旱地
                _ledger.RecordTransfer(Tick, "灵牛", "旱地改土", oxGive);
            }
        }

        // ④ 季满结算：吃穗 → 繁殖 → 秋收分仓 → 留种 → 来春重播
        if (Tick % _rules.SeasonTicks == 0)
        {
            // 鱼吃穗：三成稻穗入鱼腹（载体间易主——灵气一缕不灭，只挪了地方）
            if (HasFish)
            {
                var bite = RiceStored.Strands * _rules.FishBiteNumerator / _rules.FishBiteDenominator;
                var fishRoom = FishSchoolCap - FishStored.Strands;
                if (bite > fishRoom) bite = fishRoom; // 鱼饱则少食（饱和不食）
                if (bite > 0)
                {
                    RiceStored -= Qi.Of(bite);
                    FishStored += Qi.Of(bite);
                    _ledger.RecordTransfer(Tick, "灵稻", "宝鱼", Qi.Of(bite));
                    _events.Add(new FishAteRice(Tick, Qi.Of(bite)));
                }

                // 宝鱼繁殖（带籽成群）：鱼群蕴灵足够则季末翻倍，至多潭容——
                // 新鱼苗是零蕴灵的载体，只多几张鱼口分食泉眼鱼份，不凭空添一缕灵气
                if (FishStored.Strands >= _rules.FishBreedMin && FishCount < _rules.FishPopCap)
                {
                    FishCount = (int)Math.Min(_rules.FishPopCap, FishCount * 2);
                    _events.Add(new FishBred(Tick, FishCount));
                }
            }

            // 秋收：稻全割入灵稻仓、鱼捞大留小入宝鱼仓——两笔易主入田主
            var riceOut = RiceStored;
            RiceStored = Qi.Zero; // 稻籽无蕴灵，来春从零再吸
            var fishOut = FishStored.Strands > _rules.FishSeedKeep
                ? Qi.Of(FishStored.Strands - _rules.FishSeedKeep)
                : Qi.Zero;
            FishStored -= fishOut;
            if (riceOut.IsPositive)
            {
                RiceHarvested += riceOut;
                _ledger.RecordTransfer(Tick, "灵稻", "田主灵稻仓", riceOut);
            }
            if (fishOut.IsPositive)
            {
                FishHarvested += fishOut;
                _ledger.RecordTransfer(Tick, "宝鱼", "田主宝鱼仓", fishOut);
            }
            if (riceOut.IsPositive || fishOut.IsPositive)
                _events.Add(new SeasonHarvested(Tick, riceOut, fishOut));
        }
    }

    /// <summary>
    /// 坑田出产售予坊市：灵稻仓 × 封灵量平价兑灵石（整枚成交、余缕留仓；
    /// 坊市库存不足时按现有库存量成交，售罄则拒收）。卖出灵气入坊市粮仓，
    /// 灵石自坊市库存付出——田主所得灵石计入恒等式（每枚按封灵量折算），账分毫不差。
    /// </summary>
    public int SellRiceToMarket(Market market) => SellToMarket(market, isRice: true);

    /// <summary>宝鱼仓售予坊市（同灵稻仓一套平价账）。</summary>
    public int SellFishToMarket(Market market) => SellToMarket(market, isRice: false);

    private int SellToMarket(Market market, bool isRice)
    {
        var have = isRice ? RiceHarvested : FishHarvested;
        var wantStones = have.Strands / _rules.StoneSealedQi;
        if (wantStones < 1)
            return 0; // 不足一枚灵石
        var stones = Math.Min(wantStones, market.StoneStock);
        if (stones < 1)
            return 0; // 坊市库存告罄——拒收
        var sold = Qi.Of(stones * _rules.StoneSealedQi);
        if (isRice) RiceHarvested -= sold; else FishHarvested -= sold;
        market.PayStones((int)stones);
        market.ReceiveGranary(sold);
        OwnerStones += (int)stones;
        var label = isRice ? "坑田灵稻" : "坑田宝鱼";
        _ledger.RecordTransfer(Tick, label, "坊市粮仓", sold);
        _ledger.RecordTransfer(Tick, "坊市", "田主灵石", sold);
        return (int)stones;
    }

    /// <summary>坑田恒等式：立账之盘 −（泉源 + 稻 + 鱼 + 旱地 + 灵稻仓 + 宝鱼仓 + 田主持石封灵），必须为零。</summary>
    public FieldAudit Audit() => new(Tick,
        InitialPool.Strands
        - _wallet.Balance.Strands
        - RiceStored.Strands
        - FishStored.Strands
        - DryFarmSoil.Strands
        - RiceHarvested.Strands
        - FishHarvested.Strands
        - (long)OwnerStones * _rules.StoneSealedQi);

    /// <summary>取走并清空事件队列（叙述用——统计一律走累计数，账的口径只有一个）。</summary>
    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var events = _events.ToArray();
        _events.Clear();
        return events;
    }

    /// <summary>泉眼分流之鱼份（总进项 − 稻份额；无鱼之局为 0——雨养对照）。</summary>
    private long SpringFishMicro() => HasFish
        ? _rules.SpringMicroPerTick - _rules.RiceIntakeMicroPerTick
        : 0;

    /// <summary>吐纳意愿累加（百万分缕），返回攒够的整缕数——「想要」还要过泉源与上限。</summary>
    private static long Accumulate(ref long carryMicro, long microPerTick)
    {
        carryMicro += microPerTick;
        var whole = carryMicro / Qi.MicroPerStrand;
        carryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
