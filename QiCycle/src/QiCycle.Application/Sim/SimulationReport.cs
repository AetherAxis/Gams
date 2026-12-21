using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>
/// 一局模拟的验收报告：恒等式逐息核验、稳态分析、活口判定。
/// <see cref="Passed"/> 是全部判据的合取——测试与命令行都用它。
/// </summary>
public sealed record SimulationReport(
    Rulebook Rules,
    ulong Seed,
    long Ticks,
    long InvariantChecks,
    IReadOnlyList<AuditResult> InvariantViolations,
    SteadyStateAnalysis? Steady,
    bool Liveness,
    long SproutedTotal,
    long WitheredTotal,
    IReadOnlyList<IDomainEvent> EventsTail,
    IReadOnlyList<JournalEntry> JournalTail,
    bool RequireSteadyState,
    bool Passed,
    string[] FailReasons);
