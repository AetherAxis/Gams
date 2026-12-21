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

    /// <summary>
    /// 境界局口径（阶梯三）：封顶筑基寿至 100 岁（1200 息），钱包叠着世代波——
    /// 20 万息窗口的两半均值漂移容差放宽至 4%（慢模式收敛验证另以长局+严格口径为准）。
    /// </summary>
    public static RunOptions Realm => new() { WalletDriftToleranceRatio = 0.04 };

    /// <summary>
    /// 坊市局口径（阶梯五）：钱政充满是 ~9000 息的慢过程，叠上游方世代与市集吞吐——
    /// 20 万息窗口的两半均值漂移容差放宽至 6%（慢模式收敛另有长局+严格口径单测背书：
    /// 种子 4 于 50 万息满足 2% 严格口径）。
    /// </summary>
    public static RunOptions Market => new() { WalletDriftToleranceRatio = 0.06 };

    /// <summary>
    /// 战争局口径（阶梯五·五）：阵亡回流是脉冲式归还（一潮可吐上千缕入钱包），
    /// 浓度负反馈需数百息方能吸回，叠上修士世代慢模式——20 万息窗口两半均值漂移
    /// 容差放宽至 8%（慢模式收敛另有长局+严格口径单测背书：种子 3 于 50 万息
    /// 满足 2% 严格口径——回流的脉冲是真的被天地吸掉的，不是晃荡）。
    /// </summary>
    public static RunOptions War => new() { WalletDriftToleranceRatio = 0.08 };
}
