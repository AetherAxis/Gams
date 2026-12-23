namespace QiCycle.Domain.Emergence;

/// <summary>
/// 自涌现实验参数（DESIGN.md 2.11 产业阶梯 / 2.12 底层分工）。
///
/// 这里不预置职业、不预置产业，只给「可做的事 + 成本 + 风险 + 收益」：
/// 低阶修士只为活命与攒灵气，自己选择野采、种养、采掘、炼制。
/// 产业是否出现、何时出现、多少人干，全部由个体在规则下的选择涌现出来——
/// 测试只观察结果，不把职业分配给任何代理人。
/// </summary>
public sealed record EmergenceRules(
    int InitialAgents = 48,
    long InitialTotalQi = 200_000,
    long ExternalBuyerPoolQi = 12_000,     // 外部坊市买家愿为成品多付的灵气池（有上限——溢价不是无限套利）
    long StartingAgentQi = 18,             // 开局发下的活命本钱（自钱包 Draw，逐息扣口粮）
    long UpkeepPerTick = 1,                // 每息口粮（回钱包）
    long FieldStartupCost = 30,            // 开荒种养的一次性投入（回钱包）
    int MaxFields = 10,                    // 山坳可耕水田上限
    long FieldYieldRawPerTick = 5,         // 成片灵田每息收成（灵谷/灵药，入田主生药）
    long WorkshopStartupCost = 70,         // 搭炼丹/画符作坊的一次性投入
    long WorkshopInputRaw = 4,             // 每炉耗生药
    long WorkshopOutputQi = 4,             // 成品蕴灵（≤ 原料，加工不增灵）
    long WorkshopSalePriceQi = 12,         // 成品在外市换回的灵气（高于原料——高附加值来源）
    long WorkshopMinRemainingDemandQi = 240, // 至少还剩这么多需求才值得建坊
    long MineStartupCost = 55,             // 占矿的一次性投入（高于开荒——重资产）
    int MaxMines = 4,                      // 山坳可占矿脉数
    long MineYieldQiPerTick = 7,           // 矿脉每息产出（灵石/矿料折灵气）
    long MineCapacityQi = 240,             // 单条矿脉可采总量（会枯竭）
    int WildSuccessPercent = 60,           // 野采遇药概率
    long WildMinYieldRaw = 2,              // 野采单次最少（生药）
    long WildMaxYieldRaw = 4,              // 野采单次最多（生药）
    int WildDeathPermille = 6,             // 野采每息遇险陨落概率（千分之）
    bool AllowProcessing = true)           // 反事实开关：不允许加工
{
    public static EmergenceRules Standard => new();

    /// <summary>野采期望毛收益（生药/息）——个体据风险与收益做选择，不靠外部指定。</summary>
    public double WildExpectedRawPerTick
        => WildSuccessPercent / 100.0 * (WildMinYieldRaw + WildMaxYieldRaw) / 2.0;
}
