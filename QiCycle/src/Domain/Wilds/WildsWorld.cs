using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 荒野世界（阶梯七 · 从零重立，DESIGN.md 2.16）——唯一钱包＋荒野＋人，别无他物：
/// 没有预设区划（村/镇/市留给涌现），没有预设灵田/矿/兽，没有每息自动吐纳。
///
/// 账（一条一条立）：
/// 野草/游兽自钱包 Draw 慢生慢长（封顶限株）；采草是「野草 → 人」的整株易主；
/// 兽主动袭人（各自冷却、袭当前最弱）：人胜则兽躯蕴灵易主为人（战利品），
/// 兽胜则人随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出 Deposit 归还钱包——
/// 人胜人亡皆不添一缕。人的实力＝灵气＋修为＋凡体血气（血气只是斗殴判据，
/// 不产不耗灵气——凡人也有几分气力，所以冷启动的饿兽上门是送头，不是死局）。
///
/// 政（政·一/政·二，2026-12-23 拍板）：聚落自然形成后名分自带——人人都可自立为
/// 村长（位子不认实力只认口气）；功法权是位子自带的（村子有村长就有功法可售——
/// 知识不入灵气账，灵石交易是后续规则）；位子也是实的：兽波额外一头直冲在位
/// 首领（冲的是位子不是实力），一般人与弱者当不稳这个位子；同地点决斗挑战在位者，
/// 实力高者胜——败者身亡，随身灵气＋修为尽数归胜者（装不下的溢出归还钱包）。
/// 首领被兽噬则位子悬空——村子回归无主，谁都可以再当。镇长/市长同构，后续规则。
///
/// 恒等式（逐息核验）：立账之盘 == 钱包 + 野草蕴灵 + 游兽蕴灵 + 人持有（灵气＋修为）。
/// </summary>
public sealed class WildsWorld
{
    private readonly WildsRules _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<WildsCarrier> _herbs = new();
    private readonly List<WildsCarrier> _beasts = new();
    private readonly List<Cultivator> _mortals = new();
    private readonly SettlementRegistry _registry = new();
    private readonly Dictionary<string, ChiefMarket> _markets = new(); // 政·三：村长的市（位子在市才开）
    private readonly Dictionary<long, string> _homeOf = new(); // 人 → 所在地点（聚落自然形成后的落脚处）
    private readonly RealmLadder _ladder;          // 修：三境天梯（金丹圆满即人间至境）
    private readonly CultivationRules _cultRules;  // 修：破境门参数（窗口/丹/寿元/衰减）
    private readonly List<FarmPlot> _farms = new();   // 产：村中开的田（挂天地之盘——增益自创世钱包）
    private readonly List<StoneMine> _mines = new();  // 产：村中开的矿（同上）
    private readonly HashSet<string> _emergedKnowledge = new(); // 涌·一：已入世的技艺（一技一悟——第二次痛点不再生）
    private long _nextId = 1;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildsCarrier> Herbs => _herbs;
    public IReadOnlyList<WildsCarrier> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _mortals;
    public SettlementRegistry Registry => _registry;
    public RealmLadder Ladder => _ladder;
    public CultivationRules Cultivation => _cultRules;
    public IReadOnlyList<FarmPlot> Farms => _farms;
    public IReadOnlyList<StoneMine> Mines => _mines;
    public long HerbGatheredTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }
    public long ChiefHuntsTotal { get; private set; }
    public long PassedAwayTotal { get; private set; }

    public WildsWorld(WildsRules rules, Qi initialPool, IRng rng, CultivationRules? cultivation = null)
    {
        _rules = rules;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
        _ladder = new RealmLadder(Codex.TownLadder); // 炼气→筑基→金丹全梯（阶梯七：至境无上级）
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

    /// <summary>
    /// 政·一：自立为王——谁都可以当村长，位子立刻生效（不认实力只认口气；
    /// 位子的分量在后头：兽波冲首领与同村决斗，一般人与弱者当不稳）。
    /// 政·三：市随位开——村长在位即有市（政·五功法价目、政·四田契）。
    /// </summary>
    public ChiefSeat ClaimChief(string location, Cultivator chief)
    {
        if (!_mortals.Contains(chief)) throw new InvalidOperationException("荒野无此人——不在册者立不了名分");
        _homeOf[chief.Id.Serial] = location; // 立名分即落脚此村
        var seat = _registry.Claim(location, chief.Id);
        if (!_markets.ContainsKey(location)) _markets[location] = new ChiefMarket(location);
        else _markets[location].ClearDeeds(); // 契随位走：新王登基，旧契作废
        _events.Add(new ChiefClaimed(Tick, chief.Id, location));
        return seat;
    }

    /// <summary>政·三：某地村长的坊市（无村长之地的市不开——位子在市才开）。</summary>
    public ChiefMarket? MarketOf(string location)
        => _markets.TryGetValue(location, out var m) && _registry.ChiefOf(location) is not null ? m : null;

    /// <summary>
    /// 镇·一：自立为镇长——位子自带，谁都可以当（与村长同构；镇长的市随位开）。
    /// </summary>
    public ChiefSeat ClaimMayor(string location, Cultivator mayor)
    {
        if (!_mortals.Contains(mayor)) throw new InvalidOperationException("荒野无此人——不在册者立不了名分");
        _homeOf[mayor.Id.Serial] = location;
        var seat = _registry.ClaimMayor(location, mayor.Id);
        if (!_markets.ContainsKey(location)) _markets[location] = new ChiefMarket(location);
        _events.Add(new MayorClaimed(Tick, mayor.Id, location));
        return seat;
    }

    /// <summary>
    /// 市·一：自立为市长——位子自带，谁都可以当（与村长/镇长同构；市长的市随位开）。
    /// </summary>
    public ChiefSeat ClaimCityLord(string location, Cultivator lord)
    {
        if (!_mortals.Contains(lord)) throw new InvalidOperationException("荒野无此人——不在册者立不了名分");
        _homeOf[lord.Id.Serial] = location;
        var seat = _registry.ClaimCity(location, lord.Id);
        if (!_markets.ContainsKey(location)) _markets[location] = new ChiefMarket(location);
        _events.Add(new CityLordClaimed(Tick, lord.Id, location));
        return seat;
    }

    /// <summary>
    /// 政·二：同地点决斗挑战在位村长——实力高者胜（＝灵气＋修为＋凡体血气），
    /// 败者身亡，随身灵气＋修为尽数归胜者（装不下的溢出归还钱包）——一缕不生不灭。
    /// </summary>
    public ChiefChallengeSettled ChallengeChief(string location, Cultivator challenger, Cultivator chief)
    {
        if (!_registry.IsChief(location, chief.Id))
            throw new InvalidOperationException($"此地在位者不是被挑战者");
        if (challenger.Id == chief.Id) throw new InvalidOperationException("不可自挑自");

        var challengerPower = challenger.Qi.Strands + challenger.Invested.Strands + _rules.MortalBloodPower;
        var chiefPower = chief.Qi.Strands + chief.Invested.Strands + _rules.MortalBloodPower;
        var winner = _registry.Challenge(location, challenger.Id, chief.Id, challengerPower, chiefPower);
        var loser = winner == challenger.Id ? chief : challenger;
        var victor = winner == challenger.Id ? challenger : chief;

        // 败者身亡：随身灵气＋修为尽数归胜者（人无蕴灵上限，全装得下）——物品可以拿走：
        // 灵石实物随胜者带走（2.7 遗产存续同型——死亡结算总则，DESIGN.md 政·二）
        var spoils = loser.TakeAll();
        var spoilsStones = loser.TakeStones();
        _mortals.Remove(loser);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(loser); // 市·六：人殁单消（挂单意向作废，零残留）
        _homeOf.Remove(loser.Id.Serial);
        if (spoils.IsPositive) victor.Receive(spoils);
        if (spoilsStones > 0) victor.ReceiveStones(spoilsStones);
        if (spoils.IsPositive)
            _ledger.RecordTransfer(Tick, loser.LedgerName, victor.LedgerName, spoils);

        // 位子易主则市随位走：挑战胜——旧王的市易手新王（库存即战利品的延伸——
        // 坊市本质是修士，村长的身家随位子易主）；契随位走——旧契作废
        if (winner == challenger.Id)
        {
            if (_markets.TryGetValue(location, out var m)) m.ClearDeeds();
        }

        var settled = new ChiefChallengeSettled(Tick, location, challenger.Id, chief.Id, winner, loser.Id,
            spoils, Qi.Zero, spoilsStones);
        _events.Add(settled);
        return settled;
    }

    /// <summary>
    /// 镇·二：镇长的市向村长的市收一船货（上行交易——货上行、石下行，两笔对价同刻皆平，
    /// 双方自愿没有征收环节；政·三的跨级形态）。<paramref name="crop"/> 收的是什么
    /// （三味药一村一船——合炼的料按味到货）。双方位子都要在——位子不在市不开。
    /// </summary>
    public (Qi Goods, int Stones) TownBuysFromVillage(string townLocation, string villageLocation,
        TownMarketRules? rules = null, string crop = ChiefMarket.MiscCrop)
    {
        var townMarket = MarketOf(townLocation) ?? throw new InvalidOperationException("镇长的位子空着——市不开");
        var villageMarket = MarketOf(villageLocation) ?? throw new InvalidOperationException("村长的位子空着——市不开");
        var (goods, stones) = TownTrade.BuyFromVillage(townMarket, villageMarket, rules ?? TownMarketRules.Standard, crop);
        if (goods.IsPositive) _events.Add(new TownTradeSettled(Tick, townLocation, villageLocation, goods, stones));
        return (goods, stones);
    }

    /// <summary>
    /// 市·二：市长的市向镇长的市收一船货（镇→市上行——与镇收村同型再上一级：
    /// 货上行、石下行，两笔对价同刻皆平，双钳同型；收货价与一船之量暂同镇型
    /// ——差价数值待拍板可调）。双方位子都要在——位子不在市不开。
    /// </summary>
    public (Qi Goods, int Stones) CityBuysFromTown(string cityLocation, string townLocation,
        TownMarketRules? rules = null, string crop = ChiefMarket.MiscCrop)
    {
        var cityMarket = MarketOf(cityLocation) ?? throw new InvalidOperationException("市长的位子空着——市不开");
        var townMarket = MarketOf(townLocation) ?? throw new InvalidOperationException("镇长的位子空着——市不开");
        var (goods, stones) = TownTrade.BuyFromVillage(cityMarket, townMarket, rules ?? TownMarketRules.Standard, crop);
        if (goods.IsPositive) _events.Add(new CityTradeSettled(Tick, cityLocation, townLocation, goods, stones));
        return (goods, stones);
    }

    /// <summary>
    /// 荒野演化一息：野草破土慢长（荒·一）→ 兽游荡而至（荒·二）→ 兽袭人（荒·二）
    /// → 兽波冲首领（政·一：额外一头直冲在位村长——位子是实的）
    /// → 岁月（修·四：12 息＝1 年——年龄长、门后冷却递减、寿尽坐化全额归还）。
    /// 人不自动修炼/破境——那是人的决定（Cultivate/Breakthrough 由编排驱动）。
    /// </summary>
    /// <summary>
    /// 村中开一块灵田（产业·灵田）：挂**天地之盘**——年成翻倍的增益自创世钱包划出；
    /// 田契自查于村长的市（无契不种——传 deedMarket 即启用接线）。
    /// </summary>
    public FarmPlot OpenFarm(string name, string crop = "杂粮", ChiefMarket? deedMarket = null)
    {
        var plot = new FarmPlot(FarmRules.Standard, _wallet, name, deedMarket, crop);
        plot.OnHarvested = farmer => // 涌·一：灵田之苦——首次丰收，收获者悟灵农诀（种田真的变快）
            EmergeKnowledge(EmergenceCatalog.FarmingManual, "灵田之苦——一年才一熟，产出太慢", farmer);
        _farms.Add(plot);
        return plot;
    }

    /// <summary>
    /// 涌·一：痛点生技艺——谁疼谁悟（矿死人→护矿阵 · 兽杀人→炼器诀 · 灵田→灵农诀 ·
    /// 三层卡→凝元丹方）。悟出记**一人**名册（知识不白给——扩散靠上架售诀/传授）；
    /// 一技一悟（技艺已在世，第二次痛点不再生）；知识不入灵气账。
    /// </summary>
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

    public void EvolveOneTick()
    {
        Tick++;

        // 修·四：岁月不饶人——年龄长一息、药力炼化到账、门后冷却递减；寿尽坐化（全额归还天地、位子悬空）
        for (var i = _mortals.Count - 1; i >= 0; i--)
        {
            var m = _mortals[i];
            m.AgeOneTick();
            var settled = m.TickDigest();
            if (settled.IsPositive) _events.Add(new WildsDigestSettled(Tick, m.Id, settled));
            if (m.GateCooldown > 0) m.GateCooldown--;
            if (m.HasLivedOut()) PassAway(m);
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

        // 政·一：兽波冲首领——有首领的地点，本轮兽波额外多一头直冲在位首领
        // （不占游荡上限；冲的是位子不是实力——被冲者恒为在位首领，胜负仍只看实力）。
        if (Tick % _rules.BeastArriveEveryTicks == 0)
        {
            foreach (var (location, seat) in ChiefSeats())
            {
                var chief = _mortals.FirstOrDefault(m => m.Id == seat.Chief);
                if (chief == null) continue;
                var qi = _rng.NextLong(_rules.ChiefHuntQiMin, _rules.ChiefHuntQiMax);
                var hunt = new WildsCarrier(false, RollWildGrade());
                BeastArrives(hunt, Qi.Min(Qi.Of(qi), _wallet.Balance), openingWave: false);
                hunt.HuntTarget = chief.Id; // 直冲首领：袭人时认人不挑最弱
                ChiefHuntsTotal++;
                _events.Add(new ChiefHuntArrived(Tick, chief.Id, location, hunt.Stored));
            }
        }

        // 荒·二：兽主动袭人（各自冷却；冲首领的兽认人，普通兽袭当前最弱——兽不等人进山，兽上门）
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

    /// <summary>在位首领座（地点 → 座）快照——兽波冲首领用。</summary>
    private IEnumerable<KeyValuePair<string, ChiefSeat>> ChiefSeats()
    {
        foreach (var (location, seat) in _registry.Seats())
            if (seat.HasChief) yield return new(location, seat);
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
    /// 直接服用生药（修士章「丹药与灵气来源」）：**慢而半损**——余缕当场散佚归还天地钱包
    /// （一缕不灭，但人亏掉大半），转化份额**蕴藏**体内（原料难化，两年炼化期满才转为
    /// 可用灵气——最初期有点用，正路是卖给镇里合炼成丹）。转化率数值待拍可调。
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
    /// 药力蕴藏、一年炼化；**按丹的品阶折层段**——对口丹全额，低丹高人打对折，
    /// 折掉的部分当场散佚归还天地钱包（一缕不灭——买错丹的学费）。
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
    /// 市·六【挂单坊市 · 喊价撮合】——挂卖单（2026-12-23 拍板「挂卖单。或者求购，挂买单。
    /// 这样一个交易所系统」）：**挂单是纯意向**（不锁货不锁金——意向不入任何账），
    /// 货还在卖家身上、石还在买家身上。挂出时先**对扫买单簿**（喊价交叉则成交——
    /// **按先挂方（买单）价格结算**，价降序吃对卖家最优），余量上卖单簿等客。
    /// 成交：货与石**点对点易主**（市只是喊价簿与场地，不碰钱不经手货）；
    /// 挂单人殁或拿不出对价——意向作废单消，零残留。
    /// </summary>
    public (Qi Sold, int StonesEarned) PlaceSellOrder(ChiefMarket market, Cultivator seller, Qi goods,
        double pricePerStrand, string crop = ChiefMarket.MiscCrop)
    {
        if (!goods.IsPositive || pricePerStrand <= 0) return (Qi.Zero, 0);
        var remain = goods.Strands;
        long sold = 0;
        var earned = 0;
        // 对扫买单簿：价降序（高价先吃）；买单价 ≥ 卖价才交叉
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
            // 成交那一刻验货付钱：石不够这单量就按石缩量（凑合成交），一缕都买不起则单消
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
    /// 市·六【挂单坊市 · 喊价撮合】——挂买单（求购）：挂出时先**对扫卖单簿**
    /// （喊价交叉则成交——**按先挂方（卖单）价格结算**，价升序吃对买家最优），
    /// 余量上买单簿等客（纯意向——喊买不核石，成交那一刻才付）。
    /// 挂卖人殁或货不足——按实有缩量/意向作废单消。
    /// </summary>
    public (Qi Bought, int StonesSpent) PlaceBuyOrder(ChiefMarket market, Cultivator buyer, Qi want,
        double pricePerStrand, string crop = ChiefMarket.MiscCrop)
    {
        if (!want.IsPositive || pricePerStrand <= 0) return (Qi.Zero, 0);
        var remain = want.Strands;
        long bought = 0;
        var spent = 0;
        // 对扫卖单簿：价升序（低价先吃）；卖单价 ≤ 买价才交叉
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
            // 成交那一刻验货：挂卖后货花掉了就按实有缩量；买家石不够也按石缩量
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
    /// 市·六【功法挂单 · 求购】——挂功法求购单（2026-12-23 拍板「没悟出来前，就一直有人求购」）：
    /// 纯意向不锁金、重挂即换价（一人一诀一单）。挂出时先**对扫架上孤本**（架上书在先
    /// ——按先挂方即架上书价结算，点对点归在世上架者）；无书或付不起则求购单挂着等
    /// （意向不灭——成交那一刻才付）。成交即习得（孤本易主）。
    /// </summary>
    public bool PlaceManualBuyOrder(ChiefMarket market, Cultivator buyer, string manualName, int bidStones)
    {
        if (bidStones <= 0) return false;
        var order = new ManualBuyOrder { Buyer = buyer, BidStones = bidStones };
        market.PlaceManualBuyOrder(order, manualName); // 上簿/换价——求购在先（没悟出来前就一直有人求购）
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
    /// 市·六【功法挂单 · 上架即对扫】——悟出者把孤本摆上书架（2026-12-23 拍板「悟出来，
    /// 就立马卖出呀」＋「没悟出来前，就一直有人求购，这样悟出来后，就能立马卖出交易」）：
    /// 上架那一刻**对扫求购簿**（价降序吃对卖家最优；求购价 ≥ 上架价才交叉——**按先挂方
    /// （求购单）价格结算**，付不起的跳过不删——求购意向不灭），成交对价**点对点归悟者**
    /// （市不经手——悟者从卖诀得利）；无人交叉则孤本在架上等客（挂上了就挂上了
    /// ——2026-12-23 拍板「书不随人灭」：悟者殁后书留架，此后成交对价回收，
    /// 知识永远不会灭）。一人一本：此为悟者手上唯一一本，卖出即没了。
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
    /// 修·一：本层需求（**灵根折算后**——需求÷倍率：资质决定消化速度，不生一缕）。
    /// </summary>
    public long RootNeedOf(Cultivator mortal)
    {
        var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
        return Math.Max(1, (long)Math.Round(need / mortal.Root.Mult));
    }

    /// <summary>
    /// 修·一：小层修炼——攒满本层需求（灵根折算后）掷小层成数（92/85/75，稳步）：
    /// 成则炼入修为、层进一；败则灵气分毫不动（原地再试——同境之内无门，只有台阶）。
    /// **无诀不炼**（2026-12-23 拍板「修炼必须知识」）：吐纳诀不在手，攒满也不掷
    /// ——灵气在身可用（防身/交易），但炼不成修为（散气不入脉，层进封死）。
    /// 末层已满不是这里的事——那是大境界之门（<see cref="Breakthrough"/>）。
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
            //（憋出：谁满谁疼谁悟，悟出即解封；此掷仍不掷——败后才开窍，下一息才入门）。
            // 一技一悟：此后气满者再无涌现——后来者只能靠交易（孤本/受业）得诀。
            EmergeKnowledge(EmergenceCatalog.BreathingManual, "气满压不成修——攒满一身压不动，憋出吐纳诀", mortal);
            return CultivateResult.NoManual; // 无诀不炼：攒满也不掷（这一息仍封死）
        }
        var cfg = _ladder.Realms[mortal.RealmIndex];
        if (_rng.NextDouble() >= cfg.BreakChance) return CultivateResult.LayerChanceMissed; // 稳步：败不损
        mortal.Refine(Qi.Of(need));
        mortal.AdvanceLayer();
        _events.Add(new RealmLayerCultivated(Tick, mortal.Id, cfg.Name, mortal.Layer, Qi.Of(need)));
        if (mortal.RealmIndex == 0 && mortal.Layer == 3) // 涌·一：练气三层——Tier 升中段，灵稻半效显形（中期的饭没了）
            EmergeKnowledge(EmergenceCatalog.Tier1PillRecipe, "练气三层卡住——灵稻半效，中期无饭", mortal);
        return CultivateResult.Advanced;
    }

    /// <summary>
    /// 受业入册（修·一知识入口——涌现事件与测试播种同路：功法记入个人名册，
    /// 知识不入灵气账）。买诀（ChiefMarket.BuyManual）同型走 LearnManual。
    /// </summary>
    public void ReceiveManual(Cultivator mortal, string manualName) => mortal.LearnManual(manualName);

    /// <summary>
    /// 修·二：门内成数（只读——DESIGN 修士章窗口公式）：
    /// 窗前 ×0.1（火候未到）· 窗内 ×1.0（黄金窗口）· 窗后 exp(−(age−w1)/τ)（指数衰减）。
    /// 最终成数＝门 p × factor（→筑基 60% · →金丹 45%）。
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
    /// 修·二：闯大境界之门——**两段式：服丹在先、破关在后**（2026-12-23 拍板
    /// 「丹药需要炼化时间——否则突破没瓶颈」）：
    ///   第一段：前置依次核——末层 / 攒满（灵根折算后，**蕴藏不计**） / 限次 / 冷却 /
    ///   **吃丹硬前置**（→筑基吃筑基丹、→金丹吃九转金丹：不吃丹，灵气攒得再满也进不了门）；
    ///   服丹即**蕴藏**（入口不退）→ 闭关（Retreating，本息不掷）；
    ///   第二段：炼化期满药力到账、门丹在身（HadGatePill）→ 掷骰；
    ///   成：末层需求炼入修为、境界晋升、寿元抬至新境上限（修·三）；
    ///   败：攒份六成溃散归还天地钱包（四成留体——重试重攒）、限次记一、门后冷却开始，
    ///   门丹记名清零（再闯再服新丹）。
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
                _wallet.Receive(pillWasted); // 门丹（三阶）高于末层修士（二段）——通常全额；错配丹折掉的部分散归天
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
    /// 修·四：寿尽坐化（12 息＝1 年——凡人 80 年，破境延寿）：灵气＋已炼修为**全额归还天地**、
    /// 位子悬空（位子不随人走）；灵石实物遗落原地（枚数账体外——谁到谁拿是后续拾遗规则）。
    /// </summary>
    private void PassAway(Cultivator mortal)
    {
        var returned = mortal.TakeAll();
        var stonesLeft = mortal.TakeStones();
        var home = _homeOf.TryGetValue(mortal.Id.Serial, out var h) ? h : "";
        if (returned.IsPositive)
        {
            _wallet.Receive(returned);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, returned);
        }
        if (_registry.IsChiefAt(mortal, out var location)) _registry.Vacate(location, mortal.Id);
        _mortals.Remove(mortal);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(mortal); // 市·六：人殁单消（挂单意向作废，零残留）
        _homeOf.Remove(mortal.Id.Serial);
        PassedAwayTotal++;
        _events.Add(new WildsMortalPassedAway(Tick, mortal.Id, mortal.LedgerName, home, returned, stonesLeft));
        if (stonesLeft > 0) // 涌·一：矿上死人、灵石遗落——持石最多的幸存者憋出护矿阵
            EmergeKnowledge(EmergenceCatalog.MineGuardArray, "矿上死人，灵石遗落原地", RichestAlive());
    }

    /// <summary>
    /// 兽袭指定的人（政·一：冲首领的兽不挑最弱——被冲者恒为在位首领；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// </summary>
    private void AttackTarget(WildsCarrier beast, Cultivator target)
    {
        var targetPower = target.Qi.Strands + target.Invested.Strands + _rules.MortalBloodPower;
        var beastPower = beast.Stored.Strands;
        if (targetPower >= beastPower)
        {
            // 人胜兽亡：兽躯蕴灵易主为人——**杀兽即吞（当场进入炼化·修炼中）**：
            // 妖兽是行走的熟粮（活时炼好的现成灵气——全额口径），但吞下也要两年才化；
            // 蕴藏期间不计战力（下一头兽来时人还没变强）；兽躯是凡品野食——
            // 高段修士吞低阶妖兽按层段折扣吸收，折掉的部分当场散佚归天（一缕不灭）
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
            _events.Add(new WildsBeastSlain(Tick, target.Id, beast.Grade, loot));
        }
        else
        {
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包；
            // 灵石实物遗落原地（死亡结算总则「物品可以拿走」——兽不吃实物）
            var eaten = target.TakeAll();
            var stonesLeft = target.TakeStones();
            _mortals.Remove(target);
            foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(target); // 市·六：人殁单消（挂单意向作废，零残留）
            DevouredTotal++;
            if (_registry.IsChiefAt(target, out var location)) _registry.Vacate(location, target.Id); // 位子悬空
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
            var power = m.Qi.Strands + m.Invested.Strands + _rules.MortalBloodPower;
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
        foreach (var b in _beasts) beastHold += b.Stored.Strands;
        long mortalHold = 0;
        foreach (var m in _mortals)
        {
            mortalHold += m.Qi.Strands + m.Invested.Strands + m.Digesting.Strands; // 蕴藏药力占盘
            foreach (var pill in m.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
        }
        // 政·三：村长的市收的货（坊市本质是修士——粮仓＋丹架计入持有）
        long granaryHold = 0;
        foreach (var mkt in _markets.Values)
        {
            granaryHold += mkt.Granary.Strands;
            foreach (var pill in mkt.PillShelf) granaryHold += pill.Qi.Strands; // 丹架——成品亦载体
        }
        var error = InitialPool.Strands
                    - _wallet.Balance.Strands
                    - herbHold - beastHold - mortalHold - granaryHold;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}
