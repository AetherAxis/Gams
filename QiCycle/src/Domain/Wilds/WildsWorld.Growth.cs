namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

/// <summary>
/// 荒野世界 · 修行卷（partial）——碎灵晶取灵、吃食对口、层进破门、灵根需求。
/// </summary>
public sealed partial class WildsWorld
{
    /// <summary>
    /// 碎灵晶取灵（底牌）：捏碎随身灵晶，封灵直入随身灵气——灵晶销缕存，恒等式不动。
    /// 只在荒年断炊（市无粮无丹）时作最后活路；平时丹的转化率才是正路（碎灵晶是底牌，不是捷径）。
    /// </summary>
    public Qi CrushStones(Cultivator mortal, int count = 1)
    {
        if (count <= 0 || !_mortals.Contains(mortal)) return Qi.Zero;
        var actual = Math.Min(count, mortal.Stones);
        if (actual <= 0) return Qi.Zero;
        var released = Qi.Of(actual * StoneSealedQi);
        mortal.CrushStones(actual, Qi.Of(StoneSealedQi)); // Cultivator 口径：每枚封灵 1 缕（按枚乘）
        _ledger.RecordCrush(Tick, mortal.LedgerName, released);
        _events.Add(new StonesCrushed(Tick, mortal.LedgerName, actual, released));
        return released;
    }

    /// <summary>
    /// 碎灵石取灵（底牌·2026-12-28 拍板「挖矿也会挖出灵石」的同律延伸）：捏碎随身灵石，
    /// 封灵 100 缕/枚直入随身灵气——灵石销缕存，恒等式不动。荒年断炊的底牌不分面额。
    /// </summary>
    public Qi CrushLingShi(Cultivator mortal, int count = 1)
    {
        if (count <= 0 || !_mortals.Contains(mortal)) return Qi.Zero;
        var actual = Math.Min(count, mortal.LingShi);
        if (actual <= 0) return Qi.Zero;
        var released = Qi.Of(actual * LingShiSealedQi);
        mortal.CrushLingShi(actual, Qi.Of(LingShiSealedQi)); // Cultivator 口径：每枚封灵 100 缕（按枚乘）
        _ledger.RecordCrush(Tick, mortal.LedgerName, released);
        _events.Add(new StonesCrushed(Tick, mortal.LedgerName, actual, released));
        return released;
    }

    /// <summary>
    /// 直接服用生药（修士章）：**慢而半损**——余缕当场散佚归还天地钱包，转化份额**蕴藏**体内
    /// （原料难化，两年炼化期满才转为可用灵气）。转化率数值待拍可调。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatRawHerb(Cultivator eater, Qi herb, int conversionPercent, string? sourceName = null)
    {
        // 吃食侧段位校验（2026-12-26 拍板）：对口来源名带出段位——错层食（段差 > 2）不入对口账
        //（蕴藏仍走、可作寻常灵气，但 Cultivator 层进时只认对口来源的丹气——错层食白吃）。
        // 无名来源（G 组生食无 sourceName）不校——生食半损已是最深的自然惩罚。
        if (sourceName != null && !CultivationRules.IsSourceTierValid(eater.Tier, sourceName))
            sourceName = null; // 错层食不记对口名——EatRawHerb 只作寻常灵气入体
        var (ingested, wasted) = eater.EatRawHerb(herb, conversionPercent, _cultRules.RawHerbDigestTicks, _cultRules.TierDiscountPercent, sourceName);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>
    /// 吃丹（丹 → 修士，日常修炼服药与闯门服药同入口）：药力蕴藏、一年炼化；
    /// **按丹的品阶折层段**——对口丹全额，低丹高人打对折。丹气按丹名记来源：练气 1~3 层层进
    /// 只认灵米/灵鱼肉/妖兽肉/辟谷丹（生食按入体半数记来源，见 EatRawHerb），三层以后层进与筑基门
    /// 只认对口丹气（每一缕均须来自对应丹，吃别的不行）。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatPill(Cultivator eater, Pill pill)
    {
        // 引气丹开脉（十拍「吃了引气丹踏上修行路」——吐纳诀废止）：一服即成、永久有效
        if (pill.Name == AlchemyRules.Standard.IgnitionPillName) eater.StartCultivation();
        // 炼体族（炼体丹TN＋血气丹·2026-12-26 拍板·妖丹线接到丹房）：**不摄入体灵气**——丹力全数入血气
        //（凡体血气 5→5+10×T；血气丹半档 0.5；不叠、高档覆盖低档）；丹身含灵气转天归钱包（炼体是改造
        // 不是吸收，灵气走账归天一缕不灭——淬的是肉身不是气脉）；半档数自包 pillRole=quench 派生。
        var quenchHalf = LianTiHalfOf(pill.Name);
        if (quenchHalf > 0)
        {
            if (!eater.TakePill(pill)) return (Qi.Zero, Qi.Zero); // 丹先离身（不 Remove 则账双计）
            eater.LianTiHalfUp(quenchHalf); // 血气丹=1 半档（0.5 档）；炼体丹Tn=2n 半档
            _wallet.Receive(pill.Qi);
            _ledger.RecordDeposit(Tick, $"{eater.LedgerName}（{pill.Name}）", pill.Qi);
            return (Qi.Zero, pill.Qi); // 全额归天——不摄入体、不蕴藏、不占对口气
        }
        // 对口丹全额（2026-12-25 七拍修——EatPill 注释「对口丹全额、低丹高人打对折」的落地）：
        // 层丹/门丹/口粮对口来源不受层段折扣（六方层丹原是阶数恰与段位齐才碰巧全额；
        // 玄元丹〔4 阶〕对金丹段〔Tier 6〕差两段被折 25%，丹气永远攒不满——NeedPill 死循环）。
        // **吃食侧段位校验**（2026-12-26 拍板）：对口名单之上再查料段——错层食（来源 tier >
        // 修士段+2）不入对口账（即按非对口折）；越级〔高段人吃低段物〕恒过（贵是经济的事）。
        var sources = _cultRules.LayerSourcesFor(eater.RealmIndex, eater.Layer);
        var isCounterpart = (sources is not null && sources.Contains(pill.Name)
                && CultivationRules.IsSourceTierValid(eater.Tier, pill.Name))
            || _cultRules.GatePillFor(eater.RealmIndex) == pill.Name
            || _cultRules.SubGatePillFor(eater.RealmIndex, eater.Layer) == pill.Name;
        // 补气丹族（绘符再拍·2026-12-28 扩为 pillRole=supplement 全族：补气丹 850 / 回灵丹 1500）：
        // 全额补自身随身灵气——不受层段折扣、不顶层进/破门口径。
        var isReplenish = AlchemyRules.IsReplenishPill(pill.Name);
        // 吃食侧段位校验（2026-12-26 拍板）三闸同尺：
        //   ① 对口且段闸过 → 全额（对口丹/门丹/补气丹——商业规矩：贵是经济的事）；
        //   ② 非对口 → 层段折扣 50%（grade 差等效——低丹高人打对折·旧律）；
        //   ③ 错层食（来源 tier > 修士段+2）→ 强制折按超限档数对折（超 1 档 50%、超 2 档 25%…封底 1%）
        //      ——生理规矩：低段人吃高段物本不该消化得动；「药高于人不折」被段闸收窄为「越级不折」。
        var sourceTier = GoodCatalog.Of(pill.Name).Tier;
        var over = Math.Max(0, sourceTier - eater.Tier - CultivationRules.MaxSourceTierGap);
        if (over > 0 && !isCounterpart && !isReplenish)
        {
            // 错层食（2026-12-26 拍板·段闸第三闸）：来源段超修士段+2 → 终值强制效率
            //（超限档数对折、封底 1%）——消化不动，大头当场散佚归天；不入对口账。
            var eff = ForbiddenDiscountPercent(over, _cultRules.TierDiscountPercent);
            var (ingestedF, wastedF) = eater.EatPillAtEfficiency(pill, _cultRules.PillDigestTicks, eff);
            if (wastedF.IsPositive)
            {
                _wallet.Receive(wastedF);
                _ledger.RecordDeposit(Tick, eater.LedgerName, wastedF);
            }
            return (ingestedF, wastedF);
        }
        var (ingested, wasted) = eater.EatPill(pill, _cultRules.PillDigestTicks,
            isCounterpart || isReplenish ? 100 : _cultRules.TierDiscountPercent);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>炼体丹段数（"炼体丹T3"→3）；血气丹＝半档（0.5 记整数用 5×10 倍率拆算，见 Cultivator.LianTi）。非炼体族返回 0。</summary>
    /// <summary>错层食强制折扣率（超限 over 档：50%^over——50%、25%、12.5%取整 12…封底 1%）。</summary>
    private static int ForbiddenDiscountPercent(int over, int tierDiscountPercent)
    {
        var pct = 100;
        for (var i = 0; i < over; i++) pct = pct * tierDiscountPercent / 100;
        return Math.Max(1, pct);
    }

    /// <summary>炼体族半档数（自包 pillRole=quench 派生——改包即跟随；非炼体族返回 0）。</summary>
    private static int LianTiHalfOf(string pillName)
    {
        var hit = AlchemyRules.LianTiFamily.FirstOrDefault(q => q.Name == pillName);
        return hit != default ? hit.HalfTiers : 0;
    }

    /// <summary>是否炼体族（pillRole=quench——EatPill 不摄入体、丹力归天）。</summary>
    private static bool IsLianTiPill(string pillName)
        => LianTiHalfOf(pillName) > 0;

    /// <summary>
    /// 修·一：本层需求（**灵根折算后**——需求÷倍率：资质决定消化速度，不生一缕）。
    /// </summary>
    public long RootNeedOf(Cultivator mortal)
    {
        var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
        return Math.Max(1, (long)Math.Round(need / mortal.Root.Mult));
    }

    /// <summary>指定层的灵根折算需求（跌层回吐用——与层进炼入同口径，账才平）。</summary>
    private long RootNeedOfLayer(Cultivator mortal, int layer)
        => Math.Max(1, (long)Math.Round(_ladder.NeedOf(mortal.RealmIndex, layer) / mortal.Root.Mult));

    /// <summary>
    /// 修·一：小层修炼——攒满本层需求（灵根折算后）掷小层成数（92/85/75，稳步）：
    /// 成则炼入修为、层进一；败则灵气分毫不动（原地再试）。
    /// **无诀不炼**：吐纳诀不在手，攒满也不掷——灵气在身可用，但炼不成修为。
    /// **层进需对口气**（2026-12-24 二拍修正＋三拍补低段＋四拍补筑基期）：练气 1~3 层不吃丹可以，但每一缕层进
    /// 灵气必须来自对口来源——入二/三层须来自灵米/灵鱼肉/妖兽肉/辟谷丹（灵米、灵鱼肉、妖兽肉为口粮，辟谷丹同对口）；
    /// 入 4-6 层需凝元丹、入 7-9 层需固元丹；**筑基期小层（初→中→后）每一缕须来自培元丹**——吃别的不算；
    /// 攒满对口气方掷小层成数，成则炼入对口气，败则分毫不动。
    /// </summary>
    public CultivateResult Cultivate(Cultivator mortal)
    {
        if (mortal.IsCapped) return CultivateResult.Capped;
        if (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.Capped; // 金丹圆满——人间至境，无层可破
        if (_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.AtLastLayer; // 末层满不满，都去闯门
        // 子门检查（2026-12-28 拍板「练气三段套娃·中后期之间加门丹」）：
        // 当前层是带 subGate 的 stage 的末层时，不直接层进——走 SubGateBreakthrough
        if (_cultRules.IsAtSubGate(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.AtSubGate;
        var need = RootNeedOf(mortal);
        if (mortal.Qi.Strands < need) return CultivateResult.NotFull;
        if (!mortal.HasStartedCultivation)
            return CultivateResult.NoIgnition; // 修行未启（十拍：未服引气丹——攒满也压不动层；开脉靠药不靠诀）
        // 层进需对口气（2026-12-24 拍板）：练气 1~3 层不吃丹可以，但对口"丹"＝灵米/灵鱼肉/妖兽肉/辟谷丹
        // （每一缕层进灵气皆须来自此三味）；三层以后每一缕层进灵气都必须来自对口丹药
        // （4-6 层凝元丹、7-9 层固元丹；筑基期初→中→后培元丹）——吃别的不算。对口气未攒满：不掷，
        // 练气三层（将入四层）卡层者本人悟凝元丹方（涌·一）。
        var requiredSources = _cultRules.LayerSourcesFor(mortal.RealmIndex, mortal.Layer);
        if (requiredSources != null)
        {
            if (mortal.PillQiStrandsOfAny(requiredSources) < need)
            {
                return CultivateResult.NeedPill; // 卡层之疼仍在（九拍：方公开——疼的是没丹，不是没方）
            }
        }
        var cfg = _ladder.Realms[mortal.RealmIndex];
        if (_rng.NextDouble() >= cfg.BreakChance) return CultivateResult.LayerChanceMissed; // 稳步：败不损（丹气仍在）
        if (requiredSources != null)
            mortal.RefinePillQi(Qi.Of(need), requiredSources);
        else
            mortal.Refine(Qi.Of(need));
        mortal.AdvanceLayer();
        _events.Add(new RealmLayerCultivated(Tick, mortal.Id, cfg.Name, mortal.Layer, Qi.Of(need)));
        return CultivateResult.Advanced; // 九拍：两条丹方诀撤出涌·一（配方公开——手艺靠单人烧料试错涌现）
    }

    /// <summary>
    /// 修·二：门内成数（只读——DESIGN 修士章窗口公式）。
    /// </summary>
    public double GateChanceOf(Cultivator mortal)
    {
        if (mortal.IsCapped || _ladder.IsCap(mortal.RealmIndex)
            || !_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)) return 0.0; // 无门可谈（至境无上级）
        var gate = RealmGate.GateOf(mortal.RealmIndex)!; // 末层必有门（IsCap 先挡）
        double tau = _cultRules.GateTauTicksFor(mortal.RealmIndex);
        var age = mortal.AgeInTicks;
        double factor;
        if (age < gate.WindowMinTicks) factor = 0.1;
        else if (age <= gate.WindowMaxTicks) factor = 1.0;
        else factor = Math.Exp(-(age - gate.WindowMaxTicks) / tau);
        return gate.Chance * factor;
    }

    /// <summary>
    /// 修·二：闯大境界之门——**门丹一粒开门（2026-12-25 八拍「门丹每次都吃一粒就够了；
    /// 失败了相当于没吃，境界跌落是靠之前的层丹补」）**：
    ///   • 门槛三样：末层气满（普通灵气攒满末层需求——攒满是层丹的事，不再要求门需每缕皆须门丹）
    ///     ＋**一粒化毕的门丹丹气在手**（敲门砖——服丹闭关一年化毕）＋黄金窗口/一生限次/冷却；
    ///   • 门成：一粒门丹丹气＋末层需求**整笔炼入修为**（气陡升一大截）＋境界晋升（寿元/倍率/
    ///     需求量级整档跳——跨一个大境界，天差地别）；
    ///   • 门败：**一粒门丹白吃**（药力全额散归天——相当于没吃）＋**跌一层**（位置回一层＋跌回层
    ///     已炼修为回吐——元气大伤；爬回靠之前的层丹：炼气末跌→固元丹补、筑基末跌→培元丹补）
    ///     ＋限次记一＋门后冷却。原「六成溃散」废止（跌层取代——气不动、层丹重攒）。
    /// </summary>
    public BreakthroughResult Breakthrough(Cultivator mortal)
    {
        if (mortal.IsCapped
            || (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)))
            return BreakthroughResult.Capped; // 金丹之上无境——坐化是唯一出口
        if (!_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return BreakthroughResult.NotAtLastLayer;
        var gate = RealmGate.GateOf(mortal.RealmIndex)!; // 末层必有门（IsCap 先挡）
        if (mortal.GateAttempts >= gate.MaxAttempts) return BreakthroughResult.OutOfAttempts; // 掷完即此生无门
        if (mortal.GateCooldown > 0) return BreakthroughResult.Cooldown; // 败者疗伤
        if (mortal.QiLockedUntil > Tick) return BreakthroughResult.Cooldown; // 绘符锁灵期——伤没好不掷门
        if (mortal.Digesting.IsPositive) return BreakthroughResult.Retreating; // 药力未化——闭关中
        var need = RootNeedOf(mortal);
        var pillName = _cultRules.GatePillFor(mortal.RealmIndex)!;
        var pillQi = GoodCatalog.Of(pillName).QiPerUnit;  // 一粒门丹蕴灵（敲门砖的分量）
        if (mortal.PillQiStrandsOf(pillName) < pillQi) return BreakthroughResult.NoPill; // 一粒门丹不在手（化毕丹气）
        if (mortal.Qi.Strands < need + pillQi) return BreakthroughResult.NotFull; // 末层需求＋一粒门丹俱备

        // 掷门
        if (_rng.NextDouble() < GateChanceOf(mortal))
        {
            // 破门：一粒门丹＋末层需求整笔炼入修为（气陡升）、境界晋升、寿元抬至新境上限（取 max）
            var from = _ladder.Realms[mortal.RealmIndex].Name;
            mortal.RefinePillQi(Qi.Of(pillQi), pillName); // 一粒门丹丹气入修为
            mortal.Refine(Qi.Of(need));                   // 末层需求（普通灵气）入修为
            var lifespanFloor = _cultRules.LifespanTicksFor(mortal.RealmIndex + 1);
            mortal.AdvanceRealm(lifespanFloor);
            _events.Add(new RealmGateBroken(Tick, mortal.Id, from,
                _ladder.Realms[mortal.RealmIndex].Name, Qi.Of(need + pillQi)));
            return BreakthroughResult.Success;
        }
        // 门败：一粒门丹白吃（全额散归天——相当于没吃）＋修为回吐六成（留在末层——**不跌层**·
        // 2026-12-27 拍板「人均寿拉上去」：跌层曾让九层修士掷败后重爬数年、限次内掷不满白坐化；
        // 留层重掷＝同寿内多次叩门·筑基延寿才真生效）、限次记一、冷却
        var wasted = Qi.Of(pillQi);
        mortal.DissipatePillQi(wasted, pillName);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, wasted);
        }
        // 修为回吐（守恒：修为凭空消失即破账——回吐份量归钱包；量＝六成溃散同源）
        // 恒等律：Invested 不足时只回吐实有量——差额不入钱包，否则凭空造气破账。
        var lostStrands = RootNeedOfLayer(mortal, mortal.Layer) * 6 / 10;
        var actualLoss = mortal.GateFailInvestedLoss(lostStrands);
        if (actualLoss > 0)
        {
            var dropped = Qi.Of(actualLoss);
            _wallet.Receive(dropped);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, dropped);
        }
        mortal.SpendGateAttempt();
        mortal.GateCooldown = gate.CooldownTicks;
        _events.Add(new RealmGateFailed(Tick, mortal.Id, _ladder.Realms[mortal.RealmIndex].Name,
            wasted, mortal.GateAttempts));
        return BreakthroughResult.Fail;
    }

    /// <summary>
    /// 子门成数（2026-12-28 拍板·练气三段套娃·中后期之间加门丹）：
    /// 与 <see cref="GateChanceOf"/> 同构——窗口/τ/成数自子门 subGate 读。
    /// </summary>
    public double SubGateChanceOf(Cultivator mortal)
    {
        var subGate = _cultRules.SubGateOf(mortal.RealmIndex, mortal.Layer);
        if (subGate == null) return 0.0;
        double tau = _cultRules.SubGateTauTicksFor(mortal.RealmIndex, mortal.Layer);
        var age = mortal.AgeInTicks;
        double factor;
        if (age < subGate.WindowMinTicks) factor = 0.1;
        else if (age <= subGate.WindowMaxTicks) factor = 1.0;
        else factor = Math.Exp(-(age - subGate.WindowMaxTicks) / tau);
        return subGate.Chance * factor;
    }

    /// <summary>
    /// 修·一·子：闯子门（2026-12-28 拍板「练气三段套娃·中后期之间加门丹」）：
    /// 同境之内段与段之间的门——如练气六层末→七层须破障丹。
    ///   • 门槛：本层气满（灵根折算需求）＋一粒化毕子门丹丹气在手＋子门窗口/限次/冷却；
    ///   • 门成：一粒子门丹丹气＋本层需求整笔炼入修为（气陡升）＋**层进一**（进入下一段首层）；
    ///   • 门败：一粒子门丹白吃（全额散归天）＋修为回吐六成（留层·不跌层）＋限次记一＋冷却。
    /// **不换境**——子门是同境之内的事（无寿元/倍率/需求量级跳变）。
    /// </summary>
    public BreakthroughResult SubGateBreakthrough(Cultivator mortal)
    {
        var subGate = _cultRules.SubGateOf(mortal.RealmIndex, mortal.Layer);
        if (subGate == null) return BreakthroughResult.NotAtLastLayer; // 无子门
        if (mortal.SubGateAttempts >= subGate.MaxAttempts) return BreakthroughResult.OutOfAttempts;
        if (mortal.SubGateCooldown > 0) return BreakthroughResult.Cooldown;
        if (mortal.QiLockedUntil > Tick) return BreakthroughResult.Cooldown;
        if (mortal.Digesting.IsPositive) return BreakthroughResult.Retreating;
        var need = RootNeedOf(mortal);
        var pillName = _cultRules.SubGatePillFor(mortal.RealmIndex, mortal.Layer)!;
        var pillQi = GoodCatalog.Of(pillName).QiPerUnit;
        if (mortal.PillQiStrandsOf(pillName) < pillQi) return BreakthroughResult.NoPill;
        if (mortal.Qi.Strands < need + pillQi) return BreakthroughResult.NotFull;

        // 掷子门
        if (_rng.NextDouble() < SubGateChanceOf(mortal))
        {
            // 破子门：一粒子门丹＋本层需求整笔炼入修为、层进一（进入下一段首层）、子门状态清零
            mortal.RefinePillQi(Qi.Of(pillQi), pillName);
            mortal.Refine(Qi.Of(need));
            mortal.AdvanceLayer();
            mortal.ClearSubGateState();
            _events.Add(new SubGateBroken(Tick, mortal.Id,
                _ladder.Realms[mortal.RealmIndex].Name, mortal.Layer, Qi.Of(need + pillQi)));
            return BreakthroughResult.Success;
        }
        // 子门败：一粒子门丹白吃（全额散归天）＋修为回吐六成（留层）、限次记一、冷却
        var wasted = Qi.Of(pillQi);
        mortal.DissipatePillQi(wasted, pillName);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, wasted);
        }
        var lostStrands = RootNeedOfLayer(mortal, mortal.Layer) * 6 / 10;
        var actualLoss = mortal.GateFailInvestedLoss(lostStrands);
        if (actualLoss > 0)
        {
            var dropped = Qi.Of(actualLoss);
            _wallet.Receive(dropped);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, dropped);
        }
        mortal.SpendSubGateAttempt();
        mortal.SubGateCooldown = subGate.CooldownTicks;
        _events.Add(new SubGateFailed(Tick, mortal.Id,
            _ladder.Realms[mortal.RealmIndex].Name, wasted, mortal.SubGateAttempts));
        return BreakthroughResult.Fail;
    }

}
