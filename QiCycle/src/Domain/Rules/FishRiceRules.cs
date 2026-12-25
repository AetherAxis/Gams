using QiCycle.Domain.Common;

namespace QiCycle.Domain.Rules;

/// <summary>
/// 坑田规则（玩家侧产业·河对岸篇）——灵稻与宝鱼的共生数值总表。
///
/// 故事（《修仙录·河对岸篇：泉眼坑田》）的守恒翻译：
/// 「泉眼」是坑田灵气总进项（雨养田无此导管）；「宝鱼吃穗三成」是载体间易主
/// （灵气从稻挪到鱼，一缕不灭）；「带籽」是鱼群开局蕴灵为零（机缘给的是种子，不是存货）；
/// 「留种」是季末鱼苗留在潭里续下一季。田主（玩家代理）的收成只有稻与鱼两笔易主。
///
/// 两剂品阶轨（2026-12-25 十拍「灵稻 默认是下品，加一次灵鱼肥变成中品，
/// 再加一次灵牛肥变成上品。灵鱼同理，默认是下品。鱼稻共生，随灵稻，一起涨品阶」）：
/// 灵稻默认下品；灵鱼肥一剂（鱼粪在田）升中品；灵牛肥一剂（牛在栏）升上品——
/// 一剂一档、封顶上品。稻株/鱼群上限皆照三品总表 <see cref="GradeRules"/>
/// （稻 800/1600/2400、鱼 400/800/1200——品阶的账上实义是吸灵上限，不是价格魔法）；
/// 灵鱼随稻同品阶（中品鱼群饱和不食则钳吃穗，升上品后放开）。
/// </summary>
public sealed record FishRiceRules(
    long SpringMicroPerTick,      // 泉眼涌灵（百万分缕/息）——坑田灵气总进项（隐藏的底）
    long RiceIntakeMicroPerTick,  // 灵稻份额（泉眼分流·稻；余者为宝鱼份额）
    long SeasonTicks,             // 一季之长（息；季满吃穗·秋收·留种）
    long FishBiteNumerator,       // 季末吃穗份额分子（三成 = 3/10；0＝无鱼之局）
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
        100, 3, 10, 40, 2 * Qi.MicroPerStrand,
        16, 200, 100);

    /// <summary>雨养对照局（同一块荒地不开鱼稻系统）：天雨渗透 10 缕/息全给稻，恒下品上限。</summary>
    public static FishRiceRules RainFed => new(
        10 * Qi.MicroPerStrand, 10 * Qi.MicroPerStrand,
        100, 0, 10, 40, 0,
        16, 200, 100);
}
