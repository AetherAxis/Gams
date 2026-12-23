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
    private long _nextId = 1;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildsCarrier> Herbs => _herbs;
    public IReadOnlyList<WildsCarrier> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _mortals;
    public SettlementRegistry Registry => _registry;
    public long HerbGatheredTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }
    public long ChiefHuntsTotal { get; private set; }

    public WildsWorld(WildsRules rules, Qi initialPool, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
    }

    /// <summary>凡人降生荒野（0 灵气——人不开局带盘，冷启动全靠野草与野怪波）。</summary>
    public Cultivator BirthMortal(string name, string? location = null)
    {
        var mortal = new Cultivator(new CultivatorId(_nextId++), name,
            new SpiritRoot("凡品灵根", 1.0, 34), 960);
        _mortals.Add(mortal);
        if (location != null) _homeOf[mortal.Id.Serial] = location;
        return mortal;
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
    /// → 兽波冲首领（政·一：额外一头直冲在位村长——位子是实的）。
    /// 人不自动做事——修炼与采集是人的决定，由世界编排／后续规则驱动。
    /// </summary>
    public void EvolveOneTick()
    {
        Tick++;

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
    /// 直接服用生药（修士章「丹药与灵气来源」）：**转化率低**——吃下只得转化份额入体，
    /// 余缕散佚归还天地钱包（一缕不灭，但人亏掉大半——最初期有点用，
    /// 正路是卖给镇里合炼成丹）。转化率数值待拍可调。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatRawHerb(Cultivator eater, Qi herb, int conversionPercent)
    {
        var (ingested, wasted) = eater.EatRawHerb(herb, conversionPercent);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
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
            // 人胜兽亡：兽躯蕴灵易主为人（战利品）
            var loot = beast.TakeAll();
            _beasts.Remove(beast);
            BeastsSlainTotal++;
            target.Receive(loot);
            _ledger.RecordTransfer(Tick, "游兽", target.LedgerName, loot);
            _events.Add(new WildsBeastSlain(Tick, target.Id, beast.Grade, loot));
        }
        else
        {
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包
            var eaten = target.TakeAll();
            _mortals.Remove(target);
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
            _events.Add(new WildsCultivatorDevoured(Tick, target.Id, beast.Grade, Qi.Of(absorbed), overflow));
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
            mortalHold += m.Qi.Strands + m.Invested.Strands;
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
