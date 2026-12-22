namespace QiCycle.Application.Sim;

/// <summary>
/// 一局终了的循环总计（叙事统计的汇总快照）——数的是事，不是账。
/// </summary>
public sealed record CycleTotals(
    long Sprouted,          // 灵药生发
    long Withered,          // 灵药枯亡（寿尽）
    long Stripped,          // 灵药薅死（贪婪采集，仅贪婪局非零）
    long BeastSpawned,      // 妖兽出没
    long HuntedBeasts,      // 妖兽被猎
    long HuntedStrands,     // 猎妖精气累计
    long MintedStones,      // 凝石累计（枚）
    long DugStones,         // 挖石累计（枚）
    long CrushedStones,     // 碎石累计（枚）
    long HauledStones,      // 商队运石累计（枚）
    long SoldPlants,        // 售药累计（株）
    long SoldStrands,       // 售药蕴灵累计（缕——入粮仓）
    long StonesPaid,        // 收药付石累计（枚）
    long ReliefStrands,     // 存药回流放粮累计（缕）
    long WandererRebirths,  // 游方修士转世
    long Awakened,          // 修士觉醒
    long PassedAway,        // 修士坐化
    long Breakthroughs,     // 突破成功
    long BreakthroughFailures, // 突破失败
    long Capped,            // 封顶（本地天梯之巅）
    long HarvestedStrands,       // 易主累计（灵药 → 修士）
    long RefinedStrands,         // 炼化累计（灵气 → 修为）
    long DissipatedStrands,      // 溃散累计（突破失败 → 钱包）
    long WitherReturnStrands,    // 枯亡归还累计（灵药 → 钱包）
    long MortalReturnStrands,    // 坐化归还累计（修士 → 钱包）
    long BeastTides,             // 兽潮爆发
    long WarDeaths,              // 修士阵亡（兽潮 + 内战）
    long WarBeastDeaths,         // 妖兽剿灭（兽潮战场上）
    long WarReturnStrands,       // 阵亡归还累计（缕——强制回流泵）
    long FoundationEntries = 0,  // v16 门槛流量：一生摸到筑基
    long GoldenCoreEntries = 0); // v16 门槛流量：一生摸到金丹
