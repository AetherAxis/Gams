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
/// 荒野世界 · 社会卷（partial）——实力、决斗、拦路劫、占有夺田雇佃、附庸、死亡袋律。
/// </summary>
public sealed partial class WildsWorld
{
    /// <summary>护山阵的悟者：持灵晶最多的幸存者（灵晶最悬的人——矿上死人他最疼；灵石按 100:1 折支付力）。</summary>
    private Cultivator? RichestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.LiquidStones).First();

    /// <summary>炼器诀的悟者：实力最强的幸存者（兽杀了同类——扛事的人找武器）。</summary>
    private Cultivator? StrongestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.Qi.Strands + m.Invested.Strands).First();

    /// <summary>某地田最多者（田·四事实首领——无权柄只带兽冲风险；无持有者之地返回 null）。</summary>
    public Cultivator? TopHolderOf(string location)
    {
        Cultivator? top = null;
        var topCount = 0;
        var counts = new Dictionary<CultivatorId, int>();
        foreach (var f in _farms)
        {
            if (f.Location != location || f.Holder is not { } h) continue;
            counts[h] = counts.TryGetValue(h, out var c) ? c + 1 : 1;
        }
        foreach (var (id, count) in counts)
        {
            if (count <= topCount) continue;
            topCount = count;
            top = _mortals.FirstOrDefault(m => m.Id == id);
        }
        return top;
    }

    /// <summary>
    /// 田·二：夺田——同地点挑战在位持有者，**实力高者胜**（无骰）。
    /// **夺产不夺命**：败者失田，人无恙、灵气分毫不动；**连株带苗带佃约**随田走；
    /// 同田冷却内不可再夺（整笔不成）。
    /// </summary>
    public bool SeizeLand(FarmPlot plot, Cultivator challenger)
    {
        if (plot.Holder is not { } holder) return SeizeFree(plot, challenger); // 无主田谈不上夺——直接占
        if (holder == challenger.Id) return false;
        var inPower = _mortals.FirstOrDefault(m => m.Id == holder);
        if (inPower == null) return SeizeFree(plot, challenger); // 持有者已不在册——田归先到者
        var challengerPower = PowerOf(challenger);
        var holderPower = PowerOf(inPower);
        var winner = challengerPower >= holderPower ? challenger : inPower; // 实力高者胜（无骰）
        if (winner == challenger)
        {
            if (!plot.Seize(challenger.Id, Tick)) return false; // 同田冷却——整笔不成
        }
        else if (_rng != null)
        {
            // 在位者守擂成功——名分不动（夺产不夺命：挑战者无伤，只是夺不走）
        }
        return winner == challenger;
    }

    private bool SeizeFree(FarmPlot plot, Cultivator challenger) => false; // 无主田走 Plant 即占

    /// <summary>实力（决斗/夺田口径）：灵气＋修为＋凡体血气——蕴藏药力不计（未化等于没有）；
    /// **锁灵期（绘符代价）随身灵气不计**（类受伤——气锁在脉里御使不动，只剩修为底子＋凡体血气）。</summary>
    private long PowerOf(Cultivator m)
    {
        var basePower = (m.QiLockedUntil > Tick ? 0 : m.Qi.Strands) + m.Invested.Strands + m.BloodPower;
        // 武装加成（2026-12-26 拍板「根据修士自身武装的情况——促攻符/攻装产业·螺旋上升」）：
        // 持仙剑按品阶加成 25%＋5%×grade——铁剑T0 25%／青锋T1 30%／玄铁T2 35%／灵纹T3 40%／五霞T4 45%
        // （2026-12-28 拍板「五霞剑需要」扩谱＋同日「加一个铁剑，增加凡人打妖兽的能力」补第 0 阶·
        // 剑是攻击之器·力从器出——凡人也吃剑阶加成：门前 C 路的安全投资）；
        // 持灵符每张 +5%（符是消耗性爆发的底牌·至多五张）。
        // 未武装者＝裸实力——武装差距就是战力差距，促买卖（买剑买符＝买战力）。
        var sword = m.Pills.Where(p => GoodCatalog.Of(p.Name).Family == "仙剑")
            .OrderByDescending(p => p.Grade).FirstOrDefault();
        if (sword != null) basePower += basePower * (25 + sword.Grade * 5) / 100;
        var talismans = m.Pills.Count(p => CraftCatalog.IsTalisman(p.Name));
        basePower += talismans * m.Qi.Strands * 5 / 100;
        return basePower;
    }

    /// <summary>公开实力读数（劫修挑目标/测试用——同一 PowerOf 口径）。</summary>
    public long StrengthOf(Cultivator m) => PowerOf(m);

    /// <summary>拦路劫防守实力（公开读数——劫修挑「吃得下」的目标用）：苦主随身实力＋附庸互保三成。</summary>
    public long RobberyDefenseOf(Cultivator victim) => PowerOf(victim) + GuardAlliancePowerOf(victim);

    /// <summary>
    /// 田·五：雇佃——持有者雇人耕种（佃不掏本钱，收成佃五主五；佃约随田走）。
    /// </summary>
    public bool HireTenant(FarmPlot plot, Cultivator holder, Cultivator tenant)
        => plot.HireTenant(holder.Id, tenant.Id);

    /// <summary>
    /// 决斗（赌身家）：同地点任何两人可斗——**实力高者胜、败者身亡，随身尽归胜者**
    /// （灵气＋修为＋灵晶＋功法＋**名下田**——实物不经袋直拿；决斗是夺田的致死升级版：
    /// 夺不走田，就把命押上全拿走）。无骰无冷却；败者名下田随胜者走（不归无主池——田·三的例外）。
    /// </summary>
    public DuelSettled Duel(Cultivator a, Cultivator b)
    {
        if (a.Id == b.Id) throw new InvalidOperationException("不可自斗");
        if (!_mortals.Contains(a) || !_mortals.Contains(b)) throw new InvalidOperationException("荒野无此人");
        var pa = PowerOf(a);
        var pb = PowerOf(b);
        var winner = pa >= pb ? a : b; // 实力高者胜（无骰）
        var loser = winner == a ? b : a;

        var totalSpoils = loser.TakeAll();      // 随身灵气＋修为＋蕴藏＋幡中残灵——尽归胜者
        var spoilsStones = loser.TakeStones(); // 灵晶实物直拿（不经袋）
        var spoilsLingShi = loser.TakeLingShi(); // 灵石实物直拿（不经袋——随身尽归胜者·2026-12-28 灵石实物化）
        var spoilsPills = loser.Pills.ToList(); // 丹药实物直拿（不经袋——随身尽归胜者）
        foreach (var p in spoilsPills) loser.TakePill(p);
        _mortals.Remove(loser);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(loser); // 市·六：人殁单消
        _homeOf.Remove(loser.Id.Serial);
        ReleaseVassalLinks(loser); // 社·附庸：败者之约随人灭（主亡自散/自身之约清）
        DuelsTotal++;
        // 摄魂符护魂（2026-12-28 拍板·功能符）：败者身怀摄魂符则符自焚护魂——残灵有守不得入幡
        // （符灵做功归天、不随胜者；不增一缕，只是幡摄不着）
        var guard = spoilsPills.FirstOrDefault(p => p.Name == SoulRules.GuardTalismanName);
        Qi soulCarrier;
        if (guard != null)
        {
            spoilsPills.Remove(guard); // 符自焚——不随胜者
            _wallet.Receive(guard.Qi);
            _ledger.RecordDeposit(Tick, $"{loser.LedgerName}（摄魂符护魂）", guard.Qi);
            _events.Add(new TalismanUsed(Tick, loser.Id, SoulRules.GuardTalismanName, guard.Qi, "护魂"));
            soulCarrier = Qi.Of(0);
        }
        else
        {
            // 万魂幡：杀人摄魂——幡主从败者残灵中截取一魂入幡（不增一缕，只在亡者与幡之间易主）
            soulCarrier = CaptureSoulIfBanner(winner, loser.LedgerName, totalSpoils);
        }
        var spoils = Qi.Of(totalSpoils.Strands - soulCarrier.Strands);
        if (spoils.IsPositive) winner.Receive(spoils);
        if (spoilsStones > 0) winner.ReceiveStones(spoilsStones);
        if (spoilsLingShi > 0) winner.ReceiveLingShi(spoilsLingShi);
        foreach (var p in spoilsPills) winner.ReceivePill(p); // 丹易主——随身尽归胜者
        foreach (var name in loser.Manuals.ToList()) winner.LearnManual(name); // 功法随胜者（名分随手走）
        if (totalSpoils.IsPositive) _ledger.RecordTransfer(Tick, loser.LedgerName, winner.LedgerName, totalSpoils);

        // 田·三的例外：败者名下田随胜者走（不归无主池）；佃约随田（新主可续可换）
        foreach (var plot in _farms) plot.TransferIfHolder(loser.Id, winner.Id);

        var settled = new DuelSettled(Tick, LocationOf(winner) ?? "", a.Id, b.Id, winner.Id, loser.Id, spoils, spoilsStones,
            (int)(loser.AgeInTicks / 12), loser.RealmIndex, loser.Layer);
        _events.Add(settled);
        return settled;
    }

    /// <summary>
    /// 劫修·拦路劫袋（2026-12-24 拍板「买卖东西时，有概率触发劫修事件；干掉了可以抢储物袋；
    /// 劫修继续提升修为继续干」）：同地点/任意地点的劫修与刚成交的买卖人火并——
    /// **实力高者胜**（灵气＋修为＋凡体血气，无骰）；败者身死，**只抢储物袋**（随身灵晶/丹药），
    /// 不夺功法、不夺田、不吸修为：败者灵气修为照常归还天地钱包；胜者当场拾走败者落地的储物袋。
    /// 劫修或苦主殁后由各自席位补人；劫修胜了继续修炼、继续劫，败了苦主拿走劫修袋。
    /// </summary>
    public RobberyResult Ambush(Cultivator robber, Cultivator victim)
    {
        if (robber.Id == victim.Id) return RobberyResult.None;
        if (!_mortals.Contains(robber) || !_mortals.Contains(victim)) return RobberyResult.None;
        // 灵符挡劫（自动触发——消耗品做功归天）：苦主身上有符则劫修空手而退，人袋两全
        if (BurnWardTalisman(victim, "挡劫") != null)
        {
            _events.Add(new RobberyResolved(Tick, robber.Id, victim.Id, LocationOf(victim) ?? "", false, 0, 0, true));
            return new RobberyResult(true, false, 0, 0) { Warded = true };
        }
        var robberPower = PowerOf(robber);
        var victimPower = PowerOf(victim) + GuardAlliancePowerOf(victim); // 社·附庸：人祸互保——同地主/附庸三成实力入苦主一侧
        var robberWins = robberPower >= victimPower;
        // 防具保命（2026-12-28 拍板·器-防具位）：劫遇战败持甲持盾者命在——袋照失
        // （盾护扑击不护夺袋——劫修夺袋如常），不走 PassAway（重伤遁走·灵气修为随身带走）
        if (robberWins)
        {
            var armor = victim.Pills.FirstOrDefault(p =>
                p.Name is CraftCatalog.ArmorName or CraftCatalog.ShieldName);
            var escape = armor == null
                ? victim.Pills.FirstOrDefault(p => p.Name == CraftCatalog.EscapeTalismanName) : null;
            if (armor != null || escape != null)
            {
                var locSaved = LocationOf(victim) ?? "";
                if (escape != null)
                {
                    // 土遁符遁走（2026-12-28 拍板「打不赢的局，不会死」）：劫遇也保命——符自焚做功归天
                    // （遭遇战可遁·决斗是约战不适用）；袋照失（劫修夺袋如常），人重伤遁走不走 PassAway
                    victim.TakePill(escape);
                    var escapeBurned = escape.Qi;
                    if (escapeBurned.IsPositive)
                    {
                        _wallet.Receive(escapeBurned);
                        _ledger.RecordDeposit(Tick, $"{CraftCatalog.EscapeTalismanName}（遁走做功归天）", escapeBurned);
                    }
                    _events.Add(new TalismanUsed(Tick, victim.Id, CraftCatalog.EscapeTalismanName, escapeBurned, "遁走"));
                }
                // 袋照失：随身实物打包袋落（同死则袋律——不走 PassAway，人带灵气修为遁走）；
                // 甲盾护身随人（不入袋——防具是穿在身上的）
                var stonesLeft = victim.TakeStones();
                var lingShiLeft = victim.TakeLingShi();
                var pillsLeft = victim.Pills
                    .Where(p => p.Name is not (CraftCatalog.ArmorName or CraftCatalog.ShieldName or CraftCatalog.EscapeTalismanName)).ToList();
                foreach (var p in pillsLeft) victim.TakePill(p);
                var lootStonesSaved = stonesLeft;
                var lootPillsSaved = pillsLeft.Count;
                if (stonesLeft > 0 || lingShiLeft > 0 || pillsLeft.Count > 0)
                {
                    long pillQi = 0;
                    foreach (var p in pillsLeft) pillQi += p.Qi.Strands;
                    var savedBag = new DeathBag(victim.Id, locSaved, stonesLeft, pillsLeft, pillQi, DeathBagCountdown, lingShiLeft);
                    _bags.Add(savedBag);
                    _events.Add(new DeathBagDropped(Tick, victim.Id, locSaved, stonesLeft, pillsLeft.Count, lingShiLeft));
                    TakeBag(savedBag, robber); // 劫修当场拾走
                }
                _events.Add(new WildsArmorSaved(Tick, victim.Id, (armor ?? escape)!.Name, "劫"));
                _events.Add(new RobberyResolved(Tick, robber.Id, victim.Id, locSaved, true, lootStonesSaved, lootPillsSaved));
                return new RobberyResult(true, true, lootStonesSaved, lootPillsSaved) { SavedByArmor = true };
            }
        }
        var winner = robberWins ? robber : victim;
        var loser = robberWins ? victim : robber;
        var loc = LocationOf(loser) ?? "";
        PassAway(loser, "劫杀", winner);
        var bag = _bags.FirstOrDefault(b => b.Owner == loser.Id && b.Location == loc);
        var lootStones = 0;
        var lootPills = 0;
        if (bag != null)
        {
            lootStones = bag.Stones;
            lootPills = bag.Pills.Count;
            TakeBag(bag, winner);
        }
        _events.Add(new RobberyResolved(Tick, robber.Id, victim.Id, loc, robberWins, lootStones, lootPills));
        return new RobberyResult(true, robberWins, lootStones, lootPills);
    }

    // ── 社·附庸（2026-12-24 自主拍板「直接全部干完」）──────────────────────────

    /// <summary>某人的主（未投靠返回 null）。</summary>
    public Cultivator? LiegeOf(Cultivator vassal)
        => _liegeOf.TryGetValue(vassal.Id.Serial, out var liegeSerial)
            ? _mortals.FirstOrDefault(m => m.Id.Serial == liegeSerial)
            : null;

    /// <summary>某人的全体直接附庸（非传递——附庸的附庸不算）。</summary>
    public IReadOnlyList<Cultivator> VassalsOf(Cultivator liege)
        => _liegeOf.Where(kv => kv.Value == liege.Id.Serial)
            .Select(kv => _mortals.FirstOrDefault(m => m.Id.Serial == kv.Key))
            .Where(m => m != null).Cast<Cultivator>().ToList();

    /// <summary>
    /// 附庸·投靠（自愿）：同地修士投一主——一人一主（已投者整笔不成）、链各连各、
    /// 不互投（A 已投 B，B 不可反投 A）。名分私契：零对价零仪式，不立册不入账。
    /// </summary>
    public bool SwearVassal(Cultivator vassal, Cultivator liege)
    {
        if (vassal.Id == liege.Id) return false;
        if (!_mortals.Contains(vassal) || !_mortals.Contains(liege)) return false;
        if (_liegeOf.ContainsKey(vassal.Id.Serial)) return false;                    // 一人一主
        if (_liegeOf.TryGetValue(liege.Id.Serial, out var liegesLiege) && liegesLiege == vassal.Id.Serial)
            return false;                                                            // 不互投
        _liegeOf[vassal.Id.Serial] = liege.Id.Serial;
        _events.Add(new VassalSworn(Tick, vassal.Id, liege.Id));
        return true;
    }

    /// <summary>附庸·请辞（去留自由——名分不锁人）：零残留，主无追索。</summary>
    public bool LeaveLiege(Cultivator vassal)
        => _liegeOf.Remove(vassal.Id.Serial);

    /// <summary>
    /// 附庸·岁贡（每年岁首行一次）：身家一成取整点对点移灵晶（枚数账——只移不增；身家按支付力计，
    /// 灵石 100:1 折入——破石随时可为付）；身家不足 <see cref="VassalRules.PoorTributeExemptStones"/>
    /// 灵晶免贡（穷附庸不掏）。主殁的约已随主散，不会走到这里。
    /// </summary>
    public int CollectVassalTributes()
    {
        var total = 0;
        foreach (var (vassalSerial, liegeSerial) in _liegeOf.ToList())
        {
            var vassal = _mortals.FirstOrDefault(m => m.Id.Serial == vassalSerial);
            var liege = _mortals.FirstOrDefault(m => m.Id.Serial == liegeSerial);
            if (vassal == null || liege == null)
            {
                _liegeOf.Remove(vassalSerial); // 约中有人已殁——散约（主亡自散/附庸身死）
                continue;
            }
            if (vassal.LiquidStones < VassalRules.PoorTributeExemptStones) continue; // 免贡
            var tribute = Math.Min(
                vassal.LiquidStones * VassalRules.TributePercent / 100,
                VassalRules.TributeCapStones);                             // 单附庸封顶（保护费口径·防财富单向泵入田主）
            if (tribute <= 0) continue;
            vassal.SpendStones(tribute);
            liege.ReceiveStones(tribute);
            total += tribute;
            _events.Add(new VassalTributePaid(Tick, vassal.Id, liege.Id, tribute));
        }
        return total;
    }

    /// <summary>──────── 三社义仓（R3·2026-12-29 下沉——原世界局 ProcessFactions 的规则体归领域，
    /// 应用层只挑时机（岁首）与名单（席位映射）；灵晶枚数账点对点只移不增，与岁贡同律不入流水）────────</summary>

    /// <summary>
    /// 义仓会费【流通律】：富余成员纳「流水基线＋身家一成」——不设封顶，但留底
    /// （<see cref="FactionRules.DueFloor"/>）不夺活命本钱。会费 pot 由调用方当年全额回流
    /// （悬赏→周济）——义仓无账外库、不留隔年陈账。返回实收会费（灵晶枚数）。
    /// </summary>
    public long CollectFactionDues(IReadOnlyList<Cultivator> members, FactionRules rules)
    {
        long pot = 0;
        foreach (var m in members)
        {
            if (m.LiquidStones < rules.DueFloor) continue;
            var due = rules.DueBase + (m.LiquidStones - rules.DueFloor) * rules.DueRatePercent / 100;
            due = Math.Min(due, m.LiquidStones - rules.DueFloor);
            if (due <= 0) continue;
            m.SpendStones(due);
            pot += due;
        }
        return pot;
    }

    /// <summary>
    /// 猎妖除患悬赏（先于周济发）：本年每毙一头 <paramref name="pendingKills"/>＝未兑猎功
    /// （功劳簿由应用层维护·跨年累计不清零——赏钱总会发到），每人每年至多
    /// <see cref="FactionRules.BountyHeadsPerYear"/> 头、出自会费 pot（点对点，无账外库）。
    /// 兑付次序：功劳多者先（并列按编年）。返回（实发赏金 · 兑出头数 · 剩余 pot）。
    /// </summary>
    public (long Paid, int Heads, long PotRemaining) RedeemBeastBounties(
        IReadOnlyList<Cultivator> members, Dictionary<Cultivator, long> pendingKills, long pot, FactionRules rules)
    {
        long paid = 0;
        var heads = 0;
        foreach (var hunter in members
                     .OrderByDescending(x => pendingKills.GetValueOrDefault(x))
                     .ThenBy(x => x.Id.Serial))
        {
            if (pot < rules.BountyPerHead) break;
            if (!pendingKills.TryGetValue(hunter, out var kills) || kills <= 0) continue;
            var redeem = (int)Math.Min(Math.Min(pot / rules.BountyPerHead, kills), rules.BountyHeadsPerYear);
            var bounty = redeem * rules.BountyPerHead;
            if (bounty <= 0) continue;
            hunter.ReceiveStones(bounty);
            pot -= bounty;
            paid += bounty;
            heads += redeem;
            pendingKills[hunter] = kills - redeem;   // 余功留待来年（欠账不清零）
        }
        return (paid, heads, pot);
    }

    /// <summary>
    /// 义仓周济：会费余灵晶以 <see cref="FactionRules.ReliefHand"/> 灵晶一手给最寒者
    /// （按支付力最贫次序轮济——钱必须流起来；2000 手防线防死循环）；极端兜底：仍有余
    /// 则全额给最贫者（仍守恒）。返回（实发周济 · 手数）。
    /// </summary>
    public (long AidPaid, int AidHands) DistributeFactionRelief(
        IReadOnlyList<Cultivator> members, long pot, FactionRules rules)
    {
        long paid = 0;
        var hands = 0;
        var guard = 0;
        while (pot > 0 && members.Count > 0 && guard++ < 2_000)
        {
            var recipient = members
                .OrderBy(x => x.LiquidStones).ThenBy(x => x.Id.Serial) // 最贫次序按支付力（灵石折算）
                .First();
            var give = (int)Math.Min(rules.ReliefHand, pot);
            recipient.ReceiveStones(give);
            pot -= give;
            paid += give;
            hands++;
        }
        if (pot > 0) // 极端兜底：仍守恒（全额给最贫者）
        {
            var recipient = members.OrderBy(x => x.LiquidStones).First();
            recipient.ReceiveStones((int)pot);
            paid += pot;
            hands++;
            pot = 0;
        }
        return (paid, hands);
    }

    /// <summary>
    /// 附庸·人祸互保出力（拦路劫专用）：同地互保——苦主的同地主与同地直接附庸各以
    /// <see cref="VassalRules.GuardAidPercent"/> 成实力计入苦主一侧（劫修作案无同伙，一侧独算）。
    /// 天灾（兽袭）走聚落互保（地点禀赋）；决斗/夺田是私约——附庸不插手。
    /// </summary>
    private long GuardAlliancePowerOf(Cultivator victim)
    {
        var aid = 0L;
        foreach (var m in _mortals)
        {
            if (m == victim) continue;
            if (LocationOf(m) != LocationOf(victim)) continue; // 同地才出力
            var isLiegeOfVictim = _liegeOf.TryGetValue(victim.Id.Serial, out var liegeSerial) && liegeSerial == m.Id.Serial;
            var isVassalOfVictim = _liegeOf.TryGetValue(m.Id.Serial, out var vassalSerial) && vassalSerial == victim.Id.Serial;
            if (!isLiegeOfVictim && !isVassalOfVictim) continue;
            aid += PowerOf(m) * VassalRules.GuardAidPercent / 100;
        }
        return aid;
    }

    /// <summary>附庸之约随人灭（主亡自散/附庸身死——名分不落账，散约零残留）。</summary>
    private void ReleaseVassalLinks(Cultivator mortal)
    {
        _liegeOf.Remove(mortal.Id.Serial); // 自身之约随灭
        foreach (var vassalSerial in _liegeOf.Where(kv => kv.Value == mortal.Id.Serial).Select(kv => kv.Key).ToList())
            _liegeOf.Remove(vassalSerial); // 主亡自散
    }

    /// <summary>
    /// 田·六 岁首夺田（世界局例行洗牌）：同地散修实力**高于田主两成**（marginPercent）
    /// 才可夺——不足两成整笔不成（与田·二随时挑战并行：岁首是例行、田·二是即时）。
    /// 夺成连株带苗随田走，同田冷却由 LandRules 管。
    /// </summary>
    public bool SeizeLandIfOutmatches(FarmPlot plot, Cultivator challenger, int marginPercent)
    {
        if (plot.Holder is not { } holderId) return SeizeLand(plot, challenger); // 无主田直接占
        if (holderId == challenger.Id) return false;
        var holder = _mortals.FirstOrDefault(m => m.Id == holderId);
        if (holder == null) return SeizeLand(plot, challenger);
        if (PowerOf(challenger) * 100 < PowerOf(holder) * (100 + marginPercent)) return false; // 不足两成整笔不成
        return SeizeLand(plot, challenger);
    }

    /// <summary>
    /// 修·四：寿尽坐化（12 息＝1 年——凡人 80 年，破境延寿）：
    /// **气当场平账，物落地走钟**——灵气＋已炼修为＋蕴藏药力全额归还天地；
    /// 随身实物（灵晶/丹药）打包**储物袋**掉落（死则袋律：12 息倒计时，归零消散全额归还钱包）；
    /// 名下田回归无主池（田·三）。
    /// </summary>
    private void PassAway(Cultivator mortal, string deathBy, Cultivator? killer = null)
    {
        var returned = mortal.TakeAll();
        // 万魂幡：劫杀摄魂——持幡胜者自亡者残灵截取一魂入幡（不增一缕，只在亡者与幡之间易主）
        if (killer != null && _mortals.Contains(killer))
        {
            var carrier = CaptureSoulIfBanner(killer, mortal.LedgerName, returned);
            returned = Qi.Of(returned.Strands - carrier.Strands);
        }
        if (returned.IsPositive)
        {
            _wallet.Receive(returned);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, returned);
        }
        var stonesLeft = mortal.TakeStones();
        var lingShiLeft = mortal.TakeLingShi(); // 灵石随袋——实物传承同律（2026-12-28 灵石实物化）
        var pillsLeft = mortal.Pills.ToList();
        foreach (var p in pillsLeft) mortal.TakePill(p); // 丹上袋（随身实物打包）
        var home = _homeOf.TryGetValue(mortal.Id.Serial, out var h) ? h : "";
        _mortals.Remove(mortal);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(mortal); // 市·六：人殁单消
        _homeOf.Remove(mortal.Id.Serial);
        ReleaseVassalLinks(mortal); // 社·附庸：主亡自散（其附庸之约尽数解除）、自身之约随灭
        // 田·三：人死田荒（决斗败者例外——决斗已先 TransferIfHolder，此处 Holder 已不是死者）
        foreach (var plot in _farms)
        {
            plot.RevertIfHolder(mortal.Id);
            plot.ClearTenantIf(mortal.Id);
        }
        PassedAwayTotal++;
        _events.Add(new WildsMortalPassedAway(Tick, mortal.Id, mortal.LedgerName, home, returned, stonesLeft,
            (int)(mortal.AgeInTicks / 12), deathBy, mortal.RealmIndex, mortal.Layer));
        // 死则袋律：袋落原地（坐化/劫杀——灵晶/灵石/丹药打包，倒计时 12 息；兽杀走兽舔袋）
        if ((deathBy == "坐化" || deathBy == "劫杀") && (stonesLeft > 0 || lingShiLeft > 0 || pillsLeft.Count > 0))
        {
            long pillQi = 0;
            foreach (var p in pillsLeft) pillQi += p.Qi.Strands;
            _bags.Add(new DeathBag(mortal.Id, home, stonesLeft, pillsLeft, pillQi, DeathBagCountdown, lingShiLeft));
            _events.Add(new DeathBagDropped(Tick, mortal.Id, home, stonesLeft, pillsLeft.Count, lingShiLeft));
        }
    } // 十一拍：护山阵撤出涌·一（阵是成品——买阵直接布）

    /// <summary>袋落倒计时（息）——死则袋律参数（12 息＝1 年；参数可调）。</summary>
    public int DeathBagCountdown { get; set; } = 12;

    /// <summary>
    /// 死则袋律：整袋拾取（计时内任何到达者可整袋拾取——先到先得；
    /// 袋内封灵/蕴灵随人走——枚数账与丹易主，灵气账不动）。
    /// </summary>
    public bool TakeBag(DeathBag bag, Cultivator picker)
    {
        if (!_bags.Remove(bag)) return false;
        if (bag.Stones > 0) picker.ReceiveStones(bag.Stones);
        if (bag.LingShi > 0) picker.ReceiveLingShi(bag.LingShi);
        foreach (var p in bag.Pills) picker.ReceivePill(p);
        _events.Add(new DeathBagTaken(Tick, picker.Id, bag.Owner, bag.Stones, bag.Pills.Count, bag.LingShi));
        return true;
    }

}
/// <summary>劫修拦路结果：是否成事、劫修是否得手、所夺灵晶/丹药数；Warded＝被苦主灵符挡下（空手而退）。</summary>
public sealed record RobberyResult(bool Resolved, bool RobberWon, int StonesLooted, int PillsLooted, bool Warded = false,
    bool SavedByArmor = false)
{
    public static RobberyResult None => new(false, false, 0, 0);
}

/// <summary>
/// 死则袋律：地面储物袋（第四格口袋——袋内封灵计入载体持有，袋是躺着的载体）。
/// 坐化袋落倒计时（归零消散全额归还钱包）；兽舔袋不计时（挂兽身——毙兽者连袋尽得）。
/// </summary>
public sealed class DeathBag
{
    public CultivatorId Owner { get; }
    public string Location { get; }
    public int Stones { get; }
    public int LingShi { get; } // 袋内灵石（枚·每枚封灵 100 缕——2026-12-28 灵石实物化）
    public IReadOnlyList<Pill> Pills { get; }
    public long PillQi { get; }
    internal int Countdown { get; set; }

    internal DeathBag(CultivatorId owner, string location, int stones, IReadOnlyList<Pill> pills,
        long pillQi, int countdown, int lingShi = 0)
    {
        Owner = owner;
        Location = location;
        Stones = stones;
        LingShi = lingShi;
        Pills = pills;
        PillQi = pillQi;
        Countdown = countdown;
    }
}
