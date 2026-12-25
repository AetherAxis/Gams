using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Legacy;

/// <summary>
/// 药圃规则（DESIGN.md 2.11 第 1 条）：一片一畦（3×3＝9 株），整片照料、整片收割。
/// 与野采一颗一颗相对：种植快在一手收一片，不在凭空多灵——
/// 新载体仍自环境钱包吸灵，每株受品阶上限钳制（下/中/上 1000/2000/3000）。
/// </summary>
public sealed record GardenRules(
    int Plots = 9,
    long IntakePerPlotPerTick = 12,
    int StartingGrade = 0)
{
    public static GardenRules Standard => new();
}

/// <summary>
/// 药圃（聚合根·玩家种植产业）——一片地九株，同一块地同一口钱包：
/// 每株自环境 Draw 吸灵至品阶上限，收割整片易主入田主粮仓（一缕不增、只挪地方）。
/// 品阶（灵肥改土提升）的账上实义＝每株蕴灵上限翻倍/三倍。
/// 恒等式：立账之盘 == 环境钱包 + 圃中各株蕴灵 + 田主仓。
/// </summary>
public sealed class HerbGarden
{
    private readonly GardenRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly long[] _plotStored;
    private readonly long[] _carryMicro;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public int Plots => _rules.Plots;
    public int Grade { get; private set; }
    public Qi OwnerHarvested { get; private set; }
    public Qi WalletBalance => _wallet.Balance;
    public Ledger Ledger => _ledger;
    public Qi PlotStored(int plot) => Qi.Of(_plotStored[plot]);
    public Qi TotalStored
    {
        get
        {
            long sum = 0;
            foreach (var s in _plotStored) sum += s;
            return Qi.Of(sum);
        }
    }
    public Qi CapTotal => Qi.Of(GradeRules.CarrierCap(Grade) * _rules.Plots);

    public HerbGarden(GardenRules rules, Qi initialPool)
    {
        _rules = rules;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
        Grade = GradeRules.Clamp(rules.StartingGrade);
        _plotStored = new long[Math.Max(1, rules.Plots)];
        _carryMicro = new long[_plotStored.Length];
    }

    /// <summary>灵肥改土升品阶：只改吸灵上限（下 1000 → 中 2000 → 上 3000），不添一缕灵气。</summary>
    public bool SetGrade(int grade)
    {
        var clamped = GradeRules.Clamp(grade);
        if (clamped <= Grade) return false;
        Grade = clamped;
        return true;
    }

    /// <summary>
    /// 演化一息：每一株自环境吸灵，受品阶上限与钱包余额双钳。
    /// v14：farmLevel 为玩家灵农技艺等级（0–3，每级 +25%），laborBonusPercent 为灵农雇工/群体加成
    /// （只提速不增量，与品阶上限、环境余额双钳共同生效；默认 0 保持旧行为）。
    /// </summary>
    public void EvolveOneTick(int farmLevel = 0, int laborBonusPercent = 0)
    {
        Tick++;
        var cap = GradeRules.CarrierCap(Grade);
        var bonusPercent = SkillRules.FarmBonusPercent(farmLevel) + Math.Max(0, laborBonusPercent);
        var intakeMicro = _rules.IntakePerPlotPerTick * Qi.MicroPerStrand * (100 + bonusPercent) / 100;
        for (var i = 0; i < _plotStored.Length; i++)
        {
            _carryMicro[i] += intakeMicro;
            var want = _carryMicro[i] / Qi.MicroPerStrand;
            _carryMicro[i] %= Qi.MicroPerStrand;
            if (want <= 0) continue;
            var room = cap - _plotStored[i];
            if (room <= 0) continue;
            var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
            if (give <= 0) continue;
            _wallet.Withdraw(Qi.Of(give));
            _plotStored[i] += give;
            _ledger.RecordDraw(Tick, "药圃灵植", Qi.Of(give));
        }
    }

    /// <summary>整片收割：九株蕴灵一并易主入田主仓（一片一次收成，不是一株一次）。</summary>
    public Qi HarvestPatch()
    {
        long total = 0;
        for (var i = 0; i < _plotStored.Length; i++)
        {
            total += _plotStored[i];
            _plotStored[i] = 0;
        }
        if (total <= 0) return Qi.Zero;
        var qi = Qi.Of(total);
        OwnerHarvested += qi;
        _ledger.RecordTransfer(Tick, "药圃灵植", "田主药仓", qi);
        return qi;
    }

    public FieldAudit Audit() => new(Tick,
        InitialPool.Strands
        - _wallet.Balance.Strands
        - TotalStored.Strands
        - OwnerHarvested.Strands);
}
