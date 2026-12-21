namespace QiCycle.Application.Sim;

/// <summary>
/// 一局终了的循环总计（叙事统计的汇总快照）——数的是事，不是账。
/// </summary>
public sealed record CycleTotals(
    long Sprouted,          // 灵药生发
    long Withered,          // 灵药枯亡（寿尽）
    long Stripped,          // 灵药薅死（贪婪采集，仅贪婪局非零）
    long Awakened,          // 修士觉醒
    long PassedAway,        // 修士坐化
    long HarvestedStrands,       // 易主累计（灵药 → 修士）
    long WitherReturnStrands,    // 枯亡归还累计（灵药 → 钱包）
    long MortalReturnStrands);   // 坐化归还累计（修士 → 钱包）
