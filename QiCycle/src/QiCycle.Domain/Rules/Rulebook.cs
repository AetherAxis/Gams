namespace QiCycle.Domain.Rules;

/// <summary>
/// 灵田规则（阶梯一——DESIGN.md 2.5/数值总表对齐 + 阶梯一新增「灵药寿限」）。
/// </summary>
public sealed record FloraRules(
    int HerbSlots,           // 灵田名额（株）
    double HerbSpawnEvery,   // 生发节律（息/次期望）
    double HerbSpawnJitter,  // 生发节律抖动（×[1−j, 1+j]）
    long HerbIntakeStrands,  // 吐纳基数（缕/息）
    long HerbStorageCap,     // 单株蕴灵上限（缕）
    long HerbLifespanMin,    // 寿限下限（息，含）
    long HerbLifespanMax);   // 寿限上限（息，含）

/// <summary>
/// 修士规则（阶梯二——DESIGN.md 2.2 账户体系/3.1 境界表·炼气采速/3.4 寿元对齐）。
/// 阶段二无境界无突破：修士只采集与坐化，体内灵气即全部持有
/// （DESIGN.md 的 invested 已炼修为在后续阶梯引入——修为这个「坑」是修士持有
/// 不至于吞掉大半个盘的关键，阶段二的实测会证明这一点）。
/// </summary>
public sealed record MortalRules(
    int PopCap,                // 人口上限（村 8）
    int PopFloor,              // 生态保底：不足此数必有新血觉醒（村庄不灭）
    double AwakenEvery,        // 觉醒节律（息/次期望）
    double AwakenChance,       // 觉醒机缘（常态掷骰）
    long MortalLifespanMin,    // 寿元下限（息，60 岁 × 12 息/年）
    long MortalLifespanMax,    // 寿元上限（息，82 岁）
    long HarvestBaseStrands,   // 采集基数（缕/息，炼气采速 × 灵根倍率）
    long ShallowLeaveStrands,  // 浅采下手线（留青：每株至少留存，植株存续）
    bool GreedyHarvest,        // 贪婪采集（见株割到死——对照病根，非默认）
    IReadOnlyList<SpiritRoot> Roots,          // 灵根谱
    IReadOnlyList<string> AwakenerNames)      // 名册（叙事落款）
{
    /// <summary>无人之局（阶梯一：无修士，纯载体循环）。</summary>
    public static MortalRules Disabled =>
        new(0, 0, 60.0, 0.5, 720, 984, 10, 100, false,
            Array.Empty<SpiritRoot>(), Array.Empty<string>());
}

/// <summary>
/// 规则册——一方天地的参数（不可变，按阶梯分页）。
/// 数值与 DESIGN.md 五·数值总表对齐（灵植 12 株·12 缕/息·上限 3000；村盘 10 万缕；
/// 村民 8 人·保底 3·炼气采速 10·寿元 60–82 岁·灵根谱 3.3）。
/// <b>灵药寿限</b>为阶梯一新增规则（DESIGN.md 原设定灵植不死）。
/// 后续阶梯在此册上逐级加页，不改前面的页。
/// </summary>
public sealed record Rulebook(
    string RegionName,
    long TotalStrands,       // 立账之盘（永不变）
    FloraRules Flora,
    MortalRules Mortals,
    double GrowthFloor,      // 浓度负反馈：长势下限
    double GrowthSpan)       // 长势跨度（满盘时 = floor + span）
{
    /// <summary>
    /// 阶梯二标准局：青禾村（村盘 10 万缕），修士入局。
    /// greedyHarvest = true 即 v9 病根对照（见株割到死）。
    /// </summary>
    public static Rulebook Stage2(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false)
        => new(
            regionName,
            totalStrands,
            new FloraRules(
                HerbSlots: 12,
                HerbSpawnEvery: 12.0,
                HerbSpawnJitter: 0.4,
                HerbIntakeStrands: 12,
                HerbStorageCap: 3_000,
                HerbLifespanMin: 400,
                HerbLifespanMax: 800),
            new MortalRules(
                PopCap: 8,
                PopFloor: 3,
                AwakenEvery: 60.0,
                AwakenChance: 0.5,
                MortalLifespanMin: 720,   // 60 岁 × 12 息/年
                MortalLifespanMax: 984,   // 82 岁
                HarvestBaseStrands: 10,   // 炼气采速，× 灵根倍率
                ShallowLeaveStrands: 100, // 下手线：留青
                GreedyHarvest: greedyHarvest,
                Roots: Codex.StandardRoots,
                AwakenerNames: Codex.VillageNames),
            GrowthFloor: 0.2,
            GrowthSpan: 1.3);

    /// <summary>阶梯一标准局：无人之局（修士规则禁用——纯载体循环）。</summary>
    public static Rulebook Stage1(string regionName = "青禾村", long totalStrands = 100_000)
        => Stage2(regionName, totalStrands) with { Mortals = MortalRules.Disabled };
}
