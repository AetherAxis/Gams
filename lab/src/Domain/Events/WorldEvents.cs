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

/// <summary>商队收石（阶梯六：下级坊市库存高于留底才收，至多 2 枚——余石上行）。</summary>
public sealed record CaravanStonesCollected(
    long Tick, string BuyerRegion, string SellerRegion, int Stones) : IDomainEvent;

/// <summary>人口税缴出（v15：受庇护的在册居民按人头缴税，自随身灵气扣取，逐级上行）。</summary>
public sealed record PollTaxPaid(
    long Tick, string PayerRegion, string CollectorRegion, Qi Amount, int Payers) : IDomainEvent;

/// <summary>人口税收讫（v15：上级坐镇者收讫下级缴来的人口税，入其腰包）。</summary>
public sealed record PollTaxReceived(
    long Tick, string PayerRegion, string CollectorRegion, string LordLedgerName, Qi Amount) : IDomainEvent;
