using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

namespace QiCycle.Application.Sim;

/// <summary>单区的结局（世界局按区留影：核账、稳态数据、末次审计）。</summary>
public sealed record RegionOutcome(
    Rulebook Rules,
    AuditResult LastAudit,
    long InvariantChecks,
    IReadOnlyList<AuditResult> InvariantViolations,
    SteadyStateAnalysis? Steady);

/// <summary>上行链流量（阶梯六核心叙事的数字：人上去了多少、货运上来多少、游方走了多远）。</summary>
public sealed record UpchainFlows(
    long VillageEmigrated,       // 村→镇 人次
    long VillageCarriedStrands,  // 村民+游方随身带走的缕（纯人走——不含商运的药与石）
    long TownImmigrated,
    long TownEmigrated,          // 镇→市 人次
    long CityImmigrated,
    long HerbsUpToTown,          // 商队收药：村 → 镇（缕）
    long HerbsUpToCity,          // 商队收药：镇 → 市（缕）
    long StonesUpToTown,         // 商队收石：村 → 镇（枚）
    long StonesUpToCity,         // 商队收石：镇 → 市（枚）
    long VillageXferOut,         // 村跨区出项合计（缕：人 + 货）
    long VillageXferIn,          // 村跨区入项合计（缕：游方归乡随身）
    long TownXferIn,
    long TownXferOut,
    long CityXferIn,
    long WandererSteps,          // 游方跨区步数（上行 + 归乡）
    long WandererRebirths,       // 游方转世次数（哪一区坐化的合计）
    long VillagePollTaxPaid,     // 村人口税缴出（缕：村→镇坐镇者）
    long TownPollTaxPaid,        // 镇人口税缴出（缕：镇→市坐镇者）
    long TownPollTaxReceived,    // 镇收讫人口税（缕：村缴）
    long CityPollTaxReceived);   // 市收讫人口税（缕：镇缴）

/// <summary>
/// 世界局的模拟报告（阶梯六——区划/迁徙）。判定口径与单区局不同，是<b>诚实的新页</b>：
/// 村被设计为被上行链抽薄（钱包与持有随徙出下移——EconLab v12 的既证发现），
/// 故不套用单区「钱包收敛」的稳态判据；世界局判的是：
/// 恒等式（三区 + 全图，含跨区项）逐息为零、三区皆活、上行链在流（人 + 货 + 游方轮回）、
/// 全图流量相抵（跨区不动钱包——三区净流之和应近零）。
/// 单区稳态数据照采（Steady），只作读数，不作判据。
/// </summary>
public sealed record WorldSimulationReport(
    WorldRulebook Rules,
    ulong Seed,
    long Ticks,
    long InvariantChecks,        // 逐息核账次数（三区 × 息数 + 全图 × 息数）
    long GlobalErrorMax,         // 全图恒等式误差之最（必须为 0）
    long GlobalStoneErrorMax,    // 全图枚数账误差之最（必须为 0）
    RegionOutcome Village,
    RegionOutcome Town,
    RegionOutcome City,
    UpchainFlows Flows,
    IReadOnlyList<IDomainEvent> EventsTail,
    IReadOnlyList<JournalEntry> JournalTail,
    double NetPerTick,           // 三区净流之和（跨区不动钱包——应近零）
    double IntakePerTick,        // 三区吐纳之和（读数）
    double ReturnPerTick,        // 三区归还之和（读数）
    bool Liveness,
    bool UpchainFlow,
    bool WandererLoop,
    bool FlowBalanced,
    bool Passed,
    string[] FailReasons);
