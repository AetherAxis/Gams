namespace QiCycle.Application.Sim;

/// <summary>一息的采样（审计结果的留影）——模拟器逐息记录，供稳态分析。</summary>
public readonly record struct TickSample(
    long Tick,
    long WalletStrands,
    long HerbHoldingsStrands,
    int HerbCount,
    int SaturatedHerbs,
    long DrawnTotal,
    long DepositedTotal,
    long SproutedTotal,
    long WitheredTotal);
