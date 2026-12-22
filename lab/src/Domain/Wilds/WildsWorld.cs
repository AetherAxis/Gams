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
    private long _nextId = 1;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildsCarrier> Herbs => _herbs;
    public IReadOnlyList<WildsCarrier> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _mortals;
    public long HerbGatheredTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }

    public WildsWorld(WildsRules rules, Qi initialPool, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
    }

    /// <summary>凡人降生荒野（0 灵气——人不开局带盘，冷启动全靠野草与野怪波）。</summary>
    public Cultivator BirthMortal(string name)
    {
        var mortal = new Cultivator(new CultivatorId(_nextId++), name,
            new SpiritRoot("凡品灵根", 1.0, 34), 960);
        _mortals.Add(mortal);
        return mortal;
    }

    /// <summary>
    /// 荒野演化一息：野草破土慢长（荒·一）→ 兽游荡而至（荒·二）→ 兽袭人（荒·二）。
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

        // 荒·二：兽主动袭人（各自冷却；到点即袭当前最弱——兽不等人进山，兽上门）
        for (var i = _beasts.Count - 1; i >= 0; i--)
        {
            var beast = _beasts[i];
            if (beast.AttackCooldown > 0)
            {
                beast.AttackCooldown--;
                continue;
            }
            if (_mortals.Count == 0) break;
            AttackWeakest(beast);
        }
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

        var beastPower = beast.Stored.Strands;
        if (weakestPower >= beastPower)
        {
            // 人胜兽亡：兽躯蕴灵易主为人——冷启动野怪波的意义（送头即送启动资源）
            var loot = beast.TakeAll();
            _beasts.Remove(beast);
            BeastsSlainTotal++;
            weakest.Receive(loot);
            _ledger.RecordTransfer(Tick, "游兽", weakest.LedgerName, loot);
            _events.Add(new WildsBeastSlain(Tick, weakest.Id, beast.Grade, loot));
        }
        else
        {
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包
            var eaten = weakest.TakeAll();
            _mortals.Remove(weakest);
            DevouredTotal++;
            var room = Math.Max(0, beast.Cap.Strands - beast.Stored.Strands);
            var absorbed = Math.Min(eaten.Strands, room);
            if (absorbed > 0)
            {
                beast.Grow(Qi.Of(absorbed));
                _ledger.RecordTransfer(Tick, weakest.LedgerName, "游兽", Qi.Of(absorbed));
            }
            var overflow = Qi.Of(eaten.Strands - absorbed);
            if (overflow.IsPositive)
            {
                _wallet.Receive(overflow);
                _ledger.RecordDeposit(Tick, weakest.LedgerName, overflow);
            }
            _events.Add(new WildsCultivatorDevoured(Tick, weakest.Id, beast.Grade, Qi.Of(absorbed), overflow));
        }
        beast.AttackCooldown = _rules.BeastAttackCooldownTicks; // 袭后饱食冷却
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
        foreach (var m in _mortals) mortalHold += m.Qi.Strands + m.Invested.Strands;
        var error = InitialPool.Strands
                    - _wallet.Balance.Strands
                    - herbHold - beastHold - mortalHold;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}
