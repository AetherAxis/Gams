using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>封顶修士束装上行（阶梯六：地方困不住大道——修为随身，两区各记一笔）。</summary>
public sealed record CultivatorEmigrated(
    long Tick, CultivatorId Cultivator, string LedgerName, string ToRegion, Qi CarriedQi) : IDomainEvent;

/// <summary>修士入册（阶梯六：上级天地更宽——随身的修为即本区进项）。</summary>
public sealed record CultivatorImmigrated(
    long Tick, CultivatorId Cultivator, string LedgerName, string FromRegion, Qi CarriedQi) : IDomainEvent;

/// <summary>游方修士跨区（阶梯六：封顶上行村→镇→市，转世归乡市→村——灵石随身，
/// 玩家代理的完整攀登与轮回）。</summary>
public sealed record WandererMigrated(
    long Tick, string FromRegion, string ToRegion, Qi CarriedQi) : IDomainEvent;

/// <summary>商队收药（阶梯六：上级坊市下乡，割田间熟药入粮仓——只割浅采线之上，田里留青）。</summary>
public sealed record CaravanHerbsCollected(
    long Tick, string BuyerRegion, string SellerRegion, Qi HerbQi) : IDomainEvent;

/// <summary>商队货款（v18 有对价：买方坊市按平价整枚付灵石——货上行、钱下行）。</summary>
public sealed record CaravanStonesPaid(
    long Tick, string BuyerRegion, string SellerRegion, int Stones) : IDomainEvent;

/// <summary>保护费缴出（v18 实物化：受庇护的居民按人头折实物——药、兽、灵石，
/// 不缴灵气；生产者自田林缴、消费者自粮仓缴）。</summary>
public sealed record LevyPaid(
    long Tick, string PayerRegion, string CollectorRegion, Qi Goods, int Stones, int Heads) : IDomainEvent;

/// <summary>保护费收讫（v18 实物化：税粮入上级坊市粮仓——镇民的口粮；
/// 税石入上级坊市库存——镇的采购金。坐镇者是收税权的门神，不是税款归属人）。</summary>
public sealed record LevyReceived(
    long Tick, string PayerRegion, string CollectorRegion, Qi Goods, int Stones) : IDomainEvent;
