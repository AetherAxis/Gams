using QiCycle.Domain.Industry;

namespace QiCycle.Domain.Labor;

/// <summary>群体低阶修士的营生（DESIGN.md 2.12 第 2 条）。</summary>
public enum LaborProfession
{
    SpiritFarmer = 0,
    Miner = 1,
    Hunter = 2,
}

/// <summary>
/// 群体分工规则：每名同职业低阶修士给对应环节 +8% 速度，单项封顶 +40%。
/// 灵农 → 村郊灵植吸灵；矿工 → 公矿凝结节拍缩短；猎户 → 山野散生载体吸灵。
/// 灵农雇工（WorkerJob.Field）按品阶给药圃 +8% / +12% / +16%，总计封顶 +64%。
/// 所有加成只改速度，不改载体上限、不添一缕灵气——产出仍自环境 Draw 且受钱包余额钳制。
/// </summary>
public sealed record LaborRules(
    int BonusPerMemberPercent = 8,
    int MaxProfessionBonusPercent = 40,
    int FieldWorkerBonusLowGradePercent = 8,
    int FieldWorkerBonusMidGradePercent = 12,
    int FieldWorkerBonusHighGradePercent = 16,
    int MaxFieldWorkerBonusPercent = 64)
{
    public static LaborRules Standard => new();

    public int FieldWorkerBonusPercent(int grade) => Math.Clamp(grade, 0, 2) switch
    {
        0 => FieldWorkerBonusLowGradePercent,
        1 => FieldWorkerBonusMidGradePercent,
        _ => FieldWorkerBonusHighGradePercent,
    };
}

/// <summary>
/// 群体低阶修士名册（纯劳力标签聚合，不持有灵气、不入任何账）：
/// 职业人数决定各环节提速百分比；同一批人只通过既有载体/修士账户积累与流转。
/// </summary>
public sealed class LaborCrew
{
    private readonly LaborRules _rules;
    private readonly List<LaborProfession> _members = new();

    public LaborRules Rules => _rules;
    public IReadOnlyList<LaborProfession> Members => _members;

    public LaborCrew(LaborRules? rules = null) => _rules = rules ?? LaborRules.Standard;

    public void Add(LaborProfession profession) => _members.Add(profession);

    public bool Remove(LaborProfession profession)
    {
        var idx = _members.IndexOf(profession);
        if (idx < 0) return false;
        _members.RemoveAt(idx);
        return true;
    }

    public int Count(LaborProfession profession)
    {
        var count = 0;
        foreach (var m in _members)
            if (m == profession) count++;
        return count;
    }

    /// <summary>职业加成百分比：人数 × 8%，封顶 40%。</summary>
    public int BonusPercent(LaborProfession profession)
        => Math.Min(Count(profession) * _rules.BonusPerMemberPercent, _rules.MaxProfessionBonusPercent);

    /// <summary>灵农雇工（WorkerJob.Field）对药圃的提速百分比：按品阶 8/12/16，总计封顶 64%。</summary>
    public int FieldWorkerBonusPercent(IEnumerable<WorkerCultivator> workers)
    {
        var total = 0;
        foreach (var w in workers)
        {
            if (w.Dead || w.Job != WorkerJob.Field) continue;
            total += _rules.FieldWorkerBonusPercent(w.Grade);
        }
        return Math.Min(total, _rules.MaxFieldWorkerBonusPercent);
    }
}
