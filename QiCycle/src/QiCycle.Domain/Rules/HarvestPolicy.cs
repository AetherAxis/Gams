namespace QiCycle.Domain.Rules;

/// <summary>
/// 修士采集策略（阶梯演化位）：
/// <see cref="Appetite"/>＝阶梯二简化——按速率无界采（肚子是无底洞，终成蓄水池）；
/// <see cref="ByNeed"/>＝阶梯三规格——按需求割（DESIGN.md 2.5「只割长得过本层需求的株」）：
/// 攒够本层需求即停手等突破，封顶者不采。修为大坑由此闭合修士的持有。
/// </summary>
public enum HarvestPolicy
{
    Appetite,
    ByNeed,
}
