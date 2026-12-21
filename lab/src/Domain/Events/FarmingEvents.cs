using QiCycle.Domain.Common;

namespace QiCycle.Domain.Events;

/// <summary>季末鱼吃穗：宝鱼跃起吃三成稻穗——灵稻蕴灵易主入鱼腹（转移，一缕不灭）。</summary>
public sealed record FishAteRice(long Tick, Qi BittenQi) : IDomainEvent;

/// <summary>秋收：稻全割、鱼捞大留小，所得易主入田主（稻+鱼两笔易主的总额）。</summary>
public sealed record SeasonHarvested(long Tick, Qi RiceQi, Qi FishQi) : IDomainEvent;

/// <summary>灵牛入栏：山上来牛，牛拉灵粪改土山上旱地（第六回·机缘）。</summary>
public sealed record OxArrived(long Tick) : IDomainEvent;
