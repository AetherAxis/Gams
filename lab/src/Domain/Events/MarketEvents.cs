using QiCycle.Domain.Common;

namespace QiCycle.Domain.Events;

/// <summary>坊市开张（演化节点：村中修士渐多，互通有无，集市自然成形——货架空空从零攒起）。</summary>
public sealed record MarketOpened(long Tick) : IDomainEvent;

/// <summary>商队运石：矿藏 → 坊市库存（n 枚——乡下的钱，是商队一枚枚背上来的）。</summary>
public sealed record StonesHauled(long Tick, int Count) : IDomainEvent;

/// <summary>平价收药：游方修士整株售予 n 株（药入粮仓），坊市库存支付 stones 枚灵石。</summary>
public sealed record HerbsSold(long Tick, string Seller, int Plants, Qi HerbQi, int StonesPaid) : IDomainEvent;

/// <summary>粮仓存药回流：田荒时村民取粮仓存药粮（你卖的药在荒年养活全村）。</summary>
public sealed record GranaryRelief(long Tick, string Villager, Qi Relieved) : IDomainEvent;

/// <summary>坊市放粮（v18 消费者层级口粮：商路与保护费运上来的灵药入修士之口——
/// 纯消费者层级的修士吃粮不吃田，粮仓即田）。</summary>
public sealed record MarketGrainFed(long Tick, string Mortal, Qi Grain) : IDomainEvent;
