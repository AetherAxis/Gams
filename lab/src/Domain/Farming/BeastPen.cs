using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Farming;

/// <summary>
/// 兽栏规则（DESIGN.md 2.11 第 3 条）：栏中灵兽按品阶有蕴灵上限（1000/2000/3000），
/// 仍自环境吸灵；灵牛等把吸灵与饲料之灵转成灵肥，沉淀于肥池（载体持有）。
/// 灵肥是转移不是产出：每一缕肥都从灵兽蕴灵或饲料里挪过来，一缕不添。
/// 种田好手（helper）在栏即给农事加成——只加速吸灵/收割，不增总量。
/// </summary>
public sealed record BeastPenRules(
    long IntakePerBeastPerTick = 6,
    long FertilizerPerBeastPerTick = 2)
{
    public static BeastPenRules Standard => new();
}

/// <summary>栏中灵兽：品阶决定上限、灵肥产量与农事加成。</summary>
public sealed class PenBeast
{
    public int Grade { get; }
    public bool IsFarmHelper { get; }
    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    public PenBeast(int grade, bool isFarmHelper = false)
    {
        Grade = GradeRules.Clamp(grade);
        IsFarmHelper = isFarmHelper;
    }

    internal void Grow(Qi amount) => Stored += amount;

    internal Qi Withdraw(Qi amount)
    {
        var give = Qi.Min(amount, Stored);
        Stored -= give;
        return give;
    }
}

/// <summary>
/// 兽栏（聚合根·玩家养殖产业）——捕获的灵兽整头转入栏中（实物载体易主，不在栏内凭空生灵气）：
///   • 入栏 ExternalIn 记捕获时随兽转入的蕴灵（自山野转移而来）；
///   • 每息：灵兽自钱包 Draw 吸灵至品阶上限；同时把等量蕴灵转为灵肥（Pool 内转移）；
///   • 喂食：以饲料（OwnerFeed，自钱包划出或外部转入）喂兽，仅易主不改总量；
///   • 施肥：Pool → AppliedToSoil（土壤改土沉淀，仍是持有，不入黑洞）。
/// 恒等式：立账之盘 + 捕获转入 == 钱包 + 灵兽蕴灵 + 灵肥池 + 饲料 + 改土沉淀。
/// </summary>
public sealed class BeastPen
{
    private readonly BeastPenRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<PenBeast> _beasts = new();

    public Qi InitialPool { get; }
    public Qi ExternalIn { get; private set; }
    public Qi FertilizerPool { get; private set; }
    public Qi OwnerFeed { get; private set; }
    public Qi AppliedToSoil { get; private set; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<PenBeast> Beasts => _beasts;

    /// <summary>种田好手加成（只作农事提速倍率，不产灵气）：每头帮手按其品阶提供 +1/2/3 成。</summary>
    public int FarmHelperBonusPercent
    {
        get
        {
            var pct = 0;
            foreach (var b in _beasts)
                if (b.IsFarmHelper) pct += 10 * GradeRules.Multiplier(b.Grade);
            return pct;
        }
    }

    public BeastPen(BeastPenRules rules, Qi initialPool)
    {
        _rules = rules;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
    }

    /// <summary>捕获入栏：整头灵兽连同它身上的蕴灵自山野转入兽栏（ExternalIn 记转入量）。</summary>
    public PenBeast AdmitCaptured(int grade, Qi storedQi, bool isFarmHelper = false)
    {
        var beast = new PenBeast(grade, isFarmHelper);
        if (storedQi.IsPositive)
        {
            beast.Grow(storedQi);
            ExternalIn += storedQi;
            _ledger.RecordTransfer(Tick, "山野灵兽", "兽栏", storedQi);
        }
        _beasts.Add(beast);
        return beast;
    }

    /// <summary>自环境钱包划出灵草灵谷作饲料（Draw；再由 Feed 转到灵兽身上——仍是易主）。</summary>
    public Qi DrawFeedFromWallet(Qi wanted)
    {
        var give = Qi.Min(wanted, _wallet.Balance);
        if (give.IsPositive)
        {
            _wallet.Withdraw(give);
            OwnerFeed += give;
            _ledger.RecordDraw(Tick, "灵兽饲料", give);
        }
        return give;
    }

    /// <summary>喂灵兽：饲料 → 灵兽蕴灵（载体易主，受品阶上限钳制；喂不进的留在饲料仓）。</summary>
    public Qi Feed(PenBeast beast, Qi amount)
    {
        if (!_beasts.Contains(beast)) return Qi.Zero;
        var room = beast.Cap.Strands - beast.Stored.Strands;
        if (room <= 0) return Qi.Zero;
        var give = Math.Min(Math.Min(amount.Strands, OwnerFeed.Strands), room);
        if (give <= 0) return Qi.Zero;
        var qi = Qi.Of(give);
        OwnerFeed -= qi;
        beast.Grow(qi);
        _ledger.RecordTransfer(Tick, "灵兽饲料", "灵兽", qi);
        return qi;
    }

    /// <summary>演化一息：灵兽吸灵（Draw）→ 等量灵肥自灵兽蕴灵转入肥池（transfer，不添一缕）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        foreach (var beast in _beasts)
        {
            var want = Math.Min(_rules.IntakePerBeastPerTick, beast.Cap.Strands - beast.Stored.Strands);
            var give = Math.Min(Math.Min(want, _wallet.Balance.Strands), beast.Cap.Strands - beast.Stored.Strands);
            if (give > 0)
            {
                _wallet.Withdraw(Qi.Of(give));
                beast.Grow(Qi.Of(give));
                _ledger.RecordDraw(Tick, "栏中灵兽", Qi.Of(give));
            }
            // 灵肥：从灵兽蕴灵里挪出（不是新产——账上只是易主）
            var fert = Math.Min(_rules.FertilizerPerBeastPerTick, beast.Stored.Strands);
            if (fert > 0)
            {
                var moved = beast.Withdraw(Qi.Of(fert));
                FertilizerPool += moved;
                _ledger.RecordTransfer(Tick, "栏中灵兽", "灵肥池", moved);
            }
        }
    }

    /// <summary>施肥入田：肥池 → 土壤改土沉淀（载体持有，仍是转移；改土才能把作物上限推升到中/上品）。</summary>
    public Qi ApplyToSoil(Qi amount)
    {
        var give = Qi.Min(amount, FertilizerPool);
        if (!give.IsPositive) return Qi.Zero;
        FertilizerPool -= give;
        AppliedToSoil += give;
        _ledger.RecordTransfer(Tick, "灵肥池", "药圃改土", give);
        return give;
    }

    public FieldAudit Audit() => new(Tick,
        InitialPool.Strands + ExternalIn.Strands
        - _wallet.Balance.Strands
        - TotalBeastStored().Strands
        - FertilizerPool.Strands
        - OwnerFeed.Strands
        - AppliedToSoil.Strands);

    private Qi TotalBeastStored()
    {
        long sum = 0;
        foreach (var b in _beasts) sum += b.Stored.Strands;
        return Qi.Of(sum);
    }
}
