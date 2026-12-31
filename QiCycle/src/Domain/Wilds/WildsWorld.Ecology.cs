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
/// 荒野世界 · 生态卷（partial）——野草自生、游兽袭人、猎杀捕栏、栏泽两轨、灵粪改土。
/// </summary>
public sealed partial class WildsWorld
{
    /// <summary>某地野草（地点禀赋；报告与采集用）。</summary>
    public IReadOnlyList<WildsCarrier> HerbsAt(string location)
        => _herbs.Where(h => h.Location == location).ToList();

    /// <summary>某地游兽。</summary>
    public IReadOnlyList<WildsCarrier> BeastsAt(string location)
        => _beasts.Where(b => b.Location == location).ToList();

    /// <summary>
    /// 开兽栏（三章·兽栏·世界局接线）：栏挂聚居地，共享天地钱包——
    /// 栏中吸灵/饲料自天地钱包划出，恒等式并入世界总账（世界 Audit 计入栏四项持有）。
    /// 一世界一栏（照一地一业）；重复开栏返回既有栏。
    /// 规则缺省温养档（荒年底线之上才吸灵——与田争灵时兽先饿）；九拍两轨并轨后世界局
    /// 传 <see cref="BeastPenRules.OxPastoral"/>（灵牛棚：栏容一头、吐纳过手转灵粪）。
    /// </summary>
    public BeastPen OpenBeastPen(string name, string location, BeastPenRules? rules = null)
    {
        if (_pen != null) return _pen;
        _penLocation = location;
        _pen = new BeastPen(rules ?? BeastPenRules.Pastoral, _wallet);
        return _pen;
    }

    /// <summary>
    /// 开鱼泽（捕捉型活兽·灵鱼——九拍两轨并轨）：泽挂聚居地水泽，共享天地钱包——
    /// 鱼群吸灵自钱包 Draw、宰取转人（皆易主），恒等式并入世界总账（Audit 计入鱼群蕴灵）。
    /// 一世界一泽（照一地一业）；重复开泽返回既有泽。
    /// </summary>
    public FishPond OpenFishPond(string name, string location)
    {
        if (_pond != null) return _pond;
        _pond = new FishPond(FishPondRules.Default, _wallet);
        return _pond;
    }

    /// <summary>
    /// 上山寻牛（捕捉型活兽·灵牛——九拍两轨并轨）：灵牛**捕而不杀**、整头入灵牛棚——
    /// 零蕴灵入栏（价值在管道不在身：栏中吐纳 2 缕/息过手转灵粪改土，不蓄于身）；
    /// 坐骑之用（赶路代步）游戏侧机制待接线。栏容一头——满则不再上山（负向抑制）。
    /// 账：零蕴灵随兽入栏（无转移），恒等式分毫不动。
    /// </summary>
    public bool SeekOxIntoPen(Cultivator seeker)
    {
        if (_pen == null || !_mortals.Contains(seeker)) return false;
        if (_pen.Beasts.Count >= _pen.Capacity) return false;   // 栏容一头（满则不再上山）
        _pen.AdmitCaptured(GradeRules.Low, Qi.Zero);
        _events.Add(new BeastCapturedToPen(Tick, seeker.Id, GradeRules.Low, Qi.Zero, false));
        return true;
    }

    /// <summary>
    /// 采一株野草/野生资源（整株易主——一颗一颗，采完就没有；不添一缕）。
    /// <paramref name="subject"/>＝账本科目（缺省「野草」；野生资源传其来路名——采集/采药/安家种本）。
    /// <paramref name="tally"/>＝是否计入野采计数并发采集事件（野生资源生产流传 false——
    /// 「野采野粟」统计只计真野草，矿/药/安家的过手不入野采口径）。
    /// </summary>
    public Qi GatherHerb(WildsCarrier herb, Cultivator gatherer, string subject = "野草", bool tally = true)
    {
        // 荒·一·采【一岁一采】（2026-12-31 拍板）：真采（tally）每人采一株后 12 息冷却——
        // 公地节律防一人竭泽而渔；系统过手（安家种本/野药年采·生成即采 tally=false）不受此律
        if (tally && WildGatherCooldownLeft(gatherer) > 0) return Qi.Zero;
        if (!_herbs.Contains(herb)) return Qi.Zero;
        // 地点禀赋：野草长在哪个地点，就要走到哪个地点采（旧版不分区野草 Location=null 不受限）
        if (herb.Location != null && LocationOf(gatherer) != herb.Location) return Qi.Zero;
        _herbs.Remove(herb);
        var qi = herb.TakeAll();
        if (tally)
        {
            HerbGatheredTotal++;
            HerbGatheredStrandsTotal += qi.Strands;
            gatherer.LastWildGatherTick = Tick;
        }
        if (qi.IsPositive)
        {
            gatherer.Receive(qi);
            _ledger.RecordTransfer(Tick, subject, gatherer.LedgerName, qi);
        }
        if (tally) _events.Add(new WildsHerbGathered(Tick, gatherer.Id, herb.Grade, qi));
        return qi;
    }

    /// <summary>一岁一采剩余冷却息数（0＝可采；未采过恒 0）——表现层友好提示用。</summary>
    public long WildGatherCooldownLeft(Cultivator gatherer)
        => _rules.WildGatherCooldownTicks <= 0 || gatherer.LastWildGatherTick < 0
            ? 0
            : Math.Max(0, _rules.WildGatherCooldownTicks - (Tick - gatherer.LastWildGatherTick));

    /// <summary>
    /// 野粟卖钱（野粟入货品目录）：野采一株野粟整株易主，按含灵折灵晶——
    /// 满 <see cref="GoodCatalog.YeSu"/> 一份（100 缕＝100 灵晶）才成一份「野粟」卖入坊市：
    /// 没长成一份的草不采不卖、计 0 份（野粟货品只从真长成的野草里来，人体余气不折野粟）；
    /// 寄售入仓上架（纯交易场所不持灵晶不现结——货款记在该批货的挂价分配表上，买家成交时全归卖家；
    /// 不铸初值、不添一缕）；整株采下满份之外的余缕留在采草人身上（下次攒够再卖或自用）。
    /// 返回实采灵气、入市单位数与现结灵晶（恒 0，成交时买家付）。
    /// </summary>
    public (Qi Gathered, long Units, int PaidStones) GatherHerbAndSell(ChiefMarket market, WildsCarrier herb,
        Cultivator gatherer)
    {
        var unitQi = GoodCatalog.YeSu.QiPerUnit;
        if (!_herbs.Contains(herb) || herb.Stored.Strands < unitQi) return (Qi.Zero, 0, 0); // 没长成一份＝0：不采不卖
        var gathered = GatherHerb(herb, gatherer);
        var units = gathered.Strands / unitQi;
        if (units <= 0) return (gathered, 0, 0);
        var (sold, paid) = market.SellGoodsOrConsignInUnits(gatherer, units, GoodCatalog.YeSu.Crop);
        return (gathered, sold, paid);
    }

    /// <summary>
    /// 生成带蕴灵的野生资源载体（R1·2026-12-29「劳动产出亦经载体」收口）：野生资源
    /// （野药/野矿/符材/安家补给）不由钱包直付劳动者——天地先生成一株带蕴灵之野载体
    /// （钱包按实折抽取·科目「转账」），待采集整株易主（<see cref="GatherHerb"/>）。
    /// 品阶按蕴灵量定（容量天然容得下）；不掷骰（不改随机流）。钱包不足按实折
    /// （不足一整份由调用方按旧律自处置）；返回 null＝钱包一缕也抽不出。
    /// </summary>
    public WildsCarrier? SpawnWildResource(long strands, string? location, string subject = "野生资源")
    {
        if (strands <= 0) return null;
        var actual = QiIntake.DrawCapped(_wallet, _ledger, Tick, subject, strands, long.MaxValue);
        if (!actual.IsPositive) return null;
        var grade = strands >= 2_000 ? 2 : strands >= 1_000 ? 1 : 0;
        var herb = new WildsCarrier(true, grade, location);
        herb.Grow(actual);
        _herbs.Add(herb);
        return herb;
    }

    /// <summary>
    /// 兽袭指定的人（田·四：冲头鸟的兽不挑最弱——被冲者恒为该地田最多者；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// </summary>
    /// <summary>
    /// 修士主动猎兽（猎户行为——兽在哪个地点就要走到那个地点）：胜负口径与兽袭相同
    /// （人胜吞兽躯、人败身亡）；兽已不在/不同地则不成。返回是否搏杀成功（人还活着）。
    /// </summary>
    public bool HuntBeast(WildsCarrier beast, Cultivator hunter)
    {
        if (!_beasts.Contains(beast) || !_mortals.Contains(hunter)) return false;
        if (beast.Location != null && LocationOf(hunter) != beast.Location) return false;
        AttackTarget(beast, hunter);
        return _mortals.Contains(hunter);
    }

    /// <summary>
    /// 兽栏·捕获入栏（三章·兽栏·世界局接线）：猎户驯服活兽——兽离野**整头入栏**（蕴灵随兽易主，
    /// **不杀不吞**——不走灵符挡兽/聚落互保/阵：是驯服不是搏杀；实力不及整笔不成）。
    /// 栏满不捕（负向抑制）；兽舔之袋落地成本地无主袋（袋律：挂兽身不计时，落地起消散倒计时——
    /// 栏只收活兽不收袋）。账：兽躯蕴灵自「游兽」转入「栏中灵兽」（皆载体持有，恒等式分毫不动）。
    /// </summary>
    public bool CaptureBeast(WildsCarrier beast, Cultivator hunter)
    {
        if (_pen == null || !_beasts.Contains(beast) || !_mortals.Contains(hunter)) return false;
        if (beast.Location != null && LocationOf(hunter) != beast.Location) return false;
        if (_pen.Beasts.Count >= _pen.Capacity) return false;      // 栏满不捕
        if (PowerOf(hunter) < beast.Stored.Strands) return false;  // 驯得服才捕得着
        _beasts.Remove(beast);
        var helper = _rng.NextLong(1, 100) <= 30;                  // 三成是种田好手（灵牛一类——涌现口径）
        _pen.AdmitCaptured(beast.Grade, beast.Stored, helper);
        if (beast.CarriedBag is { } bag)
        {   // 袋随兽到不了栏（栏只收活兽）——落地成无主袋，倒计时重启（照死则袋律）
            _bags.Add(new DeathBag(bag.Owner, beast.Location ?? _penLocation, bag.Stones, bag.Pills,
                bag.PillQi, DeathBagCountdown, bag.LingShi));
            beast.CarriedBag = null;
        }
        _events.Add(new BeastCapturedToPen(Tick, hunter.Id, beast.Grade, beast.Stored, helper));
        return true;
    }

    /// <summary>
    /// 兽栏·改土沉淀（三章·兽栏·世界局接线）：肥池施入药圃——土壤品阶推升一档
    /// （下→中 1000 缕、中→上 2000 缕，上品封顶）。灵肥是转移不是产出：肥池 → 土壤沉淀
    /// （皆载体持有，恒等式不动）；改土把该田种苗上限推升到中/上品（品阶的来路）。
    /// 肥不够/已至上品/栏未开整笔不成（false）。
    /// </summary>
    public bool ImproveSoilWithPen(FarmPlot plot)
    {
        if (_pen == null || !_farms.Contains(plot) || plot.SoilGrade >= 2) return false;
        var cost = plot.SoilGrade == 0
            ? FarmRules.Standard.SoilUpgradeCostToMid
            : FarmRules.Standard.SoilUpgradeCostToHigh;
        if (_pen.FertilizerPool.Strands < cost) return false;
        var applied = _pen.ApplyToSoil(Qi.Of(cost));
        return plot.ImproveSoil(applied);
    }

    /// <summary>
    /// 兽袭指定的人（田·四：冲头鸟的兽不挑最弱——被冲者恒为该地田最多者；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// 功法实效：炼器诀（对兽战力 +25%，至少 +30）· 护山阵（在矿地守阵，兽威 ×75%）；
    /// 聚落互保（地点禀赋：同地最强邻里按比例援护——有人烟的地方兽难逞凶）。
    /// </summary>
    private void AttackTarget(WildsCarrier beast, Cultivator target)
    {
        // 迷雾阵实效（2026-12-28 拍板）：布阵据点的游兽 50% 概率迷失不袭——迷雾遮蔽
        if (HasMistArrayAt(beast.Location) && _rng.NextDouble() < 0.5)
        {
            var fled = beast.TakeAll();
            if (fled.IsPositive)
            {
                _wallet.Receive(fled);
                _ledger.RecordDeposit(Tick, $"妖兽{beast.Grade}阶（迷雾阵迷失）", fled);
            }
            _beasts.Remove(beast);
            beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
            return;
        }
        // 灵符挡兽（自动触发——消耗品做功归天）：被袭者身上有符则符化轰退，兽遁走（蕴灵归天）、人无伤无战利品
        if (BurnWardTalisman(target, "挡兽") != null)
        {
            var fled = beast.TakeAll();
            if (beast.CarriedBag is { } bag)
            {   // 袋随兽遁——无人拾起即消散归天（一物不凭空消失，一缕不灭）
                fled += Qi.Of(bag.Stones * StoneSealedQi + bag.PillQi + bag.LingShi * LingShiSealedQi);
                beast.CarriedBag = null;
            }
            if (fled.IsPositive)
            {
                _wallet.Receive(fled);
                _ledger.RecordDeposit(Tick, $"妖兽{beast.Grade}阶（被符轰退）", fled);
            }
            _beasts.Remove(beast);
            beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
            return;
        }
        var targetPower = PowerOf(target);
        var beastPower = beast.Stored.Strands;
        if (HasSanCaiArrayAt(beast.Location))
            beastPower = beastPower * 50 / 100; // 三才防御阵实效：守地兽威 ×50%（2026-12-28 拍板·高阶守阵——天/地/人三才旗位合围；同地三才优先计效）
        else if (HasGuardArrayAt(beast.Location))
            beastPower = beastPower * 75 / 100; // 护山阵实效：守地兽威 ×75%（布阵落成——任何地方可布）
        if (beast.Location != null && SiteOf(beast.Location) is { SettlementAidPercent: > 0 } site)
        {
            long strongestAlly = 0;
            foreach (var ally in _mortals)
            {
                if (ReferenceEquals(ally, target) || LocationOf(ally) != beast.Location) continue;
                strongestAlly = Math.Max(strongestAlly, PowerOf(ally));
            }
            targetPower += strongestAlly * site.SettlementAidPercent / 100; // 聚落互保
        }
        if (targetPower >= beastPower)
        {
            // 人胜兽亡：兽躯蕴灵易主为人——**杀兽即吞（当场进入炼化·修炼中）**；
            // 蕴藏期间不计战力；高段修士吞低阶妖兽按层段折扣吸收，折掉的当场散佚归天。
            var loot = beast.TakeAll();
            _beasts.Remove(beast);
            BeastsSlainTotal++;
            // 兽段对齐（2026-12-26 拍板）：杀兽即分解——按兽段出掉落表（皮/血/肉/筋/妖丹TN）。
            // 材料**自兽躯蕴灵里易主**（不是自钱包另出——兽躯蕴灵本就是掉落合计，一缕不多）：
            // killer.Receive 材料含灵气，吞的是余数（loot−材料）；账分毫不差。
            var dropStrands = LootBeastDrops(beast, target, loot);
            var afterDrops = Qi.Of(Math.Max(0, loot.Strands - dropStrands));
            // 万魂幡：猎兽摄魂——幡主从兽躯残灵中截取一魂入幡（不增一缕）
            var soulCarrier = CaptureSoulIfBanner(target, $"妖兽T{beast.SpeciesTier}阶", afterDrops);
            var afterSoul = Qi.Of(afterDrops.Strands - soulCarrier.Strands);
            var (ingested, wastedLoot) = target.Absorb(afterSoul, _cultRules.BeastLootDigestTicks, _cultRules.TierDiscountPercent);
            _ledger.RecordTransfer(Tick, "游兽", target.LedgerName, loot);
            if (wastedLoot.IsPositive)
            {
                _wallet.Receive(wastedLoot);
                _ledger.RecordDeposit(Tick, target.LedgerName, wastedLoot);
            }
            // 死则袋律：兽舔袋——毙兽者连袋尽得（袋挂兽身不计时）
            if (beast.CarriedBag is { } bag)
            {
                if (bag.Stones > 0) target.ReceiveStones(bag.Stones);
                if (bag.LingShi > 0) target.ReceiveLingShi(bag.LingShi);
                foreach (var p in bag.Pills) target.ReceivePill(p);
                beast.CarriedBag = null;
                _events.Add(new DeathBagTaken(Tick, target.Id, bag.Owner, bag.Stones, bag.Pills.Count, bag.LingShi));
            }
            _events.Add(new WildsBeastSlain(Tick, target.Id, beast.Grade, loot));
        }
        else
        {
            // 防具保命（2026-12-28 拍板·器-防具位）：兽袭战败——甲/盾护主，不走死律。
            //  • 黑精盾：盾挡兽扑——人袋两全（兽遁走如被符轰退·蕴灵归天）；盾耗自身蕴灵 1/3
            //    （挡三而碎——耗损之灵做功归天，不是被吸收）
            //  • 银罡甲（无盾）：破财免灾——失袋保命（兽舔走储物袋如死律），人重伤遁走
            var shield = target.Pills.FirstOrDefault(p => p.Name == CraftCatalog.ShieldName);
            if (shield != null)
            {
                var fled = beast.TakeAll();
                if (beast.CarriedBag is { } fbag)
                {   // 袋随兽遁——无人拾起即消散归天（一物不凭空消失，一缕不灭）
                    fled += Qi.Of(fbag.Stones * StoneSealedQi + fbag.PillQi + fbag.LingShi * LingShiSealedQi);
                    beast.CarriedBag = null;
                }
                if (fled.IsPositive)
                {
                    _wallet.Receive(fled);
                    _ledger.RecordDeposit(Tick, $"妖兽{beast.Grade}阶（被{CraftCatalog.ShieldName}挡退）", fled);
                }
                _beasts.Remove(beast);
                beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
                var worn = GoodCatalog.QiFor(CraftCatalog.ShieldName, 1) / 3; // 盾耗 1/3——挡三而碎
                var dissipated = Qi.Of(Math.Min(worn, shield.Qi.Strands));
                target.TakePill(shield);
                if (dissipated.IsPositive)
                {
                    _wallet.Receive(dissipated);
                    _ledger.RecordDeposit(Tick, $"{CraftCatalog.ShieldName}（挡兽耗损）", dissipated);
                }
                if (shield.Qi.Strands > worn)
                    target.ReceivePill(shield with { Qi = Qi.Of(shield.Qi.Strands - worn) }); // 盾裂未碎——弱盾续用
                _events.Add(new WildsArmorSaved(Tick, target.Id, CraftCatalog.ShieldName, "兽袭"));
                return;
            }
            var armor = target.Pills.FirstOrDefault(p => p.Name == CraftCatalog.ArmorName);
            if (armor != null)
            {
                // 失袋保命：stones/pills 入袋挂兽身（同死则袋律·并袋不灭——一物不凭空消失），
                // 人带随身灵气与修为重伤遁走（不挂）——甲护人周全，甲身随人（不入袋）
                var armorStones = target.TakeStones();
                var armorLingShi = target.TakeLingShi();
                var armorPills = target.Pills.Where(p => p.Name != CraftCatalog.ArmorName).ToList();
                foreach (var p in armorPills) target.TakePill(p);
                var old = beast.CarriedBag;
                var mergedStones = (old?.Stones ?? 0) + armorStones;
                var mergedPills = new List<Pill>(old?.Pills ?? Array.Empty<Pill>());
                mergedPills.AddRange(armorPills);
                beast.CarriedBag = new DeathBag(old?.Owner ?? target.Id, "", mergedStones, mergedPills,
                    (old?.PillQi ?? 0) + armorPills.Sum(p => p.Qi.Strands), int.MaxValue,
                    (old?.LingShi ?? 0) + armorLingShi);
                _events.Add(new DeathBagLicked(Tick, target.Id, armorStones, armorPills.Count, armorLingShi));
                _events.Add(new WildsArmorSaved(Tick, target.Id, CraftCatalog.ArmorName, "兽袭"));
                beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
                return;
            }
            var escape = target.Pills.FirstOrDefault(p => p.Name == CraftCatalog.EscapeTalismanName);
            if (escape != null)
            {
                // 土遁符遁走（2026-12-28 拍板「土遁符需要——这样打不赢的局，不会死」）：打不赢的最后活路——
                // 符自焚做功归天、人弃袋遁地脱身（袋挂兽身同死律·并袋不灭），人不死、随身灵气修为带走；
                // 兽得袋饱食（冷却重置）——遁走不是胜，是不死（兽袭/主动猎兽败皆此律·决斗是约战不适用）。
                target.TakePill(escape);
                var escapeBurned = escape.Qi;
                if (escapeBurned.IsPositive)
                {
                    _wallet.Receive(escapeBurned);
                    _ledger.RecordDeposit(Tick, $"{CraftCatalog.EscapeTalismanName}（遁走做功归天）", escapeBurned);
                }
                var escapeStones = target.TakeStones();
                var escapeLingShi = target.TakeLingShi();
                var escapePills = target.Pills.ToList();
                foreach (var p in escapePills) target.TakePill(p);
                var escapeOld = beast.CarriedBag;
                var escapeMergedStones = (escapeOld?.Stones ?? 0) + escapeStones;
                var escapeMergedPills = new List<Pill>(escapeOld?.Pills ?? Array.Empty<Pill>());
                escapeMergedPills.AddRange(escapePills);
                beast.CarriedBag = new DeathBag(escapeOld?.Owner ?? target.Id, "", escapeMergedStones, escapeMergedPills,
                    (escapeOld?.PillQi ?? 0) + escapePills.Sum(p => p.Qi.Strands), int.MaxValue,
                    (escapeOld?.LingShi ?? 0) + escapeLingShi);
                _events.Add(new DeathBagLicked(Tick, target.Id, escapeStones, escapePills.Count, escapeLingShi));
                _events.Add(new TalismanUsed(Tick, target.Id, CraftCatalog.EscapeTalismanName, escapeBurned, "遁走"));
                _events.Add(new WildsArmorSaved(Tick, target.Id, CraftCatalog.EscapeTalismanName, "兽袭"));
                beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
                return;
            }
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包；
            // 随身实物入储物袋**被兽舔走**（袋挂兽身不计时——毙兽者连袋尽得）
            var eaten = target.TakeAll();
            var stonesLeft = target.TakeStones();
            var devouredLingShi = target.TakeLingShi();
            var pillsLeft = target.Pills.ToList();
            foreach (var p in pillsLeft) target.TakePill(p);
            _mortals.Remove(target);
            foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(target); // 市·六：人殁单消
            DevouredTotal++;
            _homeOf.Remove(target.Id.Serial);
            // 田·三：被兽噬亦人死田荒（佃约随人消散）——名分不随死者滞留
            foreach (var plot in _farms)
            {
                plot.RevertIfHolder(target.Id);
                plot.ClearTenantIf(target.Id);
            }
            var room = Math.Max(0, beast.Cap.Strands - beast.Stored.Strands);
            var absorbed = Math.Min(eaten.Strands, room);
            if (absorbed > 0)
            {
                beast.Grow(Qi.Of(absorbed));
                _ledger.RecordTransfer(Tick, target.LedgerName, "游兽", Qi.Of(absorbed));
            }
            var overflow = Qi.Of(eaten.Strands - absorbed);
            if (overflow.IsPositive)
            {
                _wallet.Receive(overflow);
                _ledger.RecordDeposit(Tick, target.LedgerName, overflow);
            }
            if (stonesLeft > 0 || devouredLingShi > 0 || pillsLeft.Count > 0)
            {
                // 死则袋律：袋挂兽身——兽已有袋则**并袋**（旧袋内容不灭——一物不凭空消失）
                var old = beast.CarriedBag;
                var mergedStones = (old?.Stones ?? 0) + stonesLeft;
                var mergedPills = new List<Pill>(old?.Pills ?? Array.Empty<Pill>());
                mergedPills.AddRange(pillsLeft);
                beast.CarriedBag = new DeathBag(old?.Owner ?? target.Id, "", mergedStones, mergedPills,
                    (old?.PillQi ?? 0) + pillsLeft.Sum(p => p.Qi.Strands), int.MaxValue,
                    (old?.LingShi ?? 0) + devouredLingShi);
                _events.Add(new DeathBagLicked(Tick, target.Id, stonesLeft, pillsLeft.Count, devouredLingShi));
            }
            _events.Add(new WildsCultivatorDevoured(Tick, target.Id, beast.Grade, Qi.Of(absorbed), overflow, stonesLeft,
                (int)(target.AgeInTicks / 12), target.RealmIndex, target.Layer));
        }
        beast.AttackCooldown = _rules.BeastAttackCooldownTicks; // 袭后饱食冷却
    }

    /// <summary>
    /// 野药守护兽（门丹主药野外难得·妖兽守护套路）：采药人（Tier≥1·已开脉）采到野生灵药时
    /// 召来一头对应级守护兽（tier3 药→铁背猪档 / tier4 药→蛟龙档），蕴灵随采药人实力浮动——
    /// 杀之得兽躯蕴灵大补，打不过则身死药失（负向调节即正向门）。新人无修为不引兽（防开局团灭）。
    /// </summary>
    public void SummonWildHerbGuardian(Cultivator gatherer, int herbTier)
    {
        if (!_mortals.Contains(gatherer)) return;
        var loc = LocationOf(gatherer);
        if (loc == null) return;
        var grade = herbTier >= 4 ? 2 : 1;                       // T4 药→蛟龙档 / T3 药→铁背猪档
        var beast = new WildsCarrier(false, grade, loc, speciesTier: herbTier >= 4 ? 4 : 3);
        var power = Math.Max(30, StrengthOf(gatherer) * (80 + (int)(_rng.NextLong(0, 41))) / 100);
        BeastArrives(beast, Qi.Min(Qi.Of(power), _wallet.Balance), openingWave: false);
        beast.HuntTarget = gatherer.Id;                          // 守护者认贼——直冲采药人
        _events.Add(new WildsBeastArrived(Tick, beast.Grade, beast.Stored, false));
    }

    private void BeastArrives(WildsCarrier beast, Qi qi, bool openingWave)
    {
        var actual = QiIntake.DrawCapped(_wallet, _ledger, Tick, "游兽", qi.Strands, long.MaxValue);
        if (actual.IsPositive) beast.Grow(actual);
        _beasts.Add(beast);
        beast.AttackCooldown = 1; // 荒·二：兽至一息窥地——初至不袭、次息方动（否则互保之地兽到即死于自卫，猎户永不见活兽）
        _events.Add(new WildsBeastArrived(Tick, beast.Grade, actual, openingWave));
    }

    /// <summary>
    /// 杀兽即分解（2026-12-26 拍板·兽段对齐并轨）：按兽段掷出的物种掉落表，
    /// 非概率掉落**必出**、概率掉落（妖丹TN）按 20% 掷——材料自 <paramref name="loot"/>（兽躯蕴灵）
    /// **易主**入毙兽者随身（皮/血/肉/筋/妖丹——供器师画符炼器/丹师炼妖丹线）。
    /// 返回实际易主含灵气（缕）——兽躯蕴灵扣此余数再走「杀兽即吞」（兽躯蕴灵≥掉落合计的余数照吞）。
    /// 材料≥兽躯（饿兽 3 缕皮包骨）则按实拆——有几缕给几缕，不透支。
    /// SpeciesTier 未挂（0＝抽象游兽旧线）则不出料，返回 0（并轨前的旧行为）。
    /// </summary>
    private long LootBeastDrops(WildsCarrier beast, Cultivator killer, Qi loot)
    {
        if (beast.SpeciesTier <= 0) return 0; // 旧线：抽象游兽无分解表
        var species = BeastCatalog.SpeciesOfTier(beast.SpeciesTier, (int)_rng.NextLong(0, 1_000_000));
        if (species == null) return 0;
        long budget = loot.Strands; // 兽躯现有蕴灵＝材料透支的上限（饿兽皮包骨按实拆）
        long total = 0;
        foreach (var drop in species.Drops)
        {
            if (drop.Chance && _rng.NextLong(1, 100) > 20) continue; // 概率位 20%
            var full = GoodCatalog.QiFor(drop.Crop, drop.Units);
            var give = Math.Min(full, budget);          // 材料自兽躯易主——不够整份就按实折（余气归吞线）
            if (give <= 0) break;
            killer.Receive(Qi.Of(give));
            budget -= give;
            total += give;
        }
        return total;
    }

    /// <summary>
    /// 兽袭当前最弱的人。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵（凶性）。
    /// 兽越强，人越必须修炼——这条威胁就是修炼与功法需求（后续规则）的引擎。
    /// </summary>
    private void AttackWeakest(WildsCarrier beast, bool localScope)
    {
        Cultivator? weakest = null;
        long weakestPower = long.MaxValue;
        foreach (var m in _mortals)
        {
            if (localScope && LocationOf(m) != beast.Location) continue; // 地点口径：兽只袭本地人
            var power = PowerOf(m);
            if (power < weakestPower)
            {
                weakestPower = power;
                weakest = m;
            }
        }
        if (weakest == null) return;
        AttackTarget(beast, weakest);
    }

    private void SlowIntake(WildsCarrier herb, long microPerTick)
    {
        var want = herb.AccumulateIntake(microPerTick);
        var give = QiIntake.DrawCapped(_wallet, _ledger, Tick, "野草",
            want, herb.Cap.Strands - herb.Stored.Strands);
        if (give.IsPositive) herb.Grow(give);
    }

    /// <summary>野外品阶分布：下品为主，中品渐少，上品偶见（70% / 25% / 5%）。</summary>
    private int RollWildGrade()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 70 ? 0 : roll <= 95 ? 1 : 2;
    }

    /// <summary>
    /// 游兽段位骰（2026-12-26 拍板·兽段对齐）：T1 荒狼为主，T2/T3/T4 渐稀——
    /// 80% / 12% / 6% / 2%（温世档：凶兽稀少，人口磨盘不因强兽加压）。
    /// 掷出的段挂兽身（SpeciesTier），杀兽分解按段出料（<see cref="LootBeastDrops"/>）。
    /// </summary>
    internal int RollBeastTier()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 80 ? 1 : roll <= 92 ? 2 : roll <= 98 ? 3 : 4;
    }

}
