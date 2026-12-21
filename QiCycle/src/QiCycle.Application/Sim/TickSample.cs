namespace QiCycle.Application.Sim;

/// <summary>一息的采样（审计结果的留影）——模拟器逐息记录，供稳态分析。</summary>
public readonly record struct TickSample(
    long Tick,
    long WalletStrands,
    long HerbHoldingsStrands,
    int HerbCount,
    int SaturatedHerbs,
    long MortalHoldingsStrands,
    int CultivatorCount,
    long DrawnTotal,               // 累计钱包出（灵药吐纳——唯一出口）
    long DepositedTotal,           // 累计钱包入（枯亡归还 + 坐化归还）
    long HarvestedStrandsTotal,    // 累计易主（灵药 → 修士）
    long MortalReturnStrandsTotal, // 累计坐化归还（修士 → 钱包）
    long SproutedTotal,
    long WitheredTotal,
    long StrippedTotal,
    long AwakenedTotal,
    long PassedAwayTotal);
