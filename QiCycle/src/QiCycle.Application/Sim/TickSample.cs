namespace QiCycle.Application.Sim;

/// <summary>一息的采样（审计结果的留影）——模拟器逐息记录，供稳态分析。</summary>
public readonly record struct TickSample(
    long Tick,
    long WalletStrands,
    long HerbHoldingsStrands,
    int HerbCount,
    int SaturatedHerbs,
    long MortalHoldingsStrands,
    long MortalInvestedStrands,
    int CultivatorCount,
    int Realm0Count,           // 天梯第 0 境人数（炼气；空天梯局 = 全体）
    int Realm1Count,           // 天梯第 1 境人数（筑基）
    int Realm2Count,           // 天梯第 2 境人数（金丹——村局恒 0，镇局用）
    long DrawnTotal,               // 累计钱包出（灵药吐纳——唯一出口）
    long DepositedTotal,           // 累计钱包入（枯亡 + 坐化 + 溃散）
    long HarvestedStrandsTotal,    // 累计易主（灵药 → 修士）
    long RefinedStrandsTotal,      // 累计炼化（灵气 → 修为）
    long DissipatedStrandsTotal,   // 累计溃散（突破失败 → 钱包）
    long MortalReturnStrandsTotal, // 累计坐化归还（修士 → 钱包）
    long SproutedTotal,
    long WitheredTotal,
    long StrippedTotal,
    long AwakenedTotal,
    long PassedAwayTotal,
    long BreakthroughsTotal,
    long BreakthroughFailuresTotal);
