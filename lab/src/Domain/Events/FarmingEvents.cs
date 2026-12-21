using QiCycle.Domain.Common;

namespace QiCycle.Domain.Events;

/// <summary>季末鱼吃穗：宝鱼跃起吃三成稻穗——灵稻蕴灵易主入鱼腹（转移，一缕不灭）。</summary>
public sealed record FishAteRice(long Tick, Qi BittenQi) : IDomainEvent;

/// <summary>秋收：稻全割、鱼捞大留小，所得易主入田主粮仓（稻入灵稻仓、鱼入宝鱼仓）。</summary>
public sealed record SeasonHarvested(long Tick, Qi RiceQi, Qi FishQi) : IDomainEvent;

/// <summary>宝鱼繁殖（带籽成群）：季末鱼群蕴灵达标则条数翻倍至潭容上限——新鱼苗不带灵，一缕不增。</summary>
public sealed record FishBred(long Tick, int FishCount) : IDomainEvent;

/// <summary>灵牛入栏：山上来牛，牛拉灵粪改土山上旱地（第六回·机缘）。</summary>
public sealed record OxArrived(long Tick) : IDomainEvent;
