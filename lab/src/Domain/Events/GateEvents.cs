using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>此生无门（v16）：大境界门的一生限次掷尽——攒得再满也无处使劲，
/// 修仙路上最常见的死法不是死，是「就这样了」。</summary>
public sealed record GateExhausted(long Tick, CultivatorId Cultivator, string LedgerName, string RealmTitle) : IDomainEvent;
