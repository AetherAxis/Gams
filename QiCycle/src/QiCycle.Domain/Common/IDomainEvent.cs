namespace QiCycle.Domain.Common;

/// <summary>
/// 领域事件标记：聚合内发生的有领域含义的事实（生发、枯亡、坐化……）。
/// 聚合根产生事件，由应用层取出（<c>Region.DequeueEvents()</c>）决定如何播报——
/// 领域只陈述发生了什么，不管谁在听。
/// </summary>
public interface IDomainEvent
{
    /// <summary>事件发生时世界已演化多少息。</summary>
    long Tick { get; }
}
