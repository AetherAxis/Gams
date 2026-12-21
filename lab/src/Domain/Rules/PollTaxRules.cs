namespace QiCycle.Domain.Rules;

/// <summary>
/// 人口税规则（DESIGN.md 2.13 · 总纲第 6、7 条）：
/// 村社因众人聚拢而挡住妖兽（数人成村：人数过线或合力压过最强妖兽），
/// 受庇护的在册低阶修士便按人头缴纳人口税——取自随身灵气（不动已炼修为，
/// 不足按实有缴纳，零则不缴），经聚落逐级上行，最终入上级坐镇者（本地登顶者）腰包。
/// 税只是一笔转移：不添一缕灵气、不铸一枚灵石；无人坐镇（权力真空）则无人来收，税断。
/// </summary>
public sealed record PollTaxRules(
    bool Enabled,
    long PerHeadStrands,          // 每人每期至多缴多少缕（取自随身灵气，不碰修为）
    int EveryTicks,               // 纳期（息/期）
    int ProtectedCultivatorCount) // 受庇护门槛：在册修士达此数（或合力压过妖兽）即妖兽退避
{
    /// <summary>标准税则：每 60 息（5 年）一期，每名受庇护在册居民至多缴 10 缕随身灵气；
    /// 人数门槛 3 与 SettlementRules.Standard.SafeCultivatorCount 同源。</summary>
    public static PollTaxRules Standard => new(true, 10, 60, 3);

    /// <summary>无税之局（对照/关闭开关）。</summary>
    public static PollTaxRules Disabled => new(false, 0, 1, 3);
}

/// <summary>一期人口税的征收结果：实收总额与纳税人数（零缕者不列名）。</summary>
public sealed record PollTaxOutcome(Common.Qi Amount, int Payers);

/// <summary>
/// 人口税的纯规则：
///   • 受庇护判定（数人/合力压兽）——安全本身不产不耗一缕灵气，只决定税基是否存在；
///   • 按人头征收——每人缴 min(每人税额, 随身灵气)，签名回调逐笔落账（由聚合根接线）。
/// </summary>
public static class PollTax
{
    /// <summary>受庇护：无妖兽之林则天然安全；否则在册人数过线，或合力（灵气＋修为）压过最强妖兽。</summary>
    public static bool IsSheltered(
        bool hasBeasts,
        int residentCount,
        long groupPowerStrands,
        long strongestBeastStrands,
        int protectedCultivatorCount)
        => !hasBeasts
           || residentCount >= protectedCultivatorCount
           || groupPowerStrands >= strongestBeastStrands;

    /// <summary>按人头从在册修士的随身灵气中扣税：不足额按实有缴，零缕不缴；不碰已炼修为。
    /// onPaid 在每人扣款后回调（聚合根用它逐笔记流水，保证人名与金额对得上）。</summary>
    public static PollTaxOutcome Levy(
        IEnumerable<Mortals.Cultivator> residents,
        long perHeadStrands,
        Action<Mortals.Cultivator, Common.Qi>? onPaid = null)
    {
        if (perHeadStrands <= 0) return new PollTaxOutcome(Common.Qi.Zero, 0);
        long total = 0;
        var payers = 0;
        foreach (var resident in residents)
        {
            var take = Math.Min(perHeadStrands, resident.Qi.Strands);
            if (take <= 0) continue;
            var paid = Common.Qi.Of(take);
            resident.PayTax(paid);
            total += take;
            payers++;
            onPaid?.Invoke(resident, paid);
        }
        return new PollTaxOutcome(Common.Qi.Of(total), payers);
    }
}
