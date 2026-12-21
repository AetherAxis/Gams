using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Events;

/// <summary>修士觉醒：凡人灵根发动，入道采药（账本不动——觉醒不走账，灵气从药上来）。</summary>
public sealed record CultivatorAwakened(long Tick, CultivatorId Cultivator, string LedgerName, SpiritRoot Root) : IDomainEvent;

/// <summary>修士坐化：寿尽，体内灵气全额归还创世钱包——修士循环的回流半边。</summary>
public sealed record CultivatorPassedAway(long Tick, CultivatorId Cultivator, string LedgerName, Qi ReturnedQi) : IDomainEvent;
