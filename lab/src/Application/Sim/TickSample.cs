namespace QiCycle.Application.Sim;

/// <summary>一息的采样（审计结果的留影）——模拟器逐息记录，供稳态分析。</summary>
public readonly record struct TickSample(
    long Tick,
    long WalletStrands,
    long HerbHoldingsStrands,
    int HerbCount,
    int SaturatedHerbs,
    long BeastHoldingsStrands,
    int BeastCount,
    int MineStones,
    int MarketStones,              // 坊市灵石库存（枚）
    long MarketGranaryStrands,     // 坊市粮仓（缕）
    long MortalHoldingsStrands,
    long MortalInvestedStrands,
    int MortalStones,
    int CultivatorCount,
    long WandererQiStrands,        // 游方修士随身灵气（无则 0）
    long WandererInvestedStrands,  // 游方修士修为
    int WandererStones,
    int WandererRealmIndex,        // 游方修士境界（0 炼气 · 1 筑基）
    int Realm0Count,           // 天梯第 0 境人数（炼气；空天梯局 = 全体）
    int Realm1Count,           // 天梯第 1 境人数（筑基）
    int Realm2Count,           // 天梯第 2 境人数（金丹——村局恒 0，镇局用）
    long DrawnTotal,               // 累计钱包出（灵药+妖兽吐纳+凝石）
    long DepositedTotal,           // 累计钱包入（枯亡 + 坐化 + 溃散）
    long HarvestedStrandsTotal,    // 累计易主（灵药 → 修士）
    long RefinedStrandsTotal,      // 累计炼化（灵气 → 修为）
    long DissipatedStrandsTotal,   // 累计溃散（突破失败 → 钱包）
    long MortalReturnStrandsTotal, // 累计坐化归还（修士 → 钱包）
    long BeastIntakeStrandsTotal,  // 累计妖兽吐纳（钱包 → 妖兽）
    long HuntedStrandsTotal,       // 累计猎妖（妖兽 → 游方修士）
    long HuntedBeastsTotal,
    long MintedStonesTotal,        // 累计凝石（枚）
    long CrushedStonesTotal,       // 累计碎石（枚）
    long DugStonesTotal,           // 累计挖石（枚）
    long WandererRebirthsTotal,
    long HauledStonesTotal,        // 累计商队运石（枚）
    long SoldPlantsTotal,          // 累计售药（株）
    long SoldStrandsTotal,         // 累计售药蕴灵（缕——入粮仓）
    long StonesPaidTotal,          // 累计收药付石（枚）
    long ReliefStrandsTotal,       // 累计存药回流放粮（缕）
    long ReliefsTotal,
    long SproutedTotal,
    long WitheredTotal,
    long StrippedTotal,
    long AwakenedTotal,
    long PassedAwayTotal,
    long BreakthroughsTotal,
    long BreakthroughFailuresTotal,
    long BeastTidesTotal,          // 累计兽潮次数
    long WarDeathsTotal,           // 累计战争阵亡（修士：兽潮+内战）
    long WarBeastDeathsTotal,      // 累计战争剿灭妖兽
    long WarReturnStrandsTotal);   // 累计阵亡归还（缕——强制回流泵的表）
