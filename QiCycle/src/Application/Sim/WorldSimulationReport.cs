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
    SteadyStateAnalysis? Steady,
    long Awakened,              // v16 门槛流量金字塔：累计觉醒（分母）
    long FoundationEntries,     // 累计一生摸到筑基（分子）
    long GoldenCoreEntries);    // 累计一生摸到金丹

/// <summary>多村/多镇合计（v17 全量世界局：99 村 8 镇的聚合读数——
/// 代表区给细账，合计给天下大势）。</summary>
public sealed record RegionCensus(
    int RegionCount,
    long Awakened,
    long FoundationEntries,
    long GoldenCoreEntries,
    long Mortals,               // 在册修士合计
    long MortalHoldings,        // 修士持有合计（灵气+修为+持石封灵）
    long MortalInvested,        // 其中修为锁仓
    long HerbQi,                // 灵田蕴灵合计
    long BeastQi,
    long MarketStones,          // 坊市灵石库存合计（枚）
    long MarketGranary,         // 坊市粮仓合计（缕）
    long GrainFed,              // 坊市放粮合计（缕——v18 消费者层级口粮：粮仓即田）
    long WarDeaths,             // 阵亡合计（兽潮+内战）
    long BeastTides);

/// <summary>门槛流量金字塔（v16）：一生摸到筑基/金丹的流量比例（站姿金字塔会被寿命压平，
/// 流量口径才是「修仙路有多难」的诚实读数）。</summary>
public static class PyramidFlow
{
    public static string Describe(long awakened, long foundation, long goldenCore)
    {
        if (awakened <= 0) return "无觉醒";
        var fPct = 100.0 * foundation / awakened;
        var gPct = 100.0 * goldenCore / awakened;
        return $"觉醒 {awakened} → 筑基 {foundation}（{fPct:F1}%）→ 金丹 {goldenCore}（{gPct:F2}%）";
    }
}

/// <summary>上行链流量（阶梯六核心叙事的数字：人上去了多少、货运上来多少、游方走了多远；
/// v18 灵物经济：药上行皆有对价（灵石货款下行），税改实物——缕与枚分记）。</summary>
public sealed record UpchainFlows(
    long VillageEmigrated,       // 村→镇 人次
    long VillageCarriedStrands,  // 村民+游方随身带走的缕（纯人走——不含商运的药与税）
    long TownImmigrated,
    long TownEmigrated,          // 镇→市 人次
    long CityImmigrated,
    long HerbsUpToTown,          // 商队收购：村 → 镇（缕——平价，灵石货款下行）
    long HerbsUpToCity,          // 商队收购：镇 → 市（缕——粮仓余粮上市，口粮留镇）
    long GrainFedInTowns,        // 镇坊市放粮合计（缕——v18 消费者层级口粮）
    long GrainFedInCity,         // 市坊市放粮合计（缕）
    long CaravanStonesDownToVillages, // 商队货款下行：村坊市收讫（枚——乡下的钱）
    long VillageXferOut,         // 村跨区出项合计（缕：人 + 货 + 税）
    long VillageXferIn,          // 村跨区入项合计（缕：游方归乡随身 + 商队货款）
    long TownXferIn,
    long TownXferOut,
    long CityXferIn,
    long WandererSteps,          // 游方跨区步数（上行 + 归乡）
    long WandererRebirths,       // 游方转世次数（哪一区坐化的合计）
    long VillagePollTaxPaid,     // 村实物保护费缴出（缕：药+兽）
    long TownPollTaxPaid,        // 镇实物保护费缴出（缕：税粮）
    long TownPollTaxReceived,    // 镇收讫实物保护费（缕：村缴）
    long CityPollTaxReceived,    // 市收讫实物保护费（缕：镇缴）
    long VillagePollTaxStonesPaid, // 村保护费灵石缴出（枚）
    long TownPollTaxStonesPaid,    // 镇保护费灵石缴出（枚）
    long TownPollTaxStonesReceived,  // 镇收讫保护费灵石（枚）
    long CityPollTaxStonesReceived); // 市收讫保护费灵石（枚）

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
    RegionCensus? VillagesAll,  // v17 全量局：诸村合计（1+1+1 局为 null；现实口径 81 村）
    RegionCensus? TownsAll,     // v17 全量局：诸镇合计（现实口径 9 镇）
    UpchainFlows Flows,
    IReadOnlyList<IDomainEvent> EventsTail,
    IReadOnlyList<JournalEntry> JournalTail,
    double NetPerTick,           // 全郡净流（跨区不动钱包——应近零；抽散在诸村、还聚于郡治，
                                 // 故必须全郡口径，代表区三家之和不抵未采样地的进项）
    double IntakePerTick,        // 全郡吐纳（读数：钱包对全部地盘的出账）
    double ReturnPerTick,        // 全郡归还（读数：全部地盘对钱包的回账）
    bool Liveness,
    bool UpchainFlow,
    bool WandererLoop,
    bool FlowBalanced,
    bool Passed,
    string[] FailReasons);
