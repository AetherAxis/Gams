using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>
/// 稳态分析（对模拟末段窗口的统计）。
///
/// 稳态不是静止不动点，而是<b>动态平衡</b>（DESIGN.md 六）：
/// 灵药吐纳 ⇄ 归还相抵、修士采集 ⇄ 坐化相抵、钱包均值不再漂移；
/// 田里有熟株同时有换茬，村里有人同时有生死。判据各自独立可读，
/// <see cref="Converged"/> 是合取。修士判据在无人之局（阶梯一）自动豁免。
/// </summary>
public sealed record SteadyStateAnalysis(
    long WindowStartTick,
    long WindowTicks,
    double WalletMean,
    double WalletStd,
    double HerbQiMean,
    double HerbCountMean,
    double SaturatedMean,
    int SaturatedMax,
    double MortalQiMean,
    double CultivatorCountMean,
    double IntakePerTick,      // 灵药吐纳流量（缕/息，钱包出）
    double ReturnPerTick,      // 归还流量（缕/息，钱包入：枯亡 + 坐化）
    double HerbReturnPerTick,  // 枯亡归还流量
    double MortalReturnPerTick,// 坐化归还流量
    double HarvestPerTick,     // 采集流量（缕/息，灵药 → 修士）
    double NetPerTick,         // 吐纳 − 归还（≈ 0 即平衡）
    long WindowDeaths,         // 窗口灵药枯亡
    long WindowSprouts,
    long WindowAwakened,       // 窗口修士觉醒
    long WindowPassedAway,     // 窗口修士坐化
    bool FlowBalanced,
    bool WalletStable,
    bool DynamicSaturation,
    bool PopulationAlive,
    bool MortalsCycling,
    bool MortalPopulationAlive,
    bool Converged,
    string[] Failures)
{
    internal static SteadyStateAnalysis? Analyze(
        IReadOnlyList<TickSample> samples, Rulebook rules, RunOptions options)
    {
        if (samples.Count < 4_000) return null; // 太短的局不评稳态

        var windowLen = Math.Max(samples.Count / 4, 4_000);
        var windowStart = samples.Count - windowLen;
        var first = samples[windowStart];
        var last = samples[^1];

        double walletSum = 0, walletSqSum = 0, herbQiSum = 0, herbCountSum = 0, saturatedSum = 0;
        double mortalQiSum = 0, cultivatorCountSum = 0;
        var saturatedMax = 0;
        double firstHalfWallet = 0, secondHalfWallet = 0;
        var half = windowLen / 2;
        for (var i = 0; i < windowLen; i++)
        {
            var s = samples[windowStart + i];
            walletSum += s.WalletStrands;
            walletSqSum += (double)s.WalletStrands * s.WalletStrands;
            herbQiSum += s.HerbHoldingsStrands;
            herbCountSum += s.HerbCount;
            saturatedSum += s.SaturatedHerbs;
            mortalQiSum += s.MortalHoldingsStrands;
            cultivatorCountSum += s.CultivatorCount;
            if (s.SaturatedHerbs > saturatedMax) saturatedMax = s.SaturatedHerbs;
            if (i < half) firstHalfWallet += s.WalletStrands;
            else secondHalfWallet += s.WalletStrands;
        }
        var n = (double)windowLen;
        var walletMean = walletSum / n;
        var walletStd = Math.Sqrt(Math.Max(0, walletSqSum / n - walletMean * walletMean));

        var flowTicks = Math.Max(1, last.Tick - first.Tick);
        var intakePerTick = (last.DrawnTotal - first.DrawnTotal) / (double)flowTicks;
        var returnPerTick = (last.DepositedTotal - first.DepositedTotal) / (double)flowTicks;
        var mortalReturnPerTick = (last.MortalReturnStrandsTotal - first.MortalReturnStrandsTotal) / (double)flowTicks;
        var herbReturnPerTick = returnPerTick - mortalReturnPerTick;
        var harvestPerTick = (last.HarvestedStrandsTotal - first.HarvestedStrandsTotal) / (double)flowTicks;
        var netPerTick = intakePerTick - returnPerTick;
        var windowDeaths = last.WitheredTotal - first.WitheredTotal;
        var windowSprouts = last.SproutedTotal - first.SproutedTotal;
        var windowAwakened = last.AwakenedTotal - first.AwakenedTotal;
        var windowPassedAway = last.PassedAwayTotal - first.PassedAwayTotal;

        var hasMortals = rules.Mortals.PopCap > 0;

        var flow = Math.Abs(netPerTick) <= Math.Max(0.5, options.FlowToleranceRatio * Math.Max(intakePerTick, returnPerTick));
        var drift = Math.Abs(firstHalfWallet / half - secondHalfWallet / (n - half))
                    <= options.WalletDriftToleranceRatio * rules.TotalStrands;
        var dynamicSaturation = saturatedMax >= 1 && windowDeaths >= 10;
        var population = herbCountSum / n >= Math.Max(1.0, rules.Flora.HerbSlots * 0.5);
        // 修士循环（无人之局豁免）：有采集、有觉醒、有坐化——搬运工在搬，且终会回家
        var mortalsCycling = !hasMortals
                             || (harvestPerTick >= 1.0 && windowAwakened >= 10 && windowPassedAway >= 10);
        var mortalPopulation = !hasMortals
                               || cultivatorCountSum / n >= Math.Max(1.0, rules.Mortals.PopFloor);

        var failures = new List<string>();
        if (!flow) failures.Add($"流量失衡：净流 {netPerTick:F2} 缕/息（吐纳 {intakePerTick:F2} vs 归还 {returnPerTick:F2}）");
        if (!drift) failures.Add("钱包未收敛：窗口两半均值仍在漂移");
        if (!dynamicSaturation) failures.Add($"动态饱和未现：熟株峰值 {saturatedMax} · 窗口枯亡 {windowDeaths}");
        if (!population) failures.Add($"灵田人口不足：均值 {herbCountSum / n:F1} 株");
        if (!mortalsCycling) failures.Add($"修士循环未现：采集 {harvestPerTick:F1} 缕/息 · 觉醒 {windowAwakened} · 坐化 {windowPassedAway}");
        if (!mortalPopulation) failures.Add($"修士人口不足：均值 {cultivatorCountSum / n:F1} 人");

        return new SteadyStateAnalysis(
            first.Tick, windowLen,
            walletMean, walletStd,
            herbQiSum / n, herbCountSum / n, saturatedSum / n, saturatedMax,
            mortalQiSum / n, cultivatorCountSum / n,
            intakePerTick, returnPerTick, herbReturnPerTick, mortalReturnPerTick, harvestPerTick,
            netPerTick,
            windowDeaths, windowSprouts, windowAwakened, windowPassedAway,
            flow, drift, dynamicSaturation, population, mortalsCycling, mortalPopulation,
            flow && drift && dynamicSaturation && population && mortalsCycling && mortalPopulation,
            failures.ToArray());
    }
}
