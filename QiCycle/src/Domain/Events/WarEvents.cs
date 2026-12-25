using QiCycle.Domain.Common;
using QiCycle.Domain.Legacy;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>兽潮爆发：林压淤满（饱和妖兽累计满阈值），群兽下山攻村——压力阀泄洪。</summary>
public sealed record BeastTideBroke(long Tick, int Beasts) : IDomainEvent;

/// <summary>战争阵亡·修士：兽潮或内战中败亡（Cause 记缘由），随身灵气＋已炼修为
/// 全额尸解归还创世钱包——没有战利品，胜者赢得的只是活着。</summary>
public sealed record WarMortalFell(
    long Tick, CultivatorId Cultivator, string LedgerName, Qi ReturnedQi, string Cause) : IDomainEvent;

/// <summary>战争阵亡·妖兽：来犯之兽被人剿灭，蕴灵尸解归天（不入胜者之体——
/// 战争不是猎杀，妖兽环的强制开环）。</summary>
public sealed record WarBeastFell(
    long Tick, BeastId Beast, string Slayer, Qi ReturnedQi) : IDomainEvent;
