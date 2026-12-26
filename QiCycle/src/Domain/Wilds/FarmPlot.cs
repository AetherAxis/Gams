using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 占有制总参数（2026-12-23 拍板「没有村长——占多少灵田」）：
/// 数值皆拍板默认——record 可调，测试锁行为不锁数值。
/// </summary>
public sealed record LandRules(
    int SeizeCooldownTicks = 12,     // 同一块田两次夺掠之间的冷却
    int TenantSharePercent = 50)     // 雇佃分成：佃得百分比（佃五主五）
{
    public static LandRules Standard => new();
}

/// <summary>
/// 垦·一【灵田种植 · 按年收成】规则（DESIGN.md，2026-12-22 拍板：
/// 「村不再每息获取灵气。只有种植了才能按年获取灵气啊」）：
/// 一年（12 息）一熟；种苗至多 1000 缕/株（一株之量）；一块田同时 3 株；
/// 年增益＝种苗蕴灵（翻倍收成——河对岸坑田「泉眼 2×」同型先例）。
/// 灵田布上聚灵阵后季长缩短（12 → 8 息，年化 ×1.5——**增益在田不在人**，谁种都提速；原灵农诀改阵）。
/// 渔泽同型复用（投苗按年翻倍收成）。
/// </summary>
public sealed record FarmRules(
    int SeasonTicks = 12,
    int PlotCapacity = 3,
    long SeedCapStrands = 1_000,
    int SkilledSeasonTicks = 8,
    long SoilUpgradeCostToMid = 1_000,  // 改土费用：下→中（灵肥缕数——三章·兽栏·品阶的来路）
    long SoilUpgradeCostToHigh = 2_000) // 改土费用：中→上（累进——上品封顶不再施）
{
    public static FarmRules Standard => new();
}

/// <summary>田里的一株庄稼：种下的蕴灵＋播种时刻＋这株自己的季长。生长期不吸灵（田只是容器，不是载体）。</summary>
public sealed class PlotCrop
{
    public long SeedStrands { get; }
    public long PlantedTick { get; }

    /// <summary>这一株的季长（布上聚灵阵的田株熟得快——同田可以混着快慢株）。</summary>
    public int SeasonTicks { get; }

    internal PlotCrop(long seedStrands, long plantedTick, int seasonTicks)
    {
        SeedStrands = seedStrands;
        PlantedTick = plantedTick;
        SeasonTicks = seasonTicks;
    }
}

/// <summary>
/// 灵田（地点工种·种植）＋**占有制**（田·一~田·五，2026-12-23 拍板「没有村长」）：
/// **田不自启**——没人播种，田一缕不出；生长期**不吸灵**。
/// 到年才收：熟株整季易主归人，年增益自钱包 Draw（余额不足按实折——荒年歉收）。
///
/// 占有（田·一【无主之田】）：灵田开局无主——**下种即占**，占有即产权，先占先得；
/// 有主田他人下种整笔不成（要田去夺——田·二）。
/// 夺田（田·二）：有主之田可以力夺——同地点挑战在位持有者，实力高者胜（无骰）；
/// **夺产不夺命**——败者失田，人无恙、灵气分毫不动（夺的是名分账不是灵气账）；
/// **连株带苗带佃约**——长势与佃约随田走；同田夺掠有冷却（防强者每息扫田）。
/// 田荒（田·三）：持有者身死（兽噬/坐化）名下田回归无主池——先占先得（决斗败者例外随胜者）。
/// 雇佃（田·五）：有主之田可雇佃耕种——收成按成分账（佃五主五）；佃不掏本钱；佃约随田。
///
/// 品种（<paramref name="crop"/>）是地点的第二层禀赋：一块田只长一味——
/// 播种收割账上皆带品种（三味药由此分流）。
///
/// 账：播种是「人 → 田」的易主（付出）；收成是「钱包 → 田」的 Draw（增益）
/// 加「田 → 人」的易主（整季·佃则两笔）——皆平，恒等式不动：
/// 立账之盘 == 钱包 + 田株蕴灵 + 人持有（灵气＋修为＋丹蕴灵）。
/// </summary>
public sealed class FarmPlot
{
    private readonly FarmRules _rules;
    private readonly LandRules _land;
    private readonly int _yieldPercent;
    private readonly GenesisWallet _wallet;
    private int _soilGrade; // 土壤品阶（0 下/1 中/2 上——兽栏灵肥改土沉淀推升；初始皆下品）
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<PlotCrop> _crops = new();

    public string Name { get; }

    /// <summary>田所在的地点（田·二「同地点」与兽冲「该地田最多者」的地口）。</summary>
    public string Location { get; }

    /// <summary>这一块田只长这一味（地点第二层禀赋——播种收割账上皆带品种）。</summary>
    public string Crop { get; }

    public long Tick { get; private set; }
    public Ledger Ledger => _ledger;
    public IReadOnlyList<PlotCrop> Crops => _crops;

    /// <summary>在位持有者（null＝无主之田——下种即占，先占先得。田·一）。</summary>
    public CultivatorId? Holder { get; private set; }

    /// <summary>佃农（可空——田·五：佃不掏本钱，收成五五分账；佃约随田走）。</summary>
    public CultivatorId? Tenant { get; private set; }

    /// <summary>上次被夺掠的息（同田冷却——田·二防强者每息扫田）。取盘半值起算——
    /// 不用 long.MinValue（相减溢出回负，冷却判断恒假）。</summary>
    public long LastSeizedTick { get; private set; } = long.MinValue / 2;

    /// <summary>田株蕴灵合计（种苗——生长期不涨不落）。</summary>
    public long SeedHoldings
    {
        get
        {
            long hold = 0;
            foreach (var c in _crops) hold += c.SeedStrands;
            return hold;
        }
    }

    public FarmPlot(FarmRules rules, GenesisWallet wallet, string name, string location,
        string? crop = null, LandRules? land = null, int yieldPercent = 100)
    {
        _rules = rules;
        _land = land ?? LandRules.Standard;
        _wallet = wallet;
        Name = name;
        Location = location;
        Crop = crop ?? GoodCatalog.StapleCrop; // 缺省＝主粮（灵稻之实·自包派生——改包即换）
        _yieldPercent = Math.Clamp(yieldPercent, 1, 500);
    }

    /// <summary>地点肥力（收成增益的百分比——100 为旧口径翻倍；沃土 120 收 2.2 倍）。</summary>
    public int YieldPercent => _yieldPercent;

    /// <summary>土壤品阶（0 下/1 中/2 上——三章·兽栏改土沉淀推升；种苗上限随品阶 1000→2000→3000 缕/株）。</summary>
    public int SoilGrade => _soilGrade;

    /// <summary>灵田是否已布聚灵阵（增益在田不在人：布上即生效、谁种都提速，季长 12→8）。</summary>
    public bool HasSpiritGatherArray { get; private set; }

    /// <summary>布上聚灵阵（组装成品落田——阵眼灵石耗散由聚合根结算；同田只一座）。</summary>
    public bool PlaceSpiritGatherArray() => HasSpiritGatherArray ? false : (HasSpiritGatherArray = true);

    /// <summary>
    /// 播种：付出随身灵气为种苗（人 → 田易主）。田满、身无分文或零种子则不下田；
    /// **下种即占**（田·一）：无主田上播种者即成为持有者；有主田他人下种**整笔不成**
    /// （先占先得——要田去夺，夺产不夺命）。
    /// 布上聚灵阵的田株季长缩短（8 息——年化 ×1.5，增益在田不在人）。
    /// </summary>
    public Qi Plant(Cultivator farmer, Qi seed)
    {
        if (Holder != null && Holder != farmer.Id)
        {
            _events.Add(new FarmPlantRejected(Tick, farmer.Id, "田已有主——下种即占，先占先得"));
            return Qi.Zero;
        }
        if (_crops.Count >= _rules.PlotCapacity) return Qi.Zero; // 一块田同时三株
        var seedCap = _soilGrade == 0 ? _rules.SeedCapStrands : GradeRules.CarrierCap(_soilGrade); // 改土推升种苗上限（中/上品照三品总表）
        var actual = Math.Min(Math.Min(seed.Strands, seedCap), farmer.Qi.Strands);
        if (actual <= 0) return Qi.Zero;
        var claimed = Holder == null;
        if (claimed) Holder = farmer.Id; // 下种即占（先占先得）
        farmer.Spend(Qi.Of(actual));
        var season = HasSpiritGatherArray ? _rules.SkilledSeasonTicks : _rules.SeasonTicks;
        _crops.Add(new PlotCrop(actual, Tick, season));
        _ledger.RecordTransfer(Tick, farmer.LedgerName, Name, Qi.Of(actual));
        if (claimed) _events.Add(new PlotClaimed(Tick, farmer.Id, Name, Location));
        _events.Add(new FarmCropPlanted(Tick, farmer.Id, Crop, Qi.Of(actual)));
        return Qi.Of(actual);
    }

    /// <summary>
    /// 夺田原语（田·二，实力裁决由聚合根做——田只管名分易主）：
    /// 挑战者成为新持有者；**连株带苗带佃约**——长势与佃约随田走；
    /// 同田冷却内不可再夺（整笔不成）。
    /// </summary>
    public bool Seize(CultivatorId winner, long tick)
    {
        if (tick - LastSeizedTick < _land.SeizeCooldownTicks) return false; // 同田冷却
        if (Holder == winner) return false;                                // 自己的田无可夺
        Holder = winner;
        LastSeizedTick = tick; // 佃约随田走（Tenant 不动——新主可续佃可换佃）
        _events.Add(new PlotSeized(Tick, winner, Name, Location));
        return true;
    }

    /// <summary>雇佃（田·五）：持有者雇人耕种——佃不掏本钱；一人一约（换佃即改约）。
    /// 佃农下种/收成走分成账。非持有者雇不出佃。</summary>
    public bool HireTenant(CultivatorId holder, CultivatorId tenant)
    {
        if (Holder != holder) return false;      // 只有在位持有者可雇
        if (tenant == holder) return false;      // 自佃无意义
        var changed = Tenant != tenant;
        Tenant = tenant;
        if (changed) _events.Add(new PlotTenanted(Tick, holder, tenant, Name, Location));
        return true;
    }

    /// <summary>换佃/退佃：佃约清空（新主可续佃可换佃——田·二）。</summary>
    public bool ClearTenant(CultivatorId holder)
    {
        if (Holder != holder || Tenant == null) return false;
        Tenant = null;
        return true;
    }

    /// <summary>人死田荒（田·三）：持有者身死，名下田回归无主池（佃约随之消散——先占先得）。</summary>
    public bool RevertIfHolder(CultivatorId deceased)
    {
        if (Holder != deceased) return false;
        Holder = null;
        Tenant = null;
        _events.Add(new PlotReverted(Tick, deceased, Name, Location));
        return true;
    }

    /// <summary>佃农身死：佃约消散（田在主在——田·三只荒田不荒主）。</summary>
    public bool ClearTenantIf(CultivatorId deceased)
    {
        if (Tenant != deceased) return false;
        Tenant = null;
        return true;
    }

    /// <summary>决斗易主（田·三的例外——败者名下田随胜者走，不归无主池；佃约随田）。</summary>
    public bool TransferIfHolder(CultivatorId deceased, CultivatorId victor)
    {
        if (Holder != deceased) return false;
        Holder = victor;
        _events.Add(new PlotSeized(Tick, victor, Name, Location));
        return true;
    }

    /// <summary>田演化一息：只计岁月——田不吸灵（生长期钱包分毫不动）。熟与不熟看年满。</summary>
    public void EvolveOneTick() => Tick++;

    /// <summary>
    /// 兽栏·改土（三章·兽栏·世界局接线）：灵肥沉淀把土壤品阶推升一档（下→中→上，上品封顶）——
    /// 种苗上限随之升（照三品总表）。肥由世界自兽栏肥池转入（转移非产出——账在世界恒等式两清）。
    /// 已至上品整笔不成（false）。
    /// </summary>
    internal bool ImproveSoil(Qi applied)
    {
        if (_soilGrade >= 2) return false;
        _soilGrade++;
        _events.Add(new PlotSoilImproved(Tick, Name, Location, _soilGrade, applied));
        return true;
    }

    /// <summary>
    /// 年收成：收走全部熟株（未熟不收——一年一熟，急不来）。每株收成＝种苗蕴灵＋年增益
    /// （增益＝种苗蕴灵，自钱包 Draw，余额不足按实折）。收后田位腾出、可再种。
    /// **佃五主五**（田·五）：田有佃则收成分两笔易主（佃得 <see cref="LandRules.TenantSharePercent"/>%、
    /// 主得其余——租不产灵气只分收成）；无佃则收成尽归收田人（在位持有者）。
    /// </summary>
    public Qi HarvestAll(Cultivator farmer)
    {
        long total = 0;
        for (var i = _crops.Count - 1; i >= 0; i--)
        {
            var crop = _crops[i];
            if (Tick - crop.PlantedTick < crop.SeasonTicks) continue; // 未熟不收（快株看快株的年）
            var gain = Math.Min(crop.SeedStrands * _yieldPercent / 100, _wallet.Balance.Strands); // 地点肥力增益，钳钱包
            if (gain > 0)
            {
                _wallet.Withdraw(Qi.Of(gain));
                _ledger.RecordDraw(Tick, Name, Qi.Of(gain));
            }
            var harvest = Qi.Of(crop.SeedStrands + gain);
            _crops.RemoveAt(i);
            total += harvest.Strands;
            _ledger.RecordTransfer(Tick, Name, farmer.LedgerName, harvest);
            _events.Add(new FarmCropHarvested(Tick, farmer.Id, Crop, harvest));
        }
        if (total <= 0) return Qi.Zero;
        // 佃五主五：田有佃且收田人是佃（干活的是佃）——两笔易主（佃得、主得）；主自收则尽归主
        if (Tenant != null && Tenant == farmer.Id)
        {
            var tenantShare = total * _land.TenantSharePercent / 100;
            OnHarvestSplit?.Invoke(farmer, Qi.Of(tenantShare), Qi.Of(total - tenantShare)); // 主得份额由世界找持有者
            return Qi.Of(tenantShare);
        }
        farmer.Receive(Qi.Of(total));
        OnHarvested?.Invoke(farmer); // 涌·一：灵田之苦——丰收之刻（世界挂钩：首次丰收，收获者悟聚灵阵）
        return Qi.Of(total);
    }

    /// <summary>丰收钩子（涌·一痛点生技艺——由 WildsWorld.OpenFarm 接线：首次丰收，收获者悟聚灵阵）。</summary>
    internal Action<Cultivator>? OnHarvested;

    /// <summary>佃收分成钩子（田·五——由 WildsWorld 接线：主得两笔易主的另一半）。</summary>
    internal Action<Cultivator, Qi, Qi>? OnHarvestSplit;

    /// <summary>恒等式核验：立账之盘 == 钱包 + 田株蕴灵 + 人持有（灵气＋修为＋丹蕴灵——丹是载体）。</summary>
    public FieldAudit Audit(Qi initialPool, params Cultivator[] people)
    {
        long mortalHold = 0;
        foreach (var p in people)
        {
            mortalHold += p.Qi.Strands + p.Invested.Strands;
            foreach (var pill in p.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
        }
        var error = initialPool.Strands
                    - _wallet.Balance.Strands
                    - SeedHoldings
                    - mortalHold;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}
