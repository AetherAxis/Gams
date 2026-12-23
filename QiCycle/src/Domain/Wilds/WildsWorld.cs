using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 荒野世界（阶梯七，DESIGN.md）——唯一钱包＋荒野＋人，别无他物：
/// 没有预设区划、没有预设灵田/矿/兽，没有每息自动吐纳。
///
/// 账（一条一条立）：野草/游兽自钱包 Draw 慢生慢长（封顶限株）；采草是「野草 → 人」的
/// 整株易主；兽主动袭人（各自冷却、袭当前最弱）：人胜则兽躯蕴灵易主为人（战利品），
/// 兽胜则人随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出 Deposit 归还钱包——
/// 人胜人亡皆不添一缕。人的实力＝灵气＋修为＋凡体血气。
///
/// 田与家族（2026-12-23 拍板「没有村长」——占有制）：
///   田·一 无主之田下种即占；田·二 夺田（实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却）；
///   田·三 人死田荒（决斗败者例外随胜者）；田·四 事实首领（田最多者——兽冲直冲它，
///   无权柄只带风险）；田·五 雇佃（五五分账、佃不掏本钱、佃约随田）。
///   决斗（赌身家）：任何两人同地可斗——实力高者胜、败者身亡，随身尽归胜者（含田与功法）。
///   市（常设设施）：市常开、不随人——收货/卖货/挂单/炼制照旧；坊市是修士（法则 5）。
///   死则袋律：气当场平账，物落地走钟——坐化袋落倒计时拾取/归零消散归钱包；兽杀兽舔袋。
///
/// 恒等式（逐息核验）：立账之盘 == 钱包 + 野草蕴灵 + 游兽蕴灵 + 人持有（灵气＋修为＋蕴藏＋丹）
/// + 市持有（粮仓＋丹架）+ 地面袋封灵（第四格口袋）。
/// </summary>
public sealed class WildsWorld
{
    private readonly WildsRules _rules;
    private readonly LandRules _land;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<WildsCarrier> _herbs = new();
    private readonly List<WildsCarrier> _beasts = new();
    private readonly List<Cultivator> _mortals = new();
    private readonly Dictionary<string, ChiefMarket> _markets = new(); // 常设设施——一级地点一级市
    private readonly Dictionary<long, string> _homeOf = new(); // 人 → 所在地点
    private readonly RealmLadder _ladder;          // 修：三境天梯（金丹圆满即人间至境）
    private readonly CultivationRules _cultRules;  // 修：破境门参数（窗口/丹/寿元/衰减）
    private readonly List<FarmPlot> _farms = new();   // 产：开的田（占有制——增益自创世钱包）
    private readonly List<StoneMine> _mines = new();  // 产：开的矿（同上）
    private readonly List<DeathBag> _bags = new();    // 死则袋律：地面袋（第四格口袋）
    private readonly HashSet<string> _emergedKnowledge = new(); // 涌·一：已入世的技艺（一技一悟）
    private long _nextId = 1;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildsCarrier> Herbs => _herbs;
    public IReadOnlyList<WildsCarrier> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _mortals;
    public RealmLadder Ladder => _ladder;
    public CultivationRules Cultivation => _cultRules;
    public IReadOnlyList<FarmPlot> Farms => _farms;
    public IReadOnlyList<StoneMine> Mines => _mines;
    public IReadOnlyList<DeathBag> GroundBags => _bags;
    public long HerbGatheredTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }
    public long ChiefHuntsTotal { get; private set; }
    public long PassedAwayTotal { get; private set; }
    public long DuelsTotal { get; private set; }

    public WildsWorld(WildsRules rules, Qi initialPool, IRng rng, CultivationRules? cultivation = null,
        LandRules? land = null)
    {
        _rules = rules;
        _land = land ?? LandRules.Standard;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
        _ladder = new RealmLadder(Codex.TownLadder); // 炼气→筑基→金丹全梯（至境无上级）
        _cultRules = cultivation ?? CultivationRules.Standard;
    }

    /// <summary>
    /// 凡人降生荒野（0 灵气——人不开局带盘，冷启动全靠野草与野怪波）。
    /// 灵根降生掷定（按谱权重——资质是命，一生不移；测试可显式传根）。
    /// </summary>
    public Cultivator BirthMortal(string name, string? location = null, SpiritRoot? root = null)
    {
        var mortal = new Cultivator(new CultivatorId(_nextId++), name,
            root ?? RollRoot(), 960); // 凡人寿元 80 年（炼气上限——破境才延寿）
        _mortals.Add(mortal);
        if (location != null) _homeOf[mortal.Id.Serial] = location;
        return mortal;
    }

    /// <summary>灵根掷骰（DESIGN 修士章灵根谱权重合计 100——资质是命，不是选择）。</summary>
    private SpiritRoot RollRoot()
    {
        var roots = Codex.StandardRoots;
        var total = 0;
        foreach (var r in roots) total += r.Weight;
        var roll = _rng.NextDouble() * total;
        var acc = 0.0;
        foreach (var r in roots)
        {
            acc += r.Weight;
            if (roll < acc) return r;
        }
        return roots[^1];
    }

    /// <summary>人的所在地（未落脚下则 null——荒野游民）。</summary>
    public string? LocationOf(Cultivator mortal)
        => _homeOf.TryGetValue(mortal.Id.Serial, out var loc) ? loc : null;

    /// <summary>测试/编排用的灵气注入（来路要正：自钱包 Withdraw——账平才核得过）。</summary>
    public void EndowForTest(Cultivator mortal, long strands)
    {
        var actual = Math.Min(strands, _wallet.Balance.Strands);
        if (actual <= 0) return;
        _wallet.Withdraw(Qi.Of(actual));
        mortal.Receive(Qi.Of(actual));
        _ledger.RecordTransfer(Tick, "编排", mortal.LedgerName, Qi.Of(actual));
    }

    /// <summary>测试/编排用铸石（来路要正：钱包出封灵、人得石——石才有占盘的资格；
    /// 真世界石头只从矿里劳动铸出，测试没有矿时由此造局）。</summary>
    public void MintStonesForTest(Cultivator mortal, int count)
    {
        var sealedQi = Qi.Of(count * 100);
        if (count <= 0 || _wallet.Balance.Strands < sealedQi.Strands) return;
        _wallet.Withdraw(sealedQi);
        mortal.ReceiveStones(count);
        _ledger.RecordTransfer(Tick, "编排", mortal.LedgerName, sealedQi);
    }

    /// <summary>
    /// 常设坊市（市常开——不随人）：有此地则开市（测试/编排挂点；一级地点一级市）。
    /// <paramref name="stoneFloat"/>：**开市铸底金**（2026-12-23 实验补——市是常设设施，
    /// 开张时自钱包铸底金起步：钱包出封灵、市得石，来路正账平；没有底金则收货无钱可付，
    /// 粮石对流起不来——经济死锁）。数值可调。
    /// </summary>
    public ChiefMarket OpenMarket(string location, int stoneFloat = 0)
    {
        if (!_markets.TryGetValue(location, out var m)) _markets[location] = m = new ChiefMarket(location);
        if (stoneFloat > 0 && m.StoneStock == 0)
        {
            var actual = (int)Math.Min(stoneFloat, _wallet.Balance.Strands / 100);
            if (actual > 0)
            {
                _wallet.Withdraw(Qi.Of(actual * 100));
                m.ReceiveStonesForTest(actual);
                _ledger.RecordTransfer(Tick, "开市铸底金", $"坊市·{location}", Qi.Of(actual * 100));
            }
        }
        return m;
    }

    /// <summary>某地坊市（市常开——开过就在；未开则 null）。</summary>
    public ChiefMarket? MarketOf(string location)
        => _markets.TryGetValue(location, out var m) ? m : null;

    /// <summary>村中开一块灵田（产业·灵田）：挂**天地之盘**——年成翻倍的增益自创世钱包划出。</summary>
    public FarmPlot OpenFarm(string name, string location, string crop = "杂粮")
    {
        var plot = new FarmPlot(FarmRules.Standard, _wallet, name, location, crop, _land);
        plot.OnHarvested = farmer => // 涌·一：灵田之苦——首次丰收，收获者悟灵农诀（种田真的变快）
            EmergeKnowledge(EmergenceCatalog.FarmingManual, "灵田之苦——一年才一熟，产出太慢", farmer);
        plot.OnHarvestSplit = (tenant, tenantShare, holderShare) =>
        {
            // 田·五：佃五主五——两笔易主（佃得、主得），灵气账零新增（租不产灵气只分收成）
            if (tenantShare.IsPositive)
            {
                tenant.Receive(tenantShare);
                _ledger.RecordTransfer(Tick, plot.Name, tenant.LedgerName, tenantShare);
            }
            if (plot.Holder is { } holderId)
            {
                var holder = _mortals.FirstOrDefault(m => m.Id == holderId);
                if (holder != null && holderShare.IsPositive)
                {
                    holder.Receive(holderShare);
                    _ledger.RecordTransfer(Tick, plot.Name, holder.LedgerName, holderShare);
                }
            }
            EmergeKnowledge(EmergenceCatalog.FarmingManual, "灵田之苦——一年才一熟，产出太慢", tenant);
        };
        _farms.Add(plot);
        return plot;
    }

    /// <summary>涌·一：痛点生技艺——谁疼谁悟。悟出记**一人**名册；一技一悟；知识不入灵气账。</summary>
    private void EmergeKnowledge(string manualName, string pain, Cultivator? learner)
    {
        if (learner == null || _emergedKnowledge.Contains(manualName)) return;
        _emergedKnowledge.Add(manualName);
        learner.LearnManual(manualName);
        _events.Add(new KnowledgeEmerged(Tick, learner.Id, manualName, pain));
    }

    /// <summary>护矿阵的悟者：持石最多的幸存者（石最悬的人——矿上死人他最疼）。</summary>
    private Cultivator? RichestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.Stones).First();

    /// <summary>炼器诀的悟者：实力最强的幸存者（兽杀了同类——扛事的人找武器）。</summary>
    private Cultivator? StrongestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.Qi.Strands + m.Invested.Strands).First();

    /// <summary>村中开一座矿洞（产业·矿洞）：挂天地之盘——采掘增益自创世钱包；无石不下井。</summary>
    public StoneMine OpenMine(string name)
    {
        var mine = new StoneMine(MineRules.Standard, _wallet, name);
        _mines.Add(mine);
        return mine;
    }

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

    public void EvolveOneTick()
    {
        Tick++;

        // 修·四：岁月不饶人——年龄长一息、药力炼化到账、门后冷却递减；寿尽坐化（袋落走钟）
        for (var i = _mortals.Count - 1; i >= 0; i--)
        {
            var m = _mortals[i];
            m.AgeOneTick();
            var settled = m.TickDigest();
            if (settled.IsPositive) _events.Add(new WildsDigestSettled(Tick, m.Id, settled));
            if (m.GateCooldown > 0) m.GateCooldown--;
            if (m.HasLivedOut()) PassAway(m, deathBy: "坐化");
        }

        // 死则袋律：地面袋走钟（倒计时归零消散——袋内封灵全额归还钱包）
        for (var i = _bags.Count - 1; i >= 0; i--)
        {
            var bag = _bags[i];
            bag.Countdown--;
            if (bag.Countdown > 0) continue;
            _bags.RemoveAt(i);
            var returned = Qi.Of(bag.Stones * 100 + bag.PillQi);
            if (returned.IsPositive)
            {
                _wallet.Receive(returned);
                _ledger.RecordDeposit(Tick, "储物袋", returned);
            }
            _events.Add(new DeathBagDissolved(Tick, bag.Owner, returned));
        }

        // 荒·一：散生草破土（限株——荒野容量封顶，无人采则满而不再生）
        if (Tick % _rules.HerbSproutEveryTicks == 0 && _herbs.Count < _rules.MaxWildHerbs)
        {
            var herb = new WildsCarrier(true, RollWildGrade());
            _herbs.Add(herb);
            _events.Add(new WildsHerbSprouted(Tick, herb.Grade));
        }

        // 荒·一：草自钱包慢吸灵（一息两缕——野生的活路，不是主路；封顶、钳余额）
        var herbMicro = _rules.WildHerbIntakePerTick * Qi.MicroPerStrand;
        foreach (var herb in _herbs)
            SlowIntake(herb, herbMicro);

        // 荒·二：兽游荡而至。冷启动野怪波：第一息饿兽必上门（不占游荡上限——自走棋）；
        // 之后按节律游来，至多 MaxWildBeasts 头同荡。蕴灵自钱包划入——威胁与资源是同一笔账。
        if (Tick == _rules.FirstBeastAtTick)
        {
            BeastArrives(new WildsCarrier(false, GradeRules.Low), Qi.Of(_rules.FirstBeastQi), openingWave: true);
        }
        else if (Tick % _rules.BeastArriveEveryTicks == 0 && _beasts.Count < _rules.MaxWildBeasts)
        {
            var beast = new WildsCarrier(false, RollWildGrade());
            var qi = _rng.NextLong(_rules.WanderingBeastQiMin, _rules.WanderingBeastQiMax);
            BeastArrives(beast, Qi.Of(qi), openingWave: false);
        }

        // 田·四：兽波冲事实首领——有主之地的兽波额外一头直冲该地田最多者
        //（不占游荡上限；冲的是田账上涌现的出头鸟不是实力，胜负仍只看实力；无持有者之地不冲）。
        if (Tick % _rules.BeastArriveEveryTicks == 0)
        {
            var locations = new HashSet<string>();
            foreach (var f in _farms) locations.Add(f.Location);
            foreach (var location in locations)
            {
                var chief = TopHolderOf(location);
                if (chief == null) continue; // 无持有者之地不冲
                var qi = _rng.NextLong(_rules.ChiefHuntQiMin, _rules.ChiefHuntQiMax);
                var hunt = new WildsCarrier(false, RollWildGrade());
                BeastArrives(hunt, Qi.Min(Qi.Of(qi), _wallet.Balance), openingWave: false);
                hunt.HuntTarget = chief.Id; // 直冲事实首领：袭人时认人不挑最弱
                ChiefHuntsTotal++;
                _events.Add(new ChiefHuntArrived(Tick, chief.Id, location, hunt.Stored));
            }
        }

        // 荒·二：兽主动袭人（各自冷却；冲头鸟的兽认人，普通兽袭当前最弱——兽不等人进山，兽上门）
        for (var i = _beasts.Count - 1; i >= 0; i--)
        {
            var beast = _beasts[i];
            if (beast.AttackCooldown > 0)
            {
                beast.AttackCooldown--;
                continue;
            }
            if (_mortals.Count == 0) break;
            if (beast.HuntTarget is { } tid)
            {
                var prey = _mortals.FirstOrDefault(m => m.Id == tid);
                if (prey == null) { beast.HuntTarget = null; AttackWeakest(beast); }
                else AttackTarget(beast, prey);
            }
            else AttackWeakest(beast);
        }

        // 产：田与矿随世界心跳走息（只走时间——播种/收成/投工/采掘仍是人的行为）
        foreach (var farm in _farms) farm.EvolveOneTick();
        foreach (var mine in _mines) mine.EvolveOneTick();
    }

    /// <summary>采一株野草（整株易主——一颗一颗，采完就没有；不添一缕）。</summary>
    public Qi GatherHerb(WildsCarrier herb, Cultivator gatherer)
    {
        if (!_herbs.Remove(herb)) return Qi.Zero;
        var qi = herb.TakeAll();
        HerbGatheredTotal++;
        if (qi.IsPositive)
        {
            gatherer.Receive(qi);
            _ledger.RecordTransfer(Tick, "野草", gatherer.LedgerName, qi);
        }
        _events.Add(new WildsHerbGathered(Tick, gatherer.Id, herb.Grade, qi));
        return qi;
    }

    /// <summary>
    /// 直接服用生药（修士章）：**慢而半损**——余缕当场散佚归还天地钱包，转化份额**蕴藏**体内
    /// （原料难化，两年炼化期满才转为可用灵气）。转化率数值待拍可调。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatRawHerb(Cultivator eater, Qi herb, int conversionPercent)
    {
        var (ingested, wasted) = eater.EatRawHerb(herb, conversionPercent, _cultRules.RawHerbDigestTicks, _cultRules.TierDiscountPercent);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>
    /// 吃丹（丹 → 修士，日常修炼服丹——闯门的服丹走 <see cref="Breakthrough"/> 两段式）：
    /// 药力蕴藏、一年炼化；**按丹的品阶折层段**——对口丹全额，低丹高人打对折。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatPill(Cultivator eater, Pill pill)
    {
        var (ingested, wasted) = eater.EatPill(pill, _cultRules.PillDigestTicks, _cultRules.TierDiscountPercent);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>
    /// 市·六【挂单坊市 · 喊价撮合】——挂卖单：**挂单是纯意向**（不锁货不锁金）。
    /// 挂出时先**对扫买单簿**（喊价交叉则成交——按先挂方（买单）价格结算，价降序吃对卖家最优），
    /// 余量上卖单簿等客。成交：货与石**点对点易主**；挂单人殁或拿不出对价——单消零残留。
    /// </summary>
    public (Qi Sold, int StonesEarned) PlaceSellOrder(ChiefMarket market, Cultivator seller, Qi goods,
        double pricePerStrand, string crop = ChiefMarket.MiscCrop)
    {
        if (!goods.IsPositive || pricePerStrand <= 0) return (Qi.Zero, 0);
        var remain = goods.Strands;
        long sold = 0;
        var earned = 0;
        foreach (var order in market.BuyOrdersOf(crop).Where(o => o.Strands > 0 && o.PricePerStrand >= pricePerStrand)
                     .OrderByDescending(o => o.PricePerStrand).ToList())
        {
            if (remain <= 0) break;
            if (!_mortals.Contains(order.Buyer)) // 挂买人已殁——意向作废单消
            {
                market.RemoveBuyOrder(order, crop);
                continue;
            }
            var buyer = order.Buyer;
            var affordable = (long)(buyer.Stones / order.PricePerStrand);
            var take = Math.Min(Math.Min(remain, order.Strands), Math.Max(0, affordable));
            if (take <= 0)
            {
                market.RemoveBuyOrder(order, crop);
                continue;
            }
            var stones = (int)Math.Round(take * order.PricePerStrand);
            seller.Spend(Qi.Of(take));        // 货：卖家 → 买家（点对点）
            buyer.Receive(Qi.Of(take));
            buyer.SpendStones(stones);        // 石：买家 → 卖家（枚数账体外）
            seller.ReceiveStones(stones);
            _ledger.RecordTransfer(Tick, seller.LedgerName, buyer.LedgerName, Qi.Of(take));
            _events.Add(new OrderMatched(Tick, buyer.Id, seller.Id, crop, Qi.Of(take), stones, order.PricePerStrand));
            remain -= take;
            sold += take;
            earned += stones;
            order.Strands -= take;
            if (order.Strands <= 0) market.RemoveBuyOrder(order, crop);
        }
        if (remain > 0) // 余量上卖单簿（喊价等客——不锁货，成交才动）
            market.PlaceSellOrder(new SellOrder { Seller = seller, Strands = remain, PricePerStrand = pricePerStrand }, crop);
        return (Qi.Of(sold), earned);
    }

    /// <summary>
    /// 市·六【挂单坊市 · 喊价撮合】——挂买单（求购）：挂出时先**对扫卖单簿**，
    /// 余量上买单簿等客（纯意向——喊买不核石，成交那一刻才付）。
    /// </summary>
    public (Qi Bought, int StonesSpent) PlaceBuyOrder(ChiefMarket market, Cultivator buyer, Qi want,
        double pricePerStrand, string crop = ChiefMarket.MiscCrop)
    {
        if (!want.IsPositive || pricePerStrand <= 0) return (Qi.Zero, 0);
        var remain = want.Strands;
        long bought = 0;
        var spent = 0;
        foreach (var order in market.SellOrdersOf(crop).Where(o => o.Strands > 0 && o.PricePerStrand <= pricePerStrand)
                     .OrderBy(o => o.PricePerStrand).ToList())
        {
            if (remain <= 0) break;
            if (!_mortals.Contains(order.Seller)) // 挂卖人已殁——意向作废单消
            {
                market.RemoveSellOrder(order, crop);
                continue;
            }
            var seller = order.Seller;
            var affordable = (long)(buyer.Stones / order.PricePerStrand);
            var take = Math.Min(Math.Min(remain, order.Strands), Math.Max(0, affordable));
            take = Math.Min(take, seller.Qi.Strands);
            if (take <= 0)
            {
                market.RemoveSellOrder(order, crop);
                continue;
            }
            var stones = (int)Math.Round(take * order.PricePerStrand);
            seller.Spend(Qi.Of(take));        // 货：卖家 → 买家（点对点）
            buyer.Receive(Qi.Of(take));
            buyer.SpendStones(stones);        // 石：买家 → 卖家
            seller.ReceiveStones(stones);
            _ledger.RecordTransfer(Tick, seller.LedgerName, buyer.LedgerName, Qi.Of(take));
            _events.Add(new OrderMatched(Tick, buyer.Id, seller.Id, crop, Qi.Of(take), stones, order.PricePerStrand));
            remain -= take;
            bought += take;
            spent += stones;
            order.Strands -= take;
            if (order.Strands <= 0) market.RemoveSellOrder(order, crop);
        }
        if (remain > 0) // 余量上买单簿（喊价等客——纯意向，不锁石）
            market.PlaceBuyOrder(new BuyOrder { Buyer = buyer, Strands = remain, PricePerStrand = pricePerStrand }, crop);
        return (Qi.Of(bought), spent);
    }

    /// <summary>
    /// 市·六【功法挂单 · 求购】——挂功法求购单：纯意向不锁金、重挂即换价（一人一诀一单）。
    /// 挂出时先**对扫架上孤本**（架上书在先——按先挂方即架上书价结算，点对点归在世上架者）。
    /// </summary>
    public bool PlaceManualBuyOrder(ChiefMarket market, Cultivator buyer, string manualName, int bidStones)
    {
        if (bidStones <= 0) return false;
        var order = new ManualBuyOrder { Buyer = buyer, BidStones = bidStones };
        market.PlaceManualBuyOrder(order, manualName); // 上簿/换价——求购在先
        var book = market.Shelf.FirstOrDefault(b => b.Name == manualName);
        if (book == null || book.StonePrice > bidStones) return false; // 架上无书/价不交叉——求购单挂着等
        var seller = book.Stocker?.Id; // 人殁书留架——Seller 空则对价回收（死亡那条线）
        var price = book.StonePrice;
        if (!market.SellShelfManual(buyer, manualName, price)) return false; // 付不起整笔不成——求购单继续挂
        market.RemoveManualBuyOrder(order, manualName); // 成交即消费求购单
        _events.Add(new ManualTraded(Tick, buyer.Id, manualName, price, seller));
        return true;
    }

    /// <summary>
    /// 市·六【功法挂单 · 上架即对扫】——悟出者把孤本摆上书架：上架那一刻**对扫求购簿**，
    /// 成交对价**点对点归悟者**（市不经手）；无人交叉则孤本在架上等客（挂上了就挂上了）。
    /// </summary>
    public (bool Sold, int StonesEarned) ListManualForSale(ChiefMarket market, Cultivator stocker,
        string manualName, int askStones)
    {
        if (askStones <= 0) return (false, 0);
        market.StockManual(new ChiefManual(manualName, askStones, stocker)); // 一书一位（同名不重复上架）
        foreach (var order in market.ManualBuyOrdersOf(manualName)
                     .Where(o => o.BidStones >= askStones).OrderByDescending(o => o.BidStones).ToList())
        {
            if (!_mortals.Contains(order.Buyer)) // 挂买人已殁——意向作废单消
            {
                market.RemoveManualBuyOrder(order, manualName);
                continue;
            }
            if (order.Buyer.Stones < order.BidStones) continue; // 付不起——跳过（求购意向不灭，继续等）
            if (!market.SellShelfManual(order.Buyer, manualName, order.BidStones)) continue; // 按先挂方（求购单）价结算
            market.RemoveManualBuyOrder(order, manualName);    // 成交即消费求购单
            _events.Add(new ManualTraded(Tick, order.Buyer.Id, manualName, order.BidStones, stocker.Id));
            return (true, order.BidStones); // 孤本一本——成交即止
        }
        return (false, 0); // 无人交叉——孤本在架上等客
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

    /// <summary>实力（决斗/夺田口径）：灵气＋修为＋凡体血气——蕴藏药力不计（未化等于没有）。</summary>
    private long PowerOf(Cultivator m) => m.Qi.Strands + m.Invested.Strands + _rules.MortalBloodPower;

    /// <summary>
    /// 田·五：雇佃——持有者雇人耕种（佃不掏本钱，收成佃五主五；佃约随田走）。
    /// </summary>
    public bool HireTenant(FarmPlot plot, Cultivator holder, Cultivator tenant)
        => plot.HireTenant(holder.Id, tenant.Id);

    /// <summary>
    /// 决斗（赌身家）：同地点任何两人可斗——**实力高者胜、败者身亡，随身尽归胜者**
    /// （灵气＋修为＋灵石＋功法＋**名下田**——实物不经袋直拿；决斗是夺田的致死升级版：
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

        var spoils = loser.TakeAll();          // 随身灵气＋修为＋蕴藏——尽归胜者
        var spoilsStones = loser.TakeStones(); // 灵石实物直拿（不经袋）
        var spoilsPills = loser.Pills.ToList(); // 丹药实物直拿（不经袋——随身尽归胜者）
        foreach (var p in spoilsPills) loser.TakePill(p);
        _mortals.Remove(loser);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(loser); // 市·六：人殁单消
        _homeOf.Remove(loser.Id.Serial);
        DuelsTotal++;
        if (spoils.IsPositive) winner.Receive(spoils);
        if (spoilsStones > 0) winner.ReceiveStones(spoilsStones);
        foreach (var p in spoilsPills) winner.ReceivePill(p); // 丹易主——随身尽归胜者
        foreach (var name in loser.Manuals.ToList()) winner.LearnManual(name); // 功法随胜者（名分随手走）
        if (spoils.IsPositive) _ledger.RecordTransfer(Tick, loser.LedgerName, winner.LedgerName, spoils);

        // 田·三的例外：败者名下田随胜者走（不归无主池）；佃约随田（新主可续可换）
        foreach (var plot in _farms) plot.TransferIfHolder(loser.Id, winner.Id);

        var settled = new DuelSettled(Tick, LocationOf(winner) ?? "", a.Id, b.Id, winner.Id, loser.Id, spoils, spoilsStones);
        _events.Add(settled);
        return settled;
    }

    /// <summary>
    /// 修·一：本层需求（**灵根折算后**——需求÷倍率：资质决定消化速度，不生一缕）。
    /// </summary>
    public long RootNeedOf(Cultivator mortal)
    {
        var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
        return Math.Max(1, (long)Math.Round(need / mortal.Root.Mult));
    }

    /// <summary>
    /// 修·一：小层修炼——攒满本层需求（灵根折算后）掷小层成数（92/85/75，稳步）：
    /// 成则炼入修为、层进一；败则灵气分毫不动（原地再试）。
    /// **无诀不炼**：吐纳诀不在手，攒满也不掷——灵气在身可用，但炼不成修为。
    /// </summary>
    public CultivateResult Cultivate(Cultivator mortal)
    {
        if (mortal.IsCapped) return CultivateResult.Capped;
        if (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.Capped; // 金丹圆满——人间至境，无层可破
        if (_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.AtLastLayer; // 末层满不满，都去闯门
        var need = RootNeedOf(mortal);
        if (mortal.Qi.Strands < need) return CultivateResult.NotFull;
        if (!mortal.Manuals.Contains(ChiefManual.BreathingName))
        {
            // 涌·一：气满压不动——世上第一个攒满本层需求却压不成修的人，自己悟出吐纳诀
            EmergeKnowledge(EmergenceCatalog.BreathingManual, "气满压不成修——攒满一身压不动，憋出吐纳诀", mortal);
            return CultivateResult.NoManual; // 无诀不炼：攒满也不掷（这一息仍封死）
        }
        var cfg = _ladder.Realms[mortal.RealmIndex];
        if (_rng.NextDouble() >= cfg.BreakChance) return CultivateResult.LayerChanceMissed; // 稳步：败不损
        mortal.Refine(Qi.Of(need));
        mortal.AdvanceLayer();
        _events.Add(new RealmLayerCultivated(Tick, mortal.Id, cfg.Name, mortal.Layer, Qi.Of(need)));
        if (mortal.RealmIndex == 0 && mortal.Layer == 3) // 涌·一：练气三层——Tier 升中段，灵稻半效显形
            EmergeKnowledge(EmergenceCatalog.Tier1PillRecipe, "练气三层卡住——灵稻半效，中期无饭", mortal);
        return CultivateResult.Advanced;
    }

    /// <summary>受业入册（修·一知识入口——功法记入个人名册，知识不入灵气账）。</summary>
    public void ReceiveManual(Cultivator mortal, string manualName) => mortal.LearnManual(manualName);

    /// <summary>
    /// 修·二：门内成数（只读——DESIGN 修士章窗口公式）。
    /// </summary>
    public double GateChanceOf(Cultivator mortal)
    {
        if (mortal.IsCapped
            || !_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)) return 0.0; // 无门可谈
        var gate = RealmGate.Standard[mortal.RealmIndex];
        double tau = mortal.RealmIndex == 0 ? _cultRules.FoundationTauTicks : _cultRules.CoreTauTicks;
        var age = mortal.AgeInTicks;
        double factor;
        if (age < gate.WindowMinTicks) factor = 0.1;
        else if (age <= gate.WindowMaxTicks) factor = 1.0;
        else factor = Math.Exp(-(age - gate.WindowMaxTicks) / tau);
        return gate.Chance * factor;
    }

    /// <summary>
    /// 修·二：闯大境界之门——**两段式：服丹在先、破关在后**。
    /// </summary>
    public BreakthroughResult Breakthrough(Cultivator mortal)
    {
        if (mortal.IsCapped
            || (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)))
            return BreakthroughResult.Capped; // 金丹之上无境——坐化是唯一出口
        if (!_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return BreakthroughResult.NotAtLastLayer;
        var need = RootNeedOf(mortal);
        if (mortal.Qi.Strands < need) return BreakthroughResult.NotFull;
        var gate = RealmGate.Standard[mortal.RealmIndex];
        if (mortal.GateAttempts >= gate.MaxAttempts) return BreakthroughResult.OutOfAttempts; // 掷完即此生无门
        if (mortal.GateCooldown > 0) return BreakthroughResult.Cooldown; // 败者疗伤
        var pillName = mortal.RealmIndex == 0 ? _cultRules.FoundationGatePill : _cultRules.CoreGatePill;
        if (!mortal.HadGatePill)
        {
            var pill = mortal.Pills.FirstOrDefault(p => p.Name == pillName);
            if (pill is null) return BreakthroughResult.NoPill; // 丹是钥匙——硬前置
            var (pillIngested, pillWasted) = mortal.EatPill(pill, _cultRules.PillDigestTicks, _cultRules.TierDiscountPercent);
            if (pillWasted.IsPositive)
            {
                _wallet.Receive(pillWasted); // 门丹高于末层修士——通常全额；错配丹折掉的部分散归天
                _ledger.RecordDeposit(Tick, mortal.LedgerName, pillWasted);
            }
            mortal.HadGatePill = true;
            _events.Add(new GatePillTaken(Tick, mortal.Id, pill.Name, pillIngested));
            return BreakthroughResult.Retreating; // 闭关——化毕再来掷门
        }
        if (mortal.Digesting.IsPositive) return BreakthroughResult.Retreating; // 药力未化——闭关中

        // 门丹已化（药力在身，qi 已含丹力）——掷门
        if (_rng.NextDouble() < GateChanceOf(mortal))
        {
            // 破门：末层需求炼入、境界晋升、寿元抬至新境上限（取 max）
            var from = _ladder.Realms[mortal.RealmIndex].Name;
            mortal.Refine(Qi.Of(need));
            var lifespanFloor = mortal.RealmIndex == 0
                ? _cultRules.FoundationLifespanTicks
                : _cultRules.CoreLifespanTicks;
            mortal.AdvanceRealm(lifespanFloor);
            _events.Add(new RealmGateBroken(Tick, mortal.Id, from,
                _ladder.Realms[mortal.RealmIndex].Name, Qi.Of(need)));
            return BreakthroughResult.Success;
        }
        // 门内掷败：攒份六成溃散归还天地（四成留体——重试重攒）、限次记一、冷却开始、门丹清名
        var dissipated = Qi.Of(need * _cultRules.GateDissipatePercent / 100);
        mortal.Dissipate(dissipated);
        mortal.HadGatePill = false;
        if (dissipated.IsPositive)
        {
            _wallet.Receive(dissipated);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, dissipated);
        }
        mortal.SpendGateAttempt();
        mortal.GateCooldown = gate.CooldownTicks;
        _events.Add(new RealmGateFailed(Tick, mortal.Id, _ladder.Realms[mortal.RealmIndex].Name,
            dissipated, mortal.GateAttempts));
        return BreakthroughResult.Fail;
    }

    /// <summary>
    /// 修·四：寿尽坐化（12 息＝1 年——凡人 80 年，破境延寿）：
    /// **气当场平账，物落地走钟**——灵气＋已炼修为＋蕴藏药力全额归还天地；
    /// 随身实物（灵石/丹药）打包**储物袋**掉落（死则袋律：12 息倒计时，归零消散全额归还钱包）；
    /// 名下田回归无主池（田·三）。
    /// </summary>
    private void PassAway(Cultivator mortal, string deathBy)
    {
        var returned = mortal.TakeAll();
        if (returned.IsPositive)
        {
            _wallet.Receive(returned);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, returned);
        }
        var stonesLeft = mortal.TakeStones();
        var pillsLeft = mortal.Pills.ToList();
        foreach (var p in pillsLeft) mortal.TakePill(p); // 丹上袋（随身实物打包）
        var home = _homeOf.TryGetValue(mortal.Id.Serial, out var h) ? h : "";
        _mortals.Remove(mortal);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(mortal); // 市·六：人殁单消
        _homeOf.Remove(mortal.Id.Serial);
        // 田·三：人死田荒（决斗败者例外——决斗已先 TransferIfHolder，此处 Holder 已不是死者）
        foreach (var plot in _farms) plot.RevertIfHolder(mortal.Id);
        PassedAwayTotal++;
        _events.Add(new WildsMortalPassedAway(Tick, mortal.Id, mortal.LedgerName, home, returned, stonesLeft));
        // 死则袋律：袋落原地走钟（坐化——灵石/丹药打包，倒计时 12 息；兽杀走兽舔袋）
        if (deathBy == "坐化" && (stonesLeft > 0 || pillsLeft.Count > 0))
        {
            long pillQi = 0;
            foreach (var p in pillsLeft) pillQi += p.Qi.Strands;
            _bags.Add(new DeathBag(mortal.Id, home, stonesLeft, pillsLeft, pillQi, DeathBagCountdown));
            _events.Add(new DeathBagDropped(Tick, mortal.Id, home, stonesLeft, pillsLeft.Count));
        }
        if (stonesLeft > 0) // 涌·一：矿上死人、灵石遗落——持石最多的幸存者憋出护矿阵
            EmergeKnowledge(EmergenceCatalog.MineGuardArray, "矿上死人，灵石遗落原地", RichestAlive());
    }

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
        foreach (var p in bag.Pills) picker.ReceivePill(p);
        _events.Add(new DeathBagTaken(Tick, picker.Id, bag.Owner, bag.Stones, bag.Pills.Count));
        return true;
    }

    /// <summary>
    /// 兽袭指定的人（田·四：冲头鸟的兽不挑最弱——被冲者恒为该地田最多者；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// </summary>
    private void AttackTarget(WildsCarrier beast, Cultivator target)
    {
        var targetPower = PowerOf(target);
        var beastPower = beast.Stored.Strands;
        if (targetPower >= beastPower)
        {
            // 人胜兽亡：兽躯蕴灵易主为人——**杀兽即吞（当场进入炼化·修炼中）**；
            // 蕴藏期间不计战力；高段修士吞低阶妖兽按层段折扣吸收，折掉的当场散佚归天。
            var loot = beast.TakeAll();
            _beasts.Remove(beast);
            BeastsSlainTotal++;
            var (ingested, wastedLoot) = target.Absorb(loot, _cultRules.BeastLootDigestTicks, _cultRules.TierDiscountPercent);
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
                foreach (var p in bag.Pills) target.ReceivePill(p);
                beast.CarriedBag = null;
                _events.Add(new DeathBagTaken(Tick, target.Id, bag.Owner, bag.Stones, bag.Pills.Count));
            }
            _events.Add(new WildsBeastSlain(Tick, target.Id, beast.Grade, loot));
        }
        else
        {
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包；
            // 随身实物入储物袋**被兽舔走**（袋挂兽身不计时——毙兽者连袋尽得）
            var eaten = target.TakeAll();
            var stonesLeft = target.TakeStones();
            var pillsLeft = target.Pills.ToList();
            foreach (var p in pillsLeft) target.TakePill(p);
            _mortals.Remove(target);
            foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(target); // 市·六：人殁单消
            DevouredTotal++;
            _homeOf.Remove(target.Id.Serial);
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
            if (stonesLeft > 0 || pillsLeft.Count > 0)
            {
                // 死则袋律：袋挂兽身——兽已有袋则**并袋**（旧袋内容不灭——一物不凭空消失）
                var old = beast.CarriedBag;
                var mergedStones = (old?.Stones ?? 0) + stonesLeft;
                var mergedPills = new List<Pill>(old?.Pills ?? Array.Empty<Pill>());
                mergedPills.AddRange(pillsLeft);
                beast.CarriedBag = new DeathBag(old?.Owner ?? target.Id, "", mergedStones, mergedPills,
                    (old?.PillQi ?? 0) + pillsLeft.Sum(p => p.Qi.Strands), int.MaxValue);
                _events.Add(new DeathBagLicked(Tick, target.Id, stonesLeft, pillsLeft.Count));
            }
            _events.Add(new WildsCultivatorDevoured(Tick, target.Id, beast.Grade, Qi.Of(absorbed), overflow, stonesLeft));
            EmergeKnowledge(EmergenceCatalog.SmithingManual, "人被妖兽杀——血债逼出武器", StrongestAlive()); // 涌·一：兽杀人→炼器
            if (stonesLeft > 0) // 涌·一：带石殒命——遗落之痛同刻也催护矿阵
                EmergeKnowledge(EmergenceCatalog.MineGuardArray, "矿上死人，灵石遗落原地", RichestAlive());
        }
        beast.AttackCooldown = _rules.BeastAttackCooldownTicks; // 袭后饱食冷却
    }

    private void BeastArrives(WildsCarrier beast, Qi qi, bool openingWave)
    {
        var actual = Qi.Min(qi, _wallet.Balance);
        if (actual.IsPositive)
        {
            _wallet.Withdraw(actual);
            beast.Grow(actual);
            _ledger.RecordDraw(Tick, "游兽", actual);
        }
        _beasts.Add(beast);
        _events.Add(new WildsBeastArrived(Tick, beast.Grade, actual, openingWave));
    }

    /// <summary>
    /// 兽袭当前最弱的人。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵（凶性）。
    /// 兽越强，人越必须修炼——这条威胁就是修炼与功法需求（后续规则）的引擎。
    /// </summary>
    private void AttackWeakest(WildsCarrier beast)
    {
        Cultivator? weakest = null;
        long weakestPower = long.MaxValue;
        foreach (var m in _mortals)
        {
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
        if (want <= 0) return;
        var room = herb.Cap.Strands - herb.Stored.Strands;
        if (room <= 0) return;
        var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
        if (give <= 0) return;
        _wallet.Withdraw(Qi.Of(give));
        herb.Grow(Qi.Of(give));
        _ledger.RecordDraw(Tick, "野草", Qi.Of(give));
    }

    /// <summary>野外品阶分布：下品为主，中品渐少，上品偶见（70% / 25% / 5%）。</summary>
    private int RollWildGrade()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 70 ? 0 : roll <= 95 ? 1 : 2;
    }

    public FieldAudit Audit()
    {
        long herbHold = 0;
        foreach (var h in _herbs) herbHold += h.Stored.Strands;
        long beastHold = 0;
        foreach (var b in _beasts)
        {
            beastHold += b.Stored.Strands;
            if (b.CarriedBag is { } licked) beastHold += licked.Stones * 100 + licked.PillQi; // 兽舔袋——袋是躺着的载体（挂兽身）
        }
        long mortalHold = 0;
        foreach (var m in _mortals)
        {
            mortalHold += m.Qi.Strands + m.Invested.Strands + m.Digesting.Strands; // 蕴藏药力占盘
            foreach (var pill in m.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
            mortalHold += m.Stones * 100; // 随身灵石——每枚封灵 100 缕（灵石是载体，占盘）
        }
        // 常设坊市：收的货（坊市本质是修士——粮仓＋丹架＋钱库存石计入市持有）
        long granaryHold = 0;
        foreach (var mkt in _markets.Values)
        {
            granaryHold += mkt.Granary.Strands;
            foreach (var pill in mkt.PillShelf) granaryHold += pill.Qi.Strands; // 丹架——成品亦载体
            granaryHold += mkt.StoneStock * 100; // 市的钱库存石——每枚封灵 100（石是载体，占盘）
        }
        // 死则袋律：地面袋是第四格口袋（袋内封灵计入载体持有——袋是躺着的载体）
        long bagHold = 0;
        foreach (var bag in _bags) bagHold += bag.Stones * 100 + bag.PillQi;
        // 产：田株蕴灵＋洞内工石封灵（生长期不吸灵——但占盘，与野草同族）
        long farmSeed = 0;
        foreach (var f in _farms) farmSeed += f.SeedHoldings;
        long mineShaft = 0;
        foreach (var g in _mines) mineShaft += g.ShaftHoldings;
        var error = InitialPool.Strands
                    - _wallet.Balance.Strands
                    - herbHold - beastHold - mortalHold - granaryHold - bagHold
                    - farmSeed - mineShaft;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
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
    public IReadOnlyList<Pill> Pills { get; }
    public long PillQi { get; }
    internal int Countdown { get; set; }

    internal DeathBag(CultivatorId owner, string location, int stones, IReadOnlyList<Pill> pills,
        long pillQi, int countdown)
    {
        Owner = owner;
        Location = location;
        Stones = stones;
        Pills = pills;
        PillQi = pillQi;
        Countdown = countdown;
    }
}
