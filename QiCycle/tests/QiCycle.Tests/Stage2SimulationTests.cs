using QiCycle.Application.Sim;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯二（修士循环）的模拟级验收——「一步步测试」之第二步：
/// 加入修士后，修士采集灵药、寿尽坐化归还——循环照样闭合，终至稳态。
/// </summary>
public class Stage2SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 修士局_恒等式逐息为零_且循环闭合稳态(ulong seed)
    {
        // 10 万息：修士世代波（寿元 ~850 息）的混合需要比阶段一更长的收敛时间
        var report = Runner.Run(Rulebook.Stage2(), seed, 100_000);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations); // 整数账：误差恒为 0

        Assert.NotNull(report.Steady);
        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 循环闭合的证据链：采集有流量、觉醒有新血、坐化有回流
        Assert.True(steady.HarvestPerTick >= 1.0, $"采集 {steady.HarvestPerTick:F1} 缕/息");
        Assert.True(steady.WindowAwakened >= 10);
        Assert.True(steady.WindowPassedAway >= 10);

        // 修士是搬运工：钱包不因修士直接失血（吐纳==钱包唯一出口），
        // 净流 ≈ 0 即「钱包→灵药→修士→钱包」闭环相抵
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0, $"净流 {steady.NetPerTick:F2} 缕/息超容差");

        // 浅采不死株
        Assert.Equal(0, report.Totals.Stripped);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 贪婪局_守恒分毫不差_但田更瘦(ulong seed)
    {
        var shallow = Runner.Run(Rulebook.Stage2(greedyHarvest: false), seed, 60_000);
        var greedy = Runner.Run(Rulebook.Stage2(greedyHarvest: true), seed, 60_000);

        // 账的底线：贪婪烂的是生态，不是账——恒等式照样逐息为零
        Assert.Empty(greedy.InvariantViolations);
        Assert.True(greedy.Totals.Stripped >= 1, "贪婪局应有薅死");

        // 生态的账：贪婪之下灵田更瘦（蕴灵存量显著低于浅采局）
        Assert.NotNull(shallow.Steady);
        Assert.NotNull(greedy.Steady);
        Assert.True(greedy.Steady!.HerbQiMean < shallow.Steady!.HerbQiMean,
            $"贪婪田 {greedy.Steady.HerbQiMean:F0} 缕 ≥ 浅采田 {shallow.Steady.HerbQiMean:F0} 缕——病根未复现");
    }

    [Fact]
    public void 贫瘠小盘_修士局_守恒与活口()
    {
        var report = Runner.Run(Rulebook.Stage2(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
        Assert.True(report.Liveness);
    }

    [Fact]
    public void 多种子扫局_三十二局全过()
    {
        // 20 万息：修士局的慢模式（世代混合）尾巴约 15 万息才松——10 万息下种子 18 仍在漂移
        var reports = Runner.Sweep(Rulebook.Stage2(), 32, 200_000);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");

        var wallets = reports.Select(r => r.Steady!.WalletMean).Order().ToArray();
        Assert.InRange(wallets[^1] - wallets[0], 0, 4_000);
    }

    [Fact]
    public void 阶梯一回归_无人之局行为不变()
    {
        // 阶梯一的稳态数字不被阶梯二改动：同种子同局，钱包均值与阶段一基线一致
        var report = Runner.Run(Rulebook.Stage1(), 7UL, 60_000);
        var steady = report.Steady!;

        Assert.True(report.Passed);
        Assert.Equal(0, report.Totals.Awakened); // 无人觉醒——修士规则彻底关死
        Assert.InRange(steady.WalletMean, 69_000, 73_000); // 阶梯一基线（70,924 ± 容差）
    }
}
