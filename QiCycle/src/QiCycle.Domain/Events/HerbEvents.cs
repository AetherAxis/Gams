using QiCycle.Domain.Common;
using QiCycle.Domain.Flora;

namespace QiCycle.Domain.Events;

/// <summary>灵药生发：田里冒出一株新药（寿限于此刻掷定）。</summary>
public sealed record HerbSprouted(long Tick, HerbId Herb) : IDomainEvent;

/// <summary>灵药枯亡：寿尽，蕴灵全额归还创世钱包——动态饱和的「换茬」半边。</summary>
public sealed record HerbWithered(long Tick, HerbId Herb, Qi ReturnedQi) : IDomainEvent;
