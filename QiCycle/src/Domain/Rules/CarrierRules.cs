namespace QiCycle.Domain.Rules;

/// <summary>
/// 妖兽林规则（阶梯四——DESIGN.md 数值总表：2 头 · 90 息生发 · 吸灵 10/息 · 蕴灵上限 3000）。
/// 妖兽与灵药同为载体，但不死（万物不死不灭，DESIGN.md 2.2）、村民不猎妖
/// （DESIGN.md 六：妖兽环无人猎杀时冻结在蕴灵上限成「死期存款」，唯修士可开——
/// 阶梯四由游方修士开环）。禁用即无妖兽之林。
/// </summary>
public sealed record BeastRules(
    int BeastSlots,           // 妖兽名额（头）
    double BeastSpawnEvery,   // 出没节律（息/次期望）
    double BeastSpawnJitter,  // 出没节律抖动（×[1−j, 1+j]）
    long BeastIntakeStrands,  // 吸灵基数（缕/息 × 浓度）
    long BeastStorageCap)     // 单头蕴灵上限（缕）
{
    public static BeastRules Disabled => new(0, 90.0, 0.5, 10, 3_000);
}

/// <summary>
/// 灵石矿规则（阶梯四——DESIGN.md 2.7/数值总表：封灵 100 · 凝速 20 息一枚 · 矿容 40
/// · 天然露头 5 枚 · 市面软目标 600 枚）。矿脉凝石＝矿在按自己的节奏吸灵（与草木同族）；
/// 夹断守则：钱包不足一枚封灵则不凝——凝半枚的钱不能凭空蒸发。
/// 市面软目标为坊市时代的稳压器（DESIGN.md 2.7 动态平衡），村局无市可运、被矿容先钳住。
/// 禁用即无矿。
/// </summary>
public sealed record StoneRules(
    long SealedQi,               // 每枚封灵（缕，标准成色恒定）
    int MineCap,                 // 矿容（枚）
    int MineSeed,                // 天然露头（枚，天地初开自带——走账钱包→矿藏）
    double MineInterval,         // 凝石节律（息/枚期望）
    double MineJitter,           // 凝石节律抖动（×[1−j, 1+j]）
    int CirculatingSoftTarget,   // 市面灵石软目标（枚：矿+持石——坊市时代的主稳压器）
    int DigBatch,                // 一镐至多（枚）
    double DigCooldown,          // 挥镐冷却（息）
    bool NpcMinersOnly = false)  // v13：矿藏只由 NPC 矿工/商队采运入坊市——游方（玩家）不得挥镐
{
    public static StoneRules Disabled => new(100, 0, 0, 20.0, 0.5, 600, 5, 30.0);
}

/// <summary>
/// 游方修士规则（阶梯四——玩家代理，压力位）。玩家是青禾村第一个觉醒灵根的凡人
/// （DESIGN.md 2.2），寿元随境界 80/200/500 岁（DESIGN.md 3.1 玩家列——不掷骰，是上限）；
/// 猎妖挑最弱的一头（整头易主）、挥镐挖矿、饥馑时碎石补缺（灵石是底牌，DESIGN.md 2.7）；
/// 寿尽坐化归还修为、转世重修（灵根重掷）——灵石随身传承（DESIGN.md 2.7 遗产存续）。
/// 诚实声明：实验室的玩家为简化代理（无奇遇事件、无坊市购物——待后续阶梯），
/// 但其灵气转移全部走正规账面接口。
/// </summary>
public sealed record WandererRules(
    bool Present,                    // 游方修士在局（false = 无人开环：妖兽与矿皆死期存款）
    IReadOnlyList<long> LifespansInTicks, // 寿元随境界（息：80/200/500 岁 → 960/2400/6000）
    double HuntEvery,                // 猎妖节律（息/次期望）
    double HuntJitter)               // 猎妖节律抖动（×[1−j, 1+j]）
{
    public static WandererRules Disabled => new(false, Array.Empty<long>(), 150.0, 0.4);
}
