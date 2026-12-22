using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>荒·一：一株野草破土（散生——慢自生、限株，冷启动的活路）。</summary>
public sealed record WildsHerbSprouted(long Tick, int Grade) : IDomainEvent;

/// <summary>荒·一：整株采得（野草 → 采草人，易主不添一缕）。</summary>
public sealed record WildsHerbGathered(long Tick, CultivatorId GathererId, int Grade, Qi Qi) : IDomainEvent;

/// <summary>
/// 荒·二：一头兽游荡而至（蕴灵自钱包划入——威胁与资源是同一笔账）。
/// 开局波 <see cref="IsOpeningWave"/>＝true：冷启动第一息必至的饿兽（自走棋野怪波）。
/// </summary>
public sealed record WildsBeastArrived(long Tick, int Grade, Qi Qi, bool IsOpeningWave) : IDomainEvent;

/// <summary>荒·二：人毙兽（兽躯蕴灵易主为人——战利品，冷启动的第一笔进项）。</summary>
public sealed record WildsBeastSlain(long Tick, CultivatorId VictorId, int Grade, Qi Loot) : IDomainEvent;

/// <summary>荒·二：兽噬人（随身灵气＋修为转入兽腹——兽愈凶；装不下的溢出尸解归天）。</summary>
public sealed record WildsCultivatorDevoured(long Tick, CultivatorId VictimId, int BeastGrade, Qi Absorbed, Qi Overflow) : IDomainEvent;

/// <summary>垦·一：一株种苗下田（人 → 田整株易主——播种是付出，不是收获）。</summary>
public sealed record FarmCropPlanted(long Tick, CultivatorId FarmerId, Qi Seed) : IDomainEvent;

/// <summary>垦·一：年收成（田 → 人整季易主：种苗蕴灵＋年增益——增益自钱包，翻倍收成）。</summary>
public sealed record FarmCropHarvested(long Tick, CultivatorId FarmerId, Qi Harvest) : IDomainEvent;

/// <summary>政·一：自立为王（聚落自然形成，名分自带——谁都可以当，位子立刻生效）。</summary>
public sealed record ChiefClaimed(long Tick, CultivatorId ChiefId, string Location) : IDomainEvent;

/// <summary>政·一：兽波冲首领（额外一头直冲在位首领——位子是实的：领功法之权，也顶更强的兽祸）。</summary>
public sealed record ChiefHuntArrived(long Tick, CultivatorId ChiefId, string Location, Qi Qi) : IDomainEvent;

/// <summary>政·二：决斗挑战（实力高者胜——败者身亡，随身全数归胜者；灵石实物随胜者拿走）。</summary>
public sealed record ChiefChallengeSettled(long Tick, string Location, CultivatorId ChallengerId, CultivatorId ChiefId,
    CultivatorId WinnerId, CultivatorId LoserId, Qi Spoils, Qi Overflow, int SpoilsStones) : IDomainEvent;
