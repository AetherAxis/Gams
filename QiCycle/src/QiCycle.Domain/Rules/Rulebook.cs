namespace QiCycle.Domain.Rules;

/// <summary>
/// 规则册——一方天地的参数（不可变）。
///
/// 数值与 DESIGN.md 五·数值总表对齐（灵植：12 株 · 12 缕/息 · 上限 3000；
/// 村盘 10 万缕）。<b>灵药寿限</b>为阶梯一的新增规则：DESIGN.md 的灵植不死
/// （吸满冻结），阶梯一为闭合「钱包 ⇄ 载体」循环而立此规——灵药寿尽枯亡，
/// 蕴灵全额归还钱包。饱和因此是<b>动态饱和</b>：田会满，但田里的药会换茬。
/// 后续阶梯（修士、灵石、坊市、区划）在此册上逐级加页，不改前面的页。
/// </summary>
public sealed record Rulebook(
    string RegionName,
    long TotalStrands,       // 立账之盘（永不变）
    int HerbSlots,           // 灵田名额（株）
    double HerbSpawnEvery,   // 生发节律（息/次期望）
    double HerbSpawnJitter,  // 生发节律抖动（×[1−j, 1+j]）
    long HerbIntakeStrands,  // 吐纳基数（缕/息）
    long HerbStorageCap,     // 单株蕴灵上限（缕）
    long HerbLifespanMin,    // 寿限下限（息，含）
    long HerbLifespanMax,    // 寿限上限（息，含）
    double GrowthFloor,      // 浓度负反馈：长势下限
    double GrowthSpan)       // 长势跨度（满盘时 = floor + span）
{
    /// <summary>
    /// 阶段一标准局：青禾村（村盘 10 万缕）。
    /// 寿限 400–800 息（约 33–66 岁，12 息 = 1 年），均值 600 息 × 生发 12 息/株
    /// ——均衡人口恰好在名额附近，田常满而茬常换。
    /// </summary>
    public static Rulebook Stage1(string regionName = "青禾村", long totalStrands = 100_000)
        => new(
            regionName,
            totalStrands,
            HerbSlots: 12,
            HerbSpawnEvery: 12.0,
            HerbSpawnJitter: 0.4,
            HerbIntakeStrands: 12,
            HerbStorageCap: 3_000,
            HerbLifespanMin: 400,
            HerbLifespanMax: 800,
            GrowthFloor: 0.2,
            GrowthSpan: 1.3);
}
