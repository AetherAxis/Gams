using QiCycle.Application.Sim;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶段一（载体循环）的模拟级验收——用户口中的「一步步测试」之第一步：
/// 只有载体时，灵药会饱和，但饱和是动态的（药会死、茬会换），终至稳态。
/// </summary>
public class Stage1SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 标准局_恒等式逐息为零_且收敛到动态饱和稳态(ulong seed)
    {
        var report = Runner.Run(Rulebook.Stage1(), seed, 60_000);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Equal(60_000, report.InvariantChecks);
        Assert.Empty(report.InvariantViolations); // 整数账：误差恒为 0，一息不落

        Assert.NotNull(report.Steady);
        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 动态饱和：田里有熟株（饱和），同时窗口内有枯亡（换茬）——不是死寂的满格
        Assert.True(steady.SaturatedMax >= 1, "应出现熟株");
        Assert.True(steady.WindowDeaths >= 10, "窗口内应有枯亡");

        // 流量平衡：吐纳 ≈ 归还（钱包不再净流向任何一方）
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0,
            $"净流 {steady.NetPerTick:F2} 缕/息 超容差");
    }

    [Fact]
    public void 贫瘠小盘_只求守恒与活口_循环不灭()
    {
        // 盘 6000 缕 < 灵田可容 36000 缕：钱包会被吸到见底、浓度趋零、长势 ×0.2
        var report = Runner.Run(Rulebook.Stage1(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
        Assert.True(report.Liveness);
        Assert.True(report.Totals.Withered >= 1, "贫瘠局里灵药照样生死");
    }

    [Fact]
    public void 多种子扫局_三十二局全过()
    {
        var reports = Runner.Sweep(Rulebook.Stage1(), 32, 60_000);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");

        // 稳态不是一粒种子的手气：钱包均值的分布应该收紧在同一数量级
        var wallets = reports.Select(r => r.Steady!.WalletMean).Order().ToArray();
        Assert.InRange(wallets[^1] - wallets[0], 0, 2_000);
    }
}
