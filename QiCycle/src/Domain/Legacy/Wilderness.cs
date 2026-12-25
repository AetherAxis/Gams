using QiCycle.Domain.Farming;
using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Legacy;

public enum ExpeditionOutcome
{
    Cooldown,
    Empty,
    Herb,
    Beast,
    Mishap,
}

/// <summary>一次进山的结果（珍稀程度与品阶只改概率与上限，不改守恒账）。</summary>
public sealed record ExpeditionResult(
    ExpeditionOutcome Outcome,
    int Grade,
    Qi Qi,
    bool Died,
    bool Injured,
    long Tick);

/// <summary>
/// 进山规则（DESIGN.md 2.11 第 0、2 条，v14 2.12 降权）：
/// 进山占一程脚力（冷却），去了才知道遇到什么——空手 25% / 灵药 35% / 灵兽 25% / 山险 15%；
/// 狩猎灵兽按品阶有陨落风险 10% / 25% / 50%；山险 30% 重则陨落，否则负伤。
/// v14「技艺与分工」：个人野采只是补充，散生槽位与吸灵速率下调（灵药 2 槽 8/息、灵兽 1 槽 6/息），
/// 让位给药圃（灵农）、矿脉（雇工）与丹符（技艺）。
/// </summary>
public sealed record WildernessRules(
    int EncounterCooldownTicks = 10,
    int EmptyWeight = 25,
    int HerbWeight = 35,
    int BeastWeight = 25,
    int MishapWeight = 15,
    int HerbSlots = 2,
    int BeastSlots = 1,
    long HerbIntakePerTick = 8,
    long BeastIntakePerTick = 6,
    int RespawnEveryTicks = 30,
    int MishapLethalPercent = 30)
{
    public static WildernessRules Standard => new();
}

/// <summary>野外散生载体（一株灵药 / 一头灵兽）——自山野钱包吸灵，遇到即整株/整头易主。</summary>
public sealed class WildCarrier
{
    private long _carryMicro;

    public bool IsHerb { get; }
    public int Grade { get; }
    public Qi Stored { get; private set; }

    internal WildCarrier(bool isHerb, int grade)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
    }

    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    internal long AccumulateIntake(long microPerTick)
    {
        _carryMicro += microPerTick;
        var whole = _carryMicro / Qi.MicroPerStrand;
        _carryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    internal void Grow(Qi amount) => Stored += amount;

    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        return stored;
    }
}

/// <summary>
/// 山野（聚合根·野外入口）——进山才有遭遇，产出全是山野自家载体里长出来的灵气：
/// 散生灵植、灵兽自山野钱包 Draw，进山遇到即整株/整头易主给探索者；
/// 遇险陨落则探索者随身灵气＋修为 Deposit 归还山野钱包（与坐化同一条账）。
///
/// 恒等式（逐息核验）：山野立账之盘 == 山野钱包 + 灵植蕴灵 + 灵兽蕴灵 + 探索者持有（灵气＋修为）。
/// 进山本身、空手、负伤都不产一缕灵气；灵药一颗一颗、一趟至多一株——野采不靠谱。
/// </summary>
public sealed class Wildland
{
    private readonly WildernessRules _rules;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<WildCarrier> _herbs = new();
    private readonly List<WildCarrier> _beasts = new();

    public Qi InitialPool { get; }
    public Qi ExternalIn { get; private set; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildCarrier> Herbs => _herbs;
    public IReadOnlyList<WildCarrier> Beasts => _beasts;
    public long ExpeditionsTotal { get; private set; }
    public long EmptyTotal { get; private set; }
    public long HerbsGatheredTotal { get; private set; }
    public long BeastsHuntedTotal { get; private set; }
    public long HunterDeathsTotal { get; private set; }
    public long MishapsTotal { get; private set; }
    public long MishapDeathsTotal { get; private set; }
    public Qi HarvestedQiTotal { get; private set; }

    private int _cooldown;

    public Wildland(WildernessRules rules, Qi initialPool, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
        for (var i = 0; i < rules.HerbSlots; i++)
            _herbs.Add(new WildCarrier(true, RollWildGrade()));
        for (var i = 0; i < rules.BeastSlots; i++)
            _beasts.Add(new WildCarrier(false, RollWildGrade()));
    }

    /// <summary>探索者带着随身灵气入山（外部带入——核账记入来源；陨落时全额 Deposit 进山野钱包）。</summary>
    public void RegisterExternalWealth(Qi amount) => ExternalIn += amount;

    /// <summary>野外品阶分布：下品为主，中品渐少，上品偶见（70% / 25% / 5%）。</summary>
    private int RollWildGrade()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 70 ? 0 : roll <= 95 ? 1 : 2;
    }

    /// <summary>
    /// 山野演化一息：野外载体自山野钱包吸灵（上限按三品总表），空位节律补生，冷却递减。
    /// v14：hunterBonusPercent 为猎户群体加成（只提速，受品阶上限与环境余额钳制；默认 0 保持旧行为）。
    /// </summary>
    public void EvolveOneTick(int hunterBonusPercent = 0)
    {
        Tick++;
        if (_cooldown > 0) _cooldown--;

        var bonusPercent = Math.Max(0, hunterBonusPercent);
        var herbMicroPerTick = _rules.HerbIntakePerTick * Qi.MicroPerStrand * (100 + bonusPercent) / 100;
        var beastMicroPerTick = _rules.BeastIntakePerTick * Qi.MicroPerStrand * (100 + bonusPercent) / 100;
        foreach (var herb in _herbs)
            Intake(herb, herbMicroPerTick);
        foreach (var beast in _beasts)
            Intake(beast, beastMicroPerTick);

        if (Tick % _rules.RespawnEveryTicks == 0)
        {
            if (_herbs.Count < _rules.HerbSlots)
                _herbs.Add(new WildCarrier(true, RollWildGrade()));
            if (_beasts.Count < _rules.BeastSlots)
                _beasts.Add(new WildCarrier(false, RollWildGrade()));
        }
    }

    private void Intake(WildCarrier carrier, long microPerTick)
    {
        var want = carrier.AccumulateIntake(microPerTick);
        if (want <= 0) return;
        var room = carrier.Cap.Strands - carrier.Stored.Strands;
        if (room <= 0) return;
        var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
        if (give <= 0) return;
        _wallet.Withdraw(Qi.Of(give));
        carrier.Grow(Qi.Of(give));
        _ledger.RecordDraw(Tick, carrier.IsHerb ? "山野灵药" : "山野灵兽", Qi.Of(give));
    }

    /// <summary>进山一趟：先占冷却；按遭遇表掷骰，遇药采一株、遇兽猎一头（有陨落风险）、遇险或伤或亡。</summary>
    public ExpeditionResult EnterMountain(Cultivator explorer)
    {
        if (_cooldown > 0)
            return new ExpeditionResult(ExpeditionOutcome.Cooldown, 0, Qi.Zero, false, false, Tick);
        _cooldown = _rules.EncounterCooldownTicks;
        ExpeditionsTotal++;

        var total = _rules.EmptyWeight + _rules.HerbWeight + _rules.BeastWeight + _rules.MishapWeight;
        var roll = _rng.NextLong(1, total);

        // 空手：白走一程
        if (roll <= _rules.EmptyWeight)
        {
            EmptyTotal++;
            _events.Add(new ExpeditionEmpty(Tick, explorer.Id));
            return new ExpeditionResult(ExpeditionOutcome.Empty, 0, Qi.Zero, false, false, Tick);
        }

        // 灵药：一株散生灵药（下品为主）——整株易主，采完这一株就没有
        roll -= _rules.EmptyWeight;
        if (roll <= _rules.HerbWeight)
        {
            var herb = PickCarrier(_herbs);
            if (herb == null)
            {
                EmptyTotal++;
                return new ExpeditionResult(ExpeditionOutcome.Empty, 0, Qi.Zero, false, false, Tick);
            }
            var qi = herb.TakeAll();
            _herbs.Remove(herb);
            explorer.Receive(qi);
            HerbsGatheredTotal++;
            HarvestedQiTotal += qi;
            _ledger.RecordTransfer(Tick, "山野灵药", explorer.LedgerName, qi);
            _events.Add(new ExpeditionHerbGathered(Tick, explorer.Id, herb.Grade, qi));
            return new ExpeditionResult(ExpeditionOutcome.Herb, herb.Grade, qi, false, false, Tick);
        }

        // 灵兽：有陨落风险，品阶越高越险——下品 10% / 中品 25% / 上品 50%
        roll -= _rules.HerbWeight;
        if (roll <= _rules.BeastWeight)
        {
            var beast = PickCarrier(_beasts);
            if (beast == null)
            {
                EmptyTotal++;
                return new ExpeditionResult(ExpeditionOutcome.Empty, 0, Qi.Zero, false, false, Tick);
            }
            var deathPercent = GradeRules.HuntDeathRiskPercent(beast.Grade);
            if (_rng.NextLong(1, 100) <= deathPercent)
            {
                var returned = explorer.TakeAll();
                if (returned.IsPositive)
                {
                    _wallet.Receive(returned);
                    _ledger.RecordDeposit(Tick, explorer.LedgerName, returned);
                }
                HunterDeathsTotal++;
                _events.Add(new ExpeditionHunterDied(Tick, explorer.Id, beast.Grade, returned));
                return new ExpeditionResult(ExpeditionOutcome.Beast, beast.Grade, Qi.Zero, true, false, Tick);
            }
            var qi = beast.TakeAll();
            _beasts.Remove(beast);
            explorer.Receive(qi);
            BeastsHuntedTotal++;
            HarvestedQiTotal += qi;
            _ledger.RecordTransfer(Tick, "山野灵兽", explorer.LedgerName, qi);
            _events.Add(new ExpeditionBeastHunted(Tick, explorer.Id, beast.Grade, qi));
            return new ExpeditionResult(ExpeditionOutcome.Beast, beast.Grade, qi, false, false, Tick);
        }

        // 山险：重则陨落（与坐化同账），轻则负伤——不产一缕灵气
        _ = roll;
        MishapsTotal++;
        if (_rng.NextLong(1, 100) <= _rules.MishapLethalPercent)
        {
            var returned = explorer.TakeAll();
            if (returned.IsPositive)
            {
                _wallet.Receive(returned);
                _ledger.RecordDeposit(Tick, explorer.LedgerName, returned);
            }
            MishapDeathsTotal++;
            _events.Add(new ExpeditionHunterDied(Tick, explorer.Id, -1, returned));
            return new ExpeditionResult(ExpeditionOutcome.Mishap, 0, Qi.Zero, true, false, Tick);
        }
        _events.Add(new ExpeditionInjured(Tick, explorer.Id));
        return new ExpeditionResult(ExpeditionOutcome.Mishap, 0, Qi.Zero, false, true, Tick);
    }

    private WildCarrier? PickCarrier(List<WildCarrier> carriers)
    {
        if (carriers.Count == 0) return null;
        // 只挑已吸到灵气的载体（空壳未长成不算收获）
        var idx = (int)_rng.NextLong(0, carriers.Count - 1);
        for (var k = 0; k < carriers.Count; k++)
        {
            var c = carriers[(idx + k) % carriers.Count];
            if (c.Stored.IsPositive) return c;
        }
        return null;
    }

    public FieldAudit Audit(Cultivator explorer)
    {
        long herbHold = 0;
        foreach (var h in _herbs) herbHold += h.Stored.Strands;
        long beastHold = 0;
        foreach (var b in _beasts) beastHold += b.Stored.Strands;
        var error = InitialPool.Strands + ExternalIn.Strands
                    - _wallet.Balance.Strands
                    - herbHold - beastHold
                    - explorer.Qi.Strands - explorer.Invested.Strands;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}
