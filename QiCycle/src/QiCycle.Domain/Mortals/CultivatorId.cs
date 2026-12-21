namespace QiCycle.Domain.Mortals;

/// <summary>修士编号（区域内递增，永不复用——坐化者的号随之入土，账本认它）。</summary>
public readonly record struct CultivatorId(long Serial)
{
    public override string ToString() => $"修士#{Serial}";
}
