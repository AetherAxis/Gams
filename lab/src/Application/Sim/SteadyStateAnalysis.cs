using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>
/// 稳态分析（对模拟末段窗口的统计）。
///
/// 稳态不是静止不动点，而是<b>动态平衡</b>（DESIGN.md 六）：灵药/妖兽/凝石的吐纳 ⇄
/// 归还（枯亡＋坐化＋溃散）相抵、采集 ⇄ 坐化＋炼化相抵、钱包均值不再漂移；
/// 双环皆开（妖兽被猎、灵石被炼——无人开环的局里环冻结是<b>设计</b>，不是失败）。
/// 判据各自独立可读，<see cref="Converged"/> 是合取。修士/境界/双环判据在
/// 更早的阶梯局自动豁免。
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
    double BeastQiMean,           // 妖兽林蕴灵（无人开环则冻在 2×3000）
    double BeastCountMean,
    double MineStonesMean,        // 矿藏灵石（枚）
    double MarketStonesMean,      // 坊市灵石库存（枚——乡下的钱箱）
    double GranaryMean,           // 坊市粮仓（缕——荒年的存药回流储备）
    double MortalQiMean,          // 修士随身灵气（应小——按需割攒到本层需求即停）
    double MortalInvestedMean,    // 修士已炼修为（修为大坑的存量）
    double MortalStonesMean,      // 修士持石（枚）
    double CultivatorCountMean,
    double WandererQiMean,        // 游方修士随身灵气
    double WandererInvestedMean,  // 游方修士修为
    double WandererStonesMean,
    double WandererRealmMean,     // 游方修士境界均值（0 炼气 · 1 筑基）
    double Realm0CountMean,       // 炼气层人数（金字塔底）
    double Realm1CountMean,       // 筑基层人数（村局金字塔顶）
    double Realm2CountMean,
    double IntakePerTick,      // 载体吐纳流量（缕/息，钱包出：灵药+妖兽+凝石）
    double ReturnPerTick,      // 归还流量（缕/息，钱包入：枯亡 + 坐化 + 溃散）
    double HerbReturnPerTick,  // 枯亡归还流量
    double MortalReturnPerTick,// 坐化归还流量
    double DissipatedPerTick,  // 溃散归还流量
    double HarvestPerTick,     // 采集流量（缕/息，灵药 → 修士）
    double RefinedPerTick,     // 炼化流量（缕/息，灵气 → 修为——大坑的进仓速度）
    double BeastIntakePerTick, // 妖兽吐纳流量（钱包 → 妖兽）
    double HuntPerTick,        // 猎妖流量（妖兽 → 游方修士）
    double CrushPerTick,       // 碎石流量（持石 → 灵气）
    double HaulStonesPerTick,  // 商队运石流量（枚/息）
    double SellPerTick,        // 售药流量（缕/息：灵田 → 粮仓）
    double ReliefPerTick,      // 存药回流流量（缕/息：粮仓 → 村民）
    double NetPerTick,         // 吐纳 − 归还（≈ 0 即平衡）
    long WindowDeaths,         // 窗口灵药枯亡
    long WindowSprouts,
    long WindowAwakened,       // 窗口修士觉醒
    long WindowPassedAway,     // 窗口修士坐化
    long WindowBreakthroughs,  // 窗口突破成功
    long WindowBreakthroughFailures,
    long WindowHunted,         // 窗口妖兽被猎（双环之一）
    long WindowCrushed,        // 窗口灵石被炼（双环之一）
    long WindowSells,          // 窗口售药趟数（市集在赶）
    long WindowHauls,          // 窗口商队运石（钱在路上）
    long WindowReliefs,        // 窗口存药回流放粮次数
    long WindowRebirths,       // 窗口游方转世
    long WindowTides,          // 窗口兽潮爆发（无战争局恒 0）
    long WindowWarDeaths,      // 窗口修士阵亡（兽潮 + 内战）
    long WindowBeastsFell,     // 窗口妖兽剿灭
    double WarReturnPerTick,   // 阵亡归还流量（缕/息——强制回流泵的脉宽）
    bool FlowBalanced,
    bool WalletStable,
    bool DynamicSaturation,
    bool PopulationAlive,
    bool MortalsCycling,
    bool MortalPopulationAlive,
    bool RealmsClimbing,       // 天梯在爬：有突破、修为有存量（空天梯局豁免）
    bool RingsOpen,            // 双环皆开：妖兽被猎、灵石被炼（无游方修士局豁免）
    bool MarketCycling,        // 坊市在赶集：有售有运（无坊市局豁免）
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
        double beastQiSum = 0, beastCountSum = 0, mineStonesSum = 0;
        double marketStonesSum = 0, granarySum = 0;
        double mortalQiSum = 0, mortalInvestedSum = 0, mortalStonesSum = 0, cultivatorCountSum = 0;
        double wandererQiSum = 0, wandererInvestedSum = 0, wandererStonesSum = 0, wandererRealmSum = 0;
        double realm0Sum = 0, realm1Sum = 0, realm2Sum = 0;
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
            beastQiSum += s.BeastHoldingsStrands;
            beastCountSum += s.BeastCount;
            mineStonesSum += s.MineStones;
            marketStonesSum += s.MarketStones;
            granarySum += s.MarketGranaryStrands;
            mortalQiSum += s.MortalHoldingsStrands - s.MortalInvestedStrands
                           - (long)s.MortalStones * rules.Stones.SealedQi;
            mortalInvestedSum += s.MortalInvestedStrands;
            mortalStonesSum += s.MortalStones;
            cultivatorCountSum += s.CultivatorCount;
            wandererQiSum += s.WandererQiStrands;
            wandererInvestedSum += s.WandererInvestedStrands;
            wandererStonesSum += s.WandererStones;
            wandererRealmSum += s.WandererRealmIndex;
            realm0Sum += s.Realm0Count;
            realm1Sum += s.Realm1Count;
            realm2Sum += s.Realm2Count;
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
        var dissipatedPerTick = (last.DissipatedStrandsTotal - first.DissipatedStrandsTotal) / (double)flowTicks;
        var herbReturnPerTick = returnPerTick - mortalReturnPerTick - dissipatedPerTick;
        var harvestPerTick = (last.HarvestedStrandsTotal - first.HarvestedStrandsTotal) / (double)flowTicks;
        var refinedPerTick = (last.RefinedStrandsTotal - first.RefinedStrandsTotal) / (double)flowTicks;
        var beastIntakePerTick = (last.BeastIntakeStrandsTotal - first.BeastIntakeStrandsTotal) / (double)flowTicks;
        var huntPerTick = (last.HuntedStrandsTotal - first.HuntedStrandsTotal) / (double)flowTicks;
        var crushPerTick = (last.CrushedStonesTotal - first.CrushedStonesTotal) * (double)rules.Stones.SealedQi / flowTicks;
        var haulStonesPerTick = (last.HauledStonesTotal - first.HauledStonesTotal) / (double)flowTicks;
        var sellPerTick = (last.SoldStrandsTotal - first.SoldStrandsTotal) / (double)flowTicks;
        var reliefPerTick = (last.ReliefStrandsTotal - first.ReliefStrandsTotal) / (double)flowTicks;
        var netPerTick = intakePerTick - returnPerTick;
        var windowDeaths = last.WitheredTotal - first.WitheredTotal;
        var windowSprouts = last.SproutedTotal - first.SproutedTotal;
        var windowAwakened = last.AwakenedTotal - first.AwakenedTotal;
        var windowPassedAway = last.PassedAwayTotal - first.PassedAwayTotal;
        var windowBreakthroughs = last.BreakthroughsTotal - first.BreakthroughsTotal;
        var windowBreakthroughFailures = last.BreakthroughFailuresTotal - first.BreakthroughFailuresTotal;
        var windowHunted = last.HuntedBeastsTotal - first.HuntedBeastsTotal;
        var windowCrushed = last.CrushedStonesTotal - first.CrushedStonesTotal;
        var windowSells = last.SoldPlantsTotal - first.SoldPlantsTotal; // 株数作趟数近似
        var windowHauls = last.HauledStonesTotal - first.HauledStonesTotal;
        var windowReliefs = last.ReliefsTotal - first.ReliefsTotal;
        var windowRebirths = last.WandererRebirthsTotal - first.WandererRebirthsTotal;
        var windowTides = last.BeastTidesTotal - first.BeastTidesTotal;
        var windowWarDeaths = last.WarDeathsTotal - first.WarDeathsTotal;
        var windowBeastsFell = last.WarBeastDeathsTotal - first.WarBeastDeathsTotal;
        var warReturnPerTick = (last.WarReturnStrandsTotal - first.WarReturnStrandsTotal) / (double)flowTicks;

        var hasMortals = rules.Mortals.PopCap > 0;
        var hasRealms = rules.Mortals.Realms.Count > 0;
        var hasWanderer = rules.Wanderer.Present;
        var hasBeasts = rules.Beasts.BeastSlots > 0;
        var hasStones = rules.Stones.MineCap > 0;
        var hasMarket = rules.Market.Enabled;

        var flow = Math.Abs(netPerTick) <= Math.Max(0.5, options.FlowToleranceRatio * Math.Max(intakePerTick, returnPerTick));
        var drift = Math.Abs(firstHalfWallet / half - secondHalfWallet / (n - half))
                    <= options.WalletDriftToleranceRatio * rules.TotalStrands;
        // 动态饱和是无人之局的故事（灵药吸满冻结、枯亡换茬）；有人之局田被按需割、
        // 常瘦常流是健康状态——茬换（枯亡 ≥ 10）即证循环。妖兽的饱和冻结另有无人开环局单测专证。
        var dynamicSaturation = hasMortals
            ? windowDeaths >= 10
            : saturatedMax >= 1 && windowDeaths >= 10;
        var population = herbCountSum / n >= Math.Max(1.0, rules.Flora.HerbSlots * 0.5);
        var mortalsCycling = !hasMortals
                             || (harvestPerTick >= 1.0 && windowAwakened >= 10 && windowPassedAway >= 10);
        var mortalPopulation = !hasMortals
                               || cultivatorCountSum / n >= Math.Max(1.0, rules.Mortals.PopFloor);
        var realmsClimbing = !hasRealms
                             || (windowBreakthroughs >= 10 && mortalInvestedSum / n >= 1.0);
        // 双环（游方修士在局才要求开环：无人之局/无游方局，妖兽与矿冻结为死期存款是设计）
        var ringsOpen = !hasWanderer
                        || ((!hasBeasts || windowHunted >= 10)
                            && (!hasStones || windowCrushed >= 10));
        // 坊市在赶集（无坊市局/无游方局豁免：市无客则钱沉钱箱——与死期存款同型的对照局）
        var marketCycling = !hasMarket || !hasWanderer
                            || (windowSells >= 10 && windowHauls >= 10);

        var failures = new List<string>();
        if (!flow) failures.Add($"流量失衡：净流 {netPerTick:F2} 缕/息（吐纳 {intakePerTick:F2} vs 归还 {returnPerTick:F2}）");
        if (!drift) failures.Add("钱包未收敛：窗口两半均值仍在漂移");
        if (!dynamicSaturation) failures.Add($"动态饱和未现：熟株峰值 {saturatedMax} · 窗口枯亡 {windowDeaths}");
        if (!population) failures.Add($"灵田人口不足：均值 {herbCountSum / n:F1} 株");
        if (!mortalsCycling) failures.Add($"修士循环未现：采集 {harvestPerTick:F1} 缕/息 · 觉醒 {windowAwakened} · 坐化 {windowPassedAway}");
        if (!mortalPopulation) failures.Add($"修士人口不足：均值 {cultivatorCountSum / n:F1} 人");
        if (!realmsClimbing) failures.Add($"天梯无人攀：窗口突破 {windowBreakthroughs} · 修为存量 {mortalInvestedSum / n:F0}");
        if (!ringsOpen) failures.Add($"双环未开：妖兽被猎 {windowHunted} · 灵石被炼 {windowCrushed}");
        if (!marketCycling) failures.Add($"市集冷清：售药 {windowSells} 株 · 运石 {windowHauls} 枚");

        return new SteadyStateAnalysis(
            first.Tick, windowLen,
            walletMean, walletStd,
            herbQiSum / n, herbCountSum / n, saturatedSum / n, saturatedMax,
            beastQiSum / n, beastCountSum / n, mineStonesSum / n,
            marketStonesSum / n, granarySum / n,
            mortalQiSum / n, mortalInvestedSum / n, mortalStonesSum / n, cultivatorCountSum / n,
            wandererQiSum / n, wandererInvestedSum / n, wandererStonesSum / n, wandererRealmSum / n,
            realm0Sum / n, realm1Sum / n, realm2Sum / n,
            intakePerTick, returnPerTick, herbReturnPerTick, mortalReturnPerTick, dissipatedPerTick,
            harvestPerTick, refinedPerTick, beastIntakePerTick, huntPerTick, crushPerTick,
            haulStonesPerTick, sellPerTick, reliefPerTick,
            netPerTick,
            windowDeaths, windowSprouts, windowAwakened, windowPassedAway,
            windowBreakthroughs, windowBreakthroughFailures, windowHunted, windowCrushed,
            windowSells, windowHauls, windowReliefs, windowRebirths,
            windowTides, windowWarDeaths, windowBeastsFell, warReturnPerTick,
            flow, drift, dynamicSaturation, population, mortalsCycling, mortalPopulation, realmsClimbing, ringsOpen, marketCycling,
            flow && drift && dynamicSaturation && population && mortalsCycling && mortalPopulation
                && realmsClimbing && ringsOpen && marketCycling,
            failures.ToArray());
    }
}
