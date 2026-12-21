using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Events;

/// <summary>修士觉醒：凡人灵根发动，入道采药（账本不动——觉醒不走账，灵气从药上来）。</summary>
public sealed record CultivatorAwakened(long Tick, CultivatorId Cultivator, string LedgerName, SpiritRoot Root) : IDomainEvent;

/// <summary>修士坐化：寿尽，随身灵气＋已炼修为全额归还创世钱包——修士循环的回流半边。</summary>
public sealed record CultivatorPassedAway(long Tick, CultivatorId Cultivator, string LedgerName, Qi ReturnedQi) : IDomainEvent;

/// <summary>突破成功：本层需求炼入修为（账户内转移，不动钱包）——修为大坑的一次入仓。</summary>
public sealed record BreakthroughSucceeded(
    long Tick, CultivatorId Cultivator, string LedgerName,
    int ToRealm, int ToLayer, string RealmTitle, Qi RefinedQi) : IDomainEvent;

/// <summary>突破失败：四成灵气溃散归还钱包（灵气回家的另一条小路）。</summary>
public sealed record BreakthroughFailed(
    long Tick, CultivatorId Cultivator, string LedgerName, Qi DissipatedQi) : IDomainEvent;

/// <summary>修士封顶：本地天梯之巅（筑基圆满——再往上要更大的天地）。</summary>
public sealed record CultivatorCapped(
    long Tick, CultivatorId Cultivator, string LedgerName, string RealmTitle) : IDomainEvent;
