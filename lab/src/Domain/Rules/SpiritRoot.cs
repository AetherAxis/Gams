namespace QiCycle.Domain.Rules;

/// <summary>
/// 灵根（值对象）——修士的资质：采集速率倍率（DESIGN.md 3.3，转世随机重掷）。
/// 资质只决定采得快慢，不决定世界总量——搬运工的腿脚，不是水龙头。
/// </summary>
public sealed record SpiritRoot(string Name, double Mult, int Weight)
{
    /// <summary>倍率的定点表示（百万分比）——采集意愿走整数账。</summary>
    public long MultMicro => (long)Math.Round(Mult * 1_000_000.0);

    public override string ToString() => $"{Name}×{Mult}";
}
