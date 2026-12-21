using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>进山空手：白走一程，只见荒草冷石。</summary>
public sealed record ExpeditionEmpty(long Tick, CultivatorId ExplorerId) : IDomainEvent;

/// <summary>进山采得一株散生灵药（整株易主——一颗一颗，采完就没有）。</summary>
public sealed record ExpeditionHerbGathered(long Tick, CultivatorId ExplorerId, int Grade, Qi Qi) : IDomainEvent;

/// <summary>进山猎得一头灵兽（整头易主——有陨落风险，高品阶高回报）。</summary>
public sealed record ExpeditionBeastHunted(long Tick, CultivatorId ExplorerId, int Grade, Qi Qi) : IDomainEvent;

/// <summary>进山陨落（猎兽反噬或山险）：随身灵气＋已炼修为全额归还山野钱包。</summary>
public sealed record ExpeditionHunterDied(long Tick, CultivatorId ExplorerId, int Grade, Qi Returned) : IDomainEvent;

/// <summary>山险负伤（减益：不产灵气、不增不减，只损脚力）。</summary>
public sealed record ExpeditionInjured(long Tick, CultivatorId ExplorerId) : IDomainEvent;
