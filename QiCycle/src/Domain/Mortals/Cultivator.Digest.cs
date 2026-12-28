namespace QiCycle.Domain.Mortals;

using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

/// <summary>
/// 修士 · 丹道卷（partial）——药力蕴藏与对口丹气账（吃丹吃生药按来源记）、
/// 炼化销记（Refine/Dissipate）、层进降层（AdvanceLayer/DropLayer/AdvanceRealm）、
/// 门次数、灵晶枚数账（收/支/碎）、坐化 TakeAll 与转世 Rebirth。
/// </summary>
public sealed partial class Cultivator
{
    private readonly List<(Qi Amount, long DueAge, string? PillName)> _digesting = new();

    /// <summary>丹气（可用、按来源记）：练气层进与破门须「每一缕灵气」来自对口来源——
    /// 1~3 层对口＝灵米/灵鱼肉/妖兽肉/辟谷丹（灵米、灵鱼肉、妖兽肉以名记生食所得；辟谷丹按丹名记），
    /// 4~6 层凝元丹、7~9 层固元丹、门丹筑基丹/九转金丹。吃别的东西不入此项，不可顶用。
    /// 随灵气花用/溃散按比例削记，死时清零。</summary>
    private readonly Dictionary<string, long> _pillQi = new();

    /// <summary>药力蕴藏（吃下未炼化——占盘但**不计战力、不计攒满**：修炼与闯门
    /// 只认已炼化灵气，药力在身未化等于没有；坐化/转世随全额归还，一缕不灭）。</summary>
    public Qi Digesting => Qi.Of(_digesting.Sum(d => d.Amount.Strands));

    /// <summary>可用丹气（指定丹名，已炼化入随身灵气并可作该层进/门之用）。</summary>
    public long PillQiStrandsOf(string pillName) => _pillQi.GetValueOrDefault(pillName);

    /// <summary>可用对口气（多个来源合计：1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹、或单一层丹/门丹）。</summary>
    public long PillQiStrandsOfAny(IEnumerable<string> sourceNames)
    {
        long sum = 0;
        foreach (var name in sourceNames) sum += _pillQi.GetValueOrDefault(name);
        return sum;
    }

    /// <summary>蕴藏中丹气（指定丹名，尚未炼化——不计攒满）。</summary>
    public long DigestingPillStrandsOf(string pillName)
        => _digesting.Where(d => d.PillName == pillName).Sum(d => d.Amount.Strands);

    /// <summary>蕴藏中对口来源（多个来源合计，尚未炼化——不计攒满）。</summary>
    public long DigestingPillStrandsOfAny(IEnumerable<string> sourceNames)
    {
        long sum = 0;
        foreach (var name in sourceNames) sum += DigestingPillStrandsOf(name);
        return sum;
    }

    /// <summary>
    /// 每息炼化步：到期笔转可用灵气（世界时序在年龄步后驱动）。
    /// 返回本息到账额（零 = 无笔到期）。
    /// </summary>
    internal Qi TickDigest()
    {
        if (_digesting.Count == 0) return Qi.Zero;
        long settled = 0;
        for (var i = _digesting.Count - 1; i >= 0; i--)
        {
            if (AgeInTicks < _digesting[i].DueAge) continue;
            settled += _digesting[i].Amount.Strands;
            Qi += _digesting[i].Amount;
            if (_digesting[i].PillName is { } pillName)
                _pillQi[pillName] = _pillQi.GetValueOrDefault(pillName) + _digesting[i].Amount.Strands;
            _digesting.RemoveAt(i);
        }
        return settled == 0 ? Qi.Zero : Qi.Of(settled);
    }

    /// <summary>
    /// 吃丹（丹 → 修士）：药力**蕴藏体内**、炼化期满转为可用灵气——
    /// 合炼把灵气装进易吸收的形态，故丹化得快（一年）且转化足；
    /// 入口不退（吃下去就是吃下去了）。**按丹的品阶折层段**：对口丹全额，
    /// 低丹高人打对折（折扣部分当场散佚归还天地）。
    /// </summary>
    /// <summary>
    /// 吃丹底层（旧律——grade 差效率：对口 100 传入后低丹高人打对折、越级不折）。
    /// 聚合根 World 层编排：对口/寻常走本方法（World 传 100/50）；错层食走
    /// <see cref="EatPillAtEfficiency"/>（终值效率——两把尺不打架）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatPill(Pill pill, long digestTicks, int tierDiscountPercent)
    {
        if (!_pills.Remove(pill)) return (Qi.Zero, Qi.Zero);
        var eff = TierEfficiencyPercent(pill.Grade, tierDiscountPercent);
        var ingested = pill.Qi.Strands * eff / 100;
        var wasted = pill.Qi.Strands - ingested;
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), pill.Name));
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>
    /// 吃丹·终值效率版（错层食专用——2026-12-26 吃食侧段位校验）：聚合根已按「来源段 vs 修士段」
    /// 算好最终效率（超限档数对折、封底 1%），此处不再按 grade 差二次折（两把尺打架：
    /// 低段人吃高段丹 grade&gt;Tier 时 grade 律恒 100% 放行，会把段闸架空）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatPillAtEfficiency(Pill pill, long digestTicks, int efficiencyPercent)
    {
        if (!_pills.Remove(pill)) return (Qi.Zero, Qi.Zero);
        var eff = Math.Clamp(efficiencyPercent, 1, 100);
        var ingested = pill.Qi.Strands * eff / 100;
        var wasted = pill.Qi.Strands - ingested;
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), pill.Name));
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>
    /// 吃生药（直接服用灵植原株）：**慢而半损**——生药是原料不是成品（凡品 grade 0），
    /// 吃下余缕当场散佚（吃时即散）、转化份额再乘**层段折扣**（灵稻只在初期顶用）
    /// 后**蕴藏**体内（原料难化，炼化期比丹长一倍），期满才转为可用灵气
    /// （DESIGN 修士章「直接服用……转化率低」；最初期有点用，正路是卖给镇里合炼成丹）。
    /// 散佚归还不是修士的事——由聚合根送回钱包（Cultivator 不持钱包引用）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatRawHerb(Qi herb, int conversionPercent, long digestTicks, int tierDiscountPercent,
        string? sourceName = null)
    {
        var percent = Math.Clamp(conversionPercent, 0, 100);
        var eff = TierEfficiencyPercent(0, tierDiscountPercent);
        var ingested = herb.Strands * percent / 100 * eff / 100; // 生食转化 × 层段折扣
        var wasted = herb.Strands - ingested;
        Qi -= Qi.Of(herb.Strands);      // 整株吃下
        TrimPillQiToQi();
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), sourceName)); // 药力蕴藏——生药难化；来源对口者按名记
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>突破成功：本层需求灵气炼入修为（聚合根已保证 Qi ≥ need）。</summary>
    internal void Refine(Qi need)
    {
        Qi -= need;
        Invested += need;
        TrimPillQiToQi();
    }

    /// <summary>层进/破门成功：只炼入对口丹气（2026-12-24 二拍严律——三层以后每一缕都须来自对口丹，吃别的不行）。</summary>
    internal void RefinePillQi(Qi need, string pillName)
    {
        Qi -= need;
        Invested += need;
        DeductPillQi(pillName, need.Strands);
        TrimPillQiToQi();
    }

    /// <summary>层进成功（多来源对口气：1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹）——按来源次序销记，合计足额即炼入修为。</summary>
    internal void RefinePillQi(Qi need, IReadOnlyList<string> sourceNames)
    {
        Qi -= need;
        Invested += need;
        long left = need.Strands;
        foreach (var name in sourceNames)
        {
            if (left <= 0) break;
            var take = Math.Min(_pillQi.GetValueOrDefault(name), left);
            if (take <= 0) continue;
            DeductPillQi(name, take);
            left -= take;
        }
        TrimPillQiToQi();
    }

    /// <summary>破门失败：从攒份中溃散归天（同时销记对口丹气）。</summary>
    internal void DissipatePillQi(Qi amount, string pillName)
    {
        Qi -= amount;
        DeductPillQi(pillName, amount.Strands);
        TrimPillQiToQi();
    }

    private void DeductPillQi(string pillName, long strands)
    {
        if (strands <= 0) return;
        var remain = _pillQi.GetValueOrDefault(pillName) - strands;
        if (remain > 0) _pillQi[pillName] = remain;
        else _pillQi.Remove(pillName);
    }

    /// <summary>随身灵气被花用/溃散后，丹气记号不得超过剩余随身灵气（先削多的一笔）。</summary>
    private void TrimPillQiToQi()
    {
        long tagged = 0;
        foreach (var v in _pillQi.Values) tagged += v;
        var excess = tagged - Math.Max(0, Qi.Strands);
        while (excess > 0)
        {
            var key = _pillQi.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).First();
            var v = _pillQi[key];
            var cut = Math.Min(v, excess);
            if (v - cut > 0) _pillQi[key] = v - cut;
            else _pillQi.Remove(key);
            excess -= cut;
        }
    }

    /// <summary>突破失败：四成灵气溃散（聚合根负责送回钱包）。</summary>
    internal void Dissipate(Qi amount)
    {
        Qi -= amount;
        TrimPillQiToQi();
    }

    /// <summary>层进一（聚合根随后裁决境界晋升或封顶）。</summary>
    internal void AdvanceLayer() => Layer++;

    /// <summary>闯门败跌一层（2026-12-25 八拍「失败了相当于没吃，境界跌落是靠之前的层丹补」）：
    /// 位置回一层＋跌回层的已炼修为回吐（元气大伤——那层散了要重修：攒层需求＋层段层丹重掷进）。
    /// 修士身上的气不动（元气可再用于重修），层丹丹气在层进时已销——重爬须再吃层丹。</summary>
    internal void DropLayer(long lostStrands)
    {
        if (Layer == 0) return; // 境首层不跌（防御——闯门必在末层，末层非零）
        Layer--;
        Invested = Invested.Strands >= lostStrands
            ? Invested - Qi.Of(lostStrands)
            : Qi.Zero; // 修为回吐（该层炼入撤销——防御不穿底）
    }

    /// <summary>闯门败留层回吐（2026-12-27 拍板「人均寿拉上去」——门败不再跌层：位置留末层，
    /// 已炼修为回吐 <paramref name="lostStrands"/>（六成·聚合根送回钱包），攒回重掷——
    /// 同寿内多次叩门，筑基延寿才真生效）。
    /// 返回实际回吐量（防御不穿底：Invested 不足时只扣到零，差额不入钱包——恒等式不破）。</summary>
    internal long GateFailInvestedLoss(long lostStrands)
    {
        var actual = Math.Min(Invested.Strands, Math.Max(0, lostStrands));
        Invested = Qi.Of(Invested.Strands - actual);
        return actual;
    }

    /// <summary>大境界晋升：层归零，寿元抬至新境界上限（取 max）；
    /// 门限清零——新境界有新的门。</summary>
    internal void AdvanceRealm(long lifespanFloorTicks)
    {
        RealmIndex++;
        Layer = 0;
        GateAttempts = 0;
        GateCooldown = 0;
        LifespanInTicks = Math.Max(LifespanInTicks, lifespanFloorTicks);
    }

    /// <summary>门内掷过一次（v16 一生限次计数）。</summary>
    internal void SpendGateAttempt() => GateAttempts++;

    /// <summary>子门内掷过一次（2026-12-28 拍板·子门限次）。</summary>
    internal void SpendSubGateAttempt() => SubGateAttempts++;

    /// <summary>子门通过——清零子门状态（不再回头）。</summary>
    internal void ClearSubGateState()
    {
        SubGateAttempts = 0;
        SubGateCooldown = 0;
    }

    /// <summary>钉在最后一层、封顶（本地天梯之巅）。</summary>
    internal void MarkCapped(int lastLayer)
    {
        Layer = lastLayer;
        IsCapped = true;
    }

    /// <summary>解封（阶梯六：上级天地更宽——本地之巅只是上级半山。
    /// 唯 World 在「目的地确有更高境」时才可唤；否则至境坐化）。</summary>
    internal void UnmarkCapped() => IsCapped = false;

    /// <summary>坐化结算：随身灵气＋已炼修为＋**蕴藏药力**＋笔之灵气全额归还（聚合根送回钱包并销名；
    /// 持灵晶不在此列——实物随身传承。药力未化不灭，只是人没了。笔认主，主亡笔灭——灵气并入随身结算）。</summary>
    internal Qi TakeAll()
    {
        var total = Qi + Invested + Digesting + BannerQi + SoulBannerQi + BrushQi;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _digesting.Clear();
        _pillQi.Clear();
        _soulQi.Clear();
        HasSoulBanner = false;
        SoulBannerQi = Qi.Zero;
        BrushQi = Qi.Zero;
        QiLockedUntil = 0;
        _harvestCarryMicro = 0;
        return total;
        // 炼体档（BloodLianTiTier）**不在此清**——血气是凡体本钱，锁灵/坐化不清；
        // 只在 Rebirth（转世重修=新命）归零。
    }

    /// <summary>挥镐入账：持灵晶增加（枚——聚合根已从矿藏易主）。</summary>
    internal void ReceiveStones(int count) => Stones += count;

    /// <summary>挥镐入账：持灵石增加（枚——开脉深采产出实物币，聚合根已按枚易主）。</summary>
    internal void ReceiveLingShi(int count) => LingShi += count;

    /// <summary>随身灵晶尽数取出（死亡结算「物品可以拿走」——决斗归胜者，兽噬则遗落原地）。</summary>
    internal int TakeStones()
    {
        var stones = Stones;
        Stones = 0;
        return stones;
    }

    /// <summary>随身灵石尽数取出（死亡结算——与 <see cref="TakeStones"/> 同律：决斗归胜者，兽噬则入袋遗落）。</summary>
    internal int TakeLingShi()
    {
        var lingShi = LingShi;
        LingShi = 0;
        return lingShi;
    }

    /// <summary>
    /// 付灵晶入账：持灵晶减少（枚——知识交易等，灵晶易主给卖方/坊市，不走灵气账）。
    /// **破石随时可为付（2026-12-28 拍板「挖矿也会挖出灵石」）**：灵晶不够先破灵石——
    /// 1 灵石破 100 灵晶（守恒中性·碎石即晶），找零以碎晶留袋；调用方先验
    /// <see cref="LiquidStones"/>（支付力）再付——支付力不足时枚数账透支，与旧契约同责。
    /// </summary>
    internal void SpendStones(int count)
    {
        if (count > Stones && LingShi > 0)
        {
            var crack = Math.Min(LingShi, (count - Stones + LingShiSealedQi - 1) / LingShiSealedQi);
            LingShi -= crack;
            Stones += crack * LingShiSealedQi; // 封灵不动——100 缕从大币移入碎晶
        }
        Stones -= count;
    }

    /// <summary>碎灵晶入账：持灵晶减少、封灵转入随身灵气（聚合根已按枚计账）。</summary>
    internal void CrushStones(int count, Qi sealedQi)
    {
        Stones -= count;
        Qi += Qi.Of(sealedQi.Strands * count);
    }

    /// <summary>碎灵石入账：持灵石减少、封灵 100 缕/枚转入随身灵气（底牌同灵晶律——聚合根已按枚计账）。</summary>
    internal void CrushLingShi(int count, Qi sealedQi)
    {
        LingShi -= count;
        Qi += Qi.Of(sealedQi.Strands * count);
    }

    /// <summary>铸灵石：100 灵晶 → 1 灵石（守恒中性——封灵分毫不动，只换铸面额；免手续费、无地点限制）。
    /// 不够整石不铸。返回是否铸成。</summary>
    internal bool CastLingShi(int count)
    {
        if (count <= 0 || Stones < count * LingShiSealedQi) return false;
        Stones -= count * LingShiSealedQi;
        LingShi += count;
        return true;
    }

    /// <summary>破灵石：1 灵石 → 100 灵晶（守恒中性——<see cref="SpendStones"/> 破石律的显式版）。返回是否破成。</summary>
    internal bool CrackLingShi(int count)
    {
        if (count <= 0 || LingShi < count) return false;
        LingShi -= count;
        Stones += count * LingShiSealedQi;
        return true;
    }

    /// <summary>
    /// 转世重修：修为与灵气归还后，境界归零、灵根重掷（资质是命，转世重掷——DESIGN.md 3.3）；
    /// 灵晶随身传承（遗产存续）。寿元回凡人身板。
    /// </summary>
    internal void Rebirth(SpiritRoot newRoot, long lifespanInTicks)
    {
        RealmIndex = 0;
        Layer = 0;
        IsCapped = false;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _harvestCarryMicro = 0;
        Root = newRoot;
        AgeInTicks = 0;
        LifespanInTicks = lifespanInTicks;
        GateAttempts = 0;   // 转世重修：新的命，新的门
        GateCooldown = 0;
        SubGateAttempts = 0;
        SubGateCooldown = 0;
        LianTiHalf = 0; // 炼体归零——血气是这一世的凡体本钱，转世不带（新命从头淬）
        _digesting.Clear(); // 未化药力随前世归还（一缕不灭）
        _pillQi.Clear();
        _soulQi.Clear();    // 幡中残魂随前世魂散
        HasSoulBanner = false;
        SoulBannerQi = Qi.Zero;
        BrushQi = Qi.Zero;  // 笔认主，主亡笔灭（转世不带旧笔）
        QiLockedUntil = 0;
    }

    /// <summary>
    /// 累加本息的采集意愿（百万分缕），返回攒够的整缕数——
    /// 「想要」而非「拿到」：灵田给不给、需求让不让，聚合根说了算。
    /// </summary>
    internal long AccumulateHarvestWant(long microPerTick)
    {
        _harvestCarryMicro += microPerTick;
        var whole = _harvestCarryMicro / Qi.MicroPerStrand;
        _harvestCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
