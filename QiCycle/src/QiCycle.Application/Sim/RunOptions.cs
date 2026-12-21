namespace QiCycle.Application.Sim;

/// <summary>
/// 验收口径。标准局要求稳态（收敛）；贫瘠局（小盘）只求守恒与活口——
/// 天地虽薄，循环不灭（与旧 EconLab 的贫瘠局同一条验收哲学）。
/// </summary>
public sealed record RunOptions
{
    /// <summary>是否要求收敛到稳态（贫瘠局置 false）。</summary>
    public bool RequireSteadyState { get; init; } = true;

    /// <summary>流量平衡容差：|吐纳−归还| / 吞吐 ≤ 此值。</summary>
    public double FlowToleranceRatio { get; init; } = 0.02;

    /// <summary>钱包漂移容差：窗口两半均值之差 / 立账之盘 ≤ 此值。</summary>
    public double WalletDriftToleranceRatio { get; init; } = 0.02;

    public static RunOptions Standard => new();
    public static RunOptions Barren => new() { RequireSteadyState = false };
}
