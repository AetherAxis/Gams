namespace QiCycle.Domain.Audit;

/// <summary>
/// 产业恒等式审计结果（一产业一账——某聚合根从立账到现在的守恒核对）：
/// IdentityError == 0 即该产业内灵气无一缕凭空生灭。
/// </summary>
public sealed record FieldAudit(long Tick, long IdentityError)
{
    public bool Passed => IdentityError == 0;
    public override string ToString() => $"[{Tick,6}] 产业恒等式误差 {IdentityError}";
}
