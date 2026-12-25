using QiCycle.Domain.Common;
using QiCycle.Domain.Legacy;

namespace QiCycle.Domain.Events;

/// <summary>灵药生发：田里冒出一株新药（寿限于此刻掷定）。</summary>
public sealed record HerbSprouted(long Tick, HerbId Herb) : IDomainEvent;

/// <summary>灵药枯亡：寿尽，蕴灵全额归还创世钱包——动态饱和的「换茬」半边。</summary>
public sealed record HerbWithered(long Tick, HerbId Herb, Qi ReturnedQi) : IDomainEvent;

/// <summary>灵药薅死：贪婪采集割到死（蕴灵已被整株拿走，植株销名）——v9 病根的现场。</summary>
public sealed record HerbStripped(long Tick, HerbId Herb) : IDomainEvent;
