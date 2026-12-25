namespace QiCycle.Domain.Legacy;

/// <summary>灵药编号（区域内递增，永不复用——枯亡者的号随之入土）。</summary>
public readonly record struct HerbId(long Serial)
{
    public override string ToString() => $"灵药#{Serial}";
}
