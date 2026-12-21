using QiCycle.Domain.Common;

namespace QiCycle.Domain.Rules;

/// <summary>
/// 坑田规则（玩家侧产业·河对岸篇）——灵稻与宝鱼的共生数值总表。
///
/// 故事（《修仙录·河对岸篇：泉眼坑田》）的守恒翻译：
/// 「泉眼」是坑田灵气总进项（雨养田无此导管）；「宝鱼吃穗三成」是载体间易主
/// （灵气从稻挪到鱼，一缕不灭）；「鱼粪改土、稻谷低品升中品」是<b>稻株蕴灵上限
/// 翻倍</b>（同样株数、每株更饱——品阶不是价格魔法，是真实的吸灵上限）；
/// 「带籽」是鱼群开局蕴灵为零（机缘给的是种子，不是存货）；「留种」是季末
/// 鱼苗留在潭里续下一季。田主（玩家代理）的收成只有稻与鱼两笔易主。
/// </summary>
public sealed record FishRiceRules(
    long SpringMicroPerTick,      // 泉眼涌灵（百万分缕/息）——坑田灵气总进项（隐藏的底）
    long RiceIntakeMicroPerTick,  // 灵稻份额（泉眼分流·稻；余者为宝鱼份额）
    long RiceCapLow,              // 低品稻株蕴灵上限（雨养/无鱼粪之田）
    long RiceCapFertile,          // 中品稻株蕴灵上限（鱼粪肥田——×2 即「低品升中品」的账上实义）
    long FishCap,                 // 鱼群蕴灵上限（饱和不食）
    long SeasonTicks,             // 一季之长（息；季满吃穗·秋收·留种）
    long FishBiteNumerator,       // 季末吃穗份额分子（三成 = 3/10）
    long FishBiteDenominator,     // 季末吃穗份额分母
    long FishSeedKeep,            // 留种鱼苗（缕——季末鱼群留此续田，可持续收成）
    long OxIntakeMicroPerTick,    // 灵牛吐纳（百万分缕/息——经牛转灵粪入旱地改土）
    long FishPopCap,              // 潭中宝鱼繁殖上限（条）
    long FishBreedMin,            // 季末鱼群蕴灵达此值方繁殖（带籽成群；新鱼苗不带灵）
    long StoneSealedQi)           // 灵石封灵（缕/枚）——坑田出产入市平价
{
    /// <summary>标准共生局（河对岸·泉眼坑田）：泉眼 20 缕/息，稻 16 / 鱼 4 分食。</summary>
    public static FishRiceRules Standard => new(
        20 * Qi.MicroPerStrand, 16 * Qi.MicroPerStrand,
        800, 1600, 1200, 100,
        3, 10, 40, 2 * Qi.MicroPerStrand,
        16, 200, 100);

    /// <summary>雨养对照局（同一块荒地不开鱼稻系统）：天雨渗透 10 缕/息全给稻，恒低品上限。</summary>
    public static FishRiceRules RainFed => new(
        10 * Qi.MicroPerStrand, 10 * Qi.MicroPerStrand,
        800, 1600, 1200, 100,
        0, 10, 40, 0,
        16, 200, 100);
}
