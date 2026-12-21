using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Flora;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Mountains;

/// <summary>
/// 村落安全规则（DESIGN.md 2.11 第 10 条）：妖兽袭击前先「数人」——
/// 同一地界修士人数达到阈值（草案 ≥3，对应现有 POP_FLOOR），
/// 或聚落总实力（灵气＋修为之和）压过最强妖兽，妖兽便不敢来犯；
/// 人少或落单则被袭击、甚至被吃掉。安全区本身不产一缕灵气，只改变妖兽行为。
/// 妖兽饱食后进入 SatiationTicks 息消化期：不在数息内把落单幸存者连吃至绝户，
/// 给幸存者聚拢成村的窗口（对应游戏本体 settlement_cd）。
/// </summary>
public sealed record SettlementRules(
    int SafeCultivatorCount = 3,
    long BeastIntakePerTick = 10,
    int SatiationTicks = 90)
{
    public static SettlementRules Standard => new();
}

/// <summary>聚落周边的一头妖兽（按品阶有蕴灵上限）。</summary>
public sealed class SettlementBeast
{
    private long _carryMicro;

    public int Grade { get; }
    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    public SettlementBeast(int grade) => Grade = GradeRules.Clamp(grade);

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
/// 聚落（聚合根）——人聚成村、人散为山：
/// 开局修士散落荒野，妖兽按「数人」结果欺凌落单者；幸存者聚拢到人数过线（≥3）
/// 或总实力压过妖兽，妖兽退避，聚落周边成为安全区；若人口凋零跌破阈值，妖兽又回来。
///
/// 账：聚落/安全区不产也不耗一缕灵气；妖兽自聚落环境钱包吸灵，
/// 吃人时修士随身灵气＋修为转入妖兽（装不下的溢出部分 Deposit 归还环境），
/// 人胜则妖兽蕴灵尸解 Deposit 归还环境。恒等式：
/// 立账之盘 == 环境钱包 + 修士持有（灵气＋修为） + 妖兽蕴灵。
/// </summary>
public sealed class Settlement
{
    private readonly SettlementRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<Cultivator> _members = new();
    private readonly List<SettlementBeast> _beasts = new();
    private long _nextId = 1;
    private long _satiatedUntilTick;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public bool IsSafe { get; private set; } = true;
    public long AttacksTotal { get; private set; }
    public long MembersEatenTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<Cultivator> Members => _members;
    public IReadOnlyList<SettlementBeast> Beasts => _beasts;

    public Settlement(SettlementRules rules, Qi initialPool)
    {
        _rules = rules;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
    }

    /// <summary>从环境生出/吸纳一名聚落修士（灵气自环境钱包划入，账目来路要正）。</summary>
    public Cultivator SettleMember(string name, Qi qi, Qi invested = default)
    {
        var total = qi + invested;
        var actual = Qi.Min(total, _wallet.Balance);
        if (actual.IsPositive)
        {
            _wallet.Withdraw(actual);
            _ledger.RecordDraw(Tick, "聚落环境", actual);
        }
        var member = new Cultivator(new CultivatorId(_nextId++), name,
            new SpiritRoot("凡品灵根", 1.0, 34), 960);
        if (actual.IsPositive)
        {
            member.Receive(actual);
            var inv = Qi.Min(invested, actual);
            if (inv.IsPositive) member.Refine(inv);
        }
        _members.Add(member);
        return member;
    }

    /// <summary>环境里游荡来一头妖兽（蕴灵自环境钱包划入，按品阶上限吸灵）。</summary>
    public SettlementBeast SettleBeast(int grade, Qi stored)
    {
        var beast = new SettlementBeast(grade);
        var actual = Qi.Min(stored, _wallet.Balance);
        if (actual.IsPositive)
        {
            _wallet.Withdraw(actual);
            _ledger.RecordDraw(Tick, "聚落环境", actual);
            beast.Grow(actual);
        }
        _beasts.Add(beast);
        return beast;
    }

    /// <summary>修士离开/坐化归环境（人口跌破安全阈值时，妖兽会回来）。</summary>
    public void RemoveMemberToEnvironment(Cultivator member)
    {
        if (!_members.Remove(member)) return;
        var returned = member.TakeAll();
        if (returned.IsPositive)
        {
            _wallet.Receive(returned);
            _ledger.RecordDeposit(Tick, member.LedgerName, returned);
        }
    }

    /// <summary>演化一息：妖兽吸灵 → 按人数/总实力判定安全 → 不安全则最强妖兽袭最弱一人。</summary>
    public void EvolveOneTick()
    {
        Tick++;

        foreach (var beast in _beasts)
        {
            var want = beast.AccumulateIntake(_rules.BeastIntakePerTick * Qi.MicroPerStrand);
            if (want <= 0) continue;
            var room = beast.Cap.Strands - beast.Stored.Strands;
            if (room <= 0) continue;
            var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
            if (give <= 0) continue;
            _wallet.Withdraw(Qi.Of(give));
            beast.Grow(Qi.Of(give));
            _ledger.RecordDraw(Tick, "妖兽", Qi.Of(give));
        }

        // 妖兽「数人」：人数过线或总实力压过最强妖兽 → 不敢来犯
        if (_beasts.Count == 0)
        {
            IsSafe = true;
            return;
        }
        long strongest = 0;
        SettlementBeast? alpha = null;
        foreach (var b in _beasts)
        {
            if (b.Stored.Strands > strongest)
            {
                strongest = b.Stored.Strands;
                alpha = b;
            }
        }
        long groupPower = 0;
        foreach (var m in _members)
            groupPower += m.Qi.Strands + m.Invested.Strands;
        IsSafe = _members.Count >= _rules.SafeCultivatorCount || groupPower >= strongest;
        if (IsSafe || alpha == null || _members.Count == 0) return;
        if (Tick < _satiatedUntilTick) return; // 妖兽饱食消化中：幸存者得以聚拢

        // 落单/人少：妖兽袭击最弱的修士
        Cultivator? weakest = null;
        long weakestPower = long.MaxValue;
        foreach (var m in _members)
        {
            var power = m.Qi.Strands + m.Invested.Strands;
            if (power < weakestPower)
            {
                weakestPower = power;
                weakest = m;
            }
        }
        if (weakest == null) return;
        AttacksTotal++;
        var beastPower = alpha.Stored.Strands;
        if (beastPower > weakestPower)
        {
            // 兽胜人亡：修士随身灵气＋修为转入妖兽，装不下的溢出部分归还环境（不增不减）
            var eaten = weakest.TakeAll();
            _members.Remove(weakest);
            MembersEatenTotal++;
            var room = Math.Max(0, alpha.Cap.Strands - alpha.Stored.Strands);
            var absorbed = Math.Min(eaten.Strands, room);
            if (absorbed > 0)
            {
                alpha.Grow(Qi.Of(absorbed));
                _ledger.RecordTransfer(Tick, weakest.LedgerName, "妖兽", Qi.Of(absorbed));
            }
            var overflow = Qi.Of(eaten.Strands - absorbed);
            if (overflow.IsPositive)
            {
                _wallet.Receive(overflow);
                _ledger.RecordDeposit(Tick, weakest.LedgerName, overflow);
            }
        }
        else
        {
            // 人胜兽亡：妖兽蕴灵尸解归还环境（没有战利品）
            var returned = alpha.TakeAll();
            _beasts.Remove(alpha);
            BeastsSlainTotal++;
            if (returned.IsPositive)
            {
                _wallet.Receive(returned);
                _ledger.RecordDeposit(Tick, "妖兽", returned);
            }
        }
        _satiatedUntilTick = Tick + _rules.SatiationTicks;
    }

    public FieldAudit Audit()
    {
        long memberHold = 0;
        foreach (var m in _members) memberHold += m.Qi.Strands + m.Invested.Strands;
        long beastHold = 0;
        foreach (var b in _beasts) beastHold += b.Stored.Strands;
        var error = InitialPool.Strands
                    - _wallet.Balance.Strands
                    - memberHold - beastHold;
        return new FieldAudit(Tick, error);
    }
}
