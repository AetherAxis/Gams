namespace QiCycle.Domain.Rules;

using QiCycle.Content;

/// <summary>
/// 大境界之门（v16「门槛」——DESIGN.md 3.2 升格为天地之法，对一切修士生效）。
///
/// 小层是「稳步」（成数 92/85/75，四成溃散，可重试）；大境界是「墙」：
/// 跨境界的那一掷走门——**黄金窗口**（窗口外命不给你掷，不是骰子小）、
/// **一生限次**（掷完即此生无门，窗口内攒满也无处使劲）、**门后冷却**（败者疗伤数年）、
/// **六成溃散**（大境界破不得，损得更狠）。墙的筛选力不在骰子（60%×5 次纯骰近九成九成），
/// 而在**窗口内攒不攒得满需求**——穷村凡子一辈子攒不满一期，骰子再仁慈也没机会掷：
/// 艰辛的本体是时间与经济，不是概率虐待。
///
/// 类型共识的目标量级（见 DESIGN 3.5）：筑基百里挑一（1–3%）、金丹万里挑一到五里挑一。
/// 金丹门窗口对 NPC 即「金丹窗口长于筑基寿」的算术墙：镇上筑基寿尽前掷不中，此生止步。
/// </summary>
public sealed record RealmGate(
    long WindowMinTicks,      // 窗口下限（息——觉醒起算的岁数；窗口前不掷）
    long WindowMaxTicks,      // 窗口上限（息——窗口后此路不通）
    double Chance,            // 门内成数（DESIGN 3.2：筑基 60% · 金丹 45%）
    int MaxAttempts,          // 一生限次（掷完即无门）
    long CooldownTicks,       // 门后冷却（息——败者疗伤）
    double FailDissipateRate) // 门内失败溃散率（大境界更狠：六成）
{
    /// <summary>
    /// 标准门序列（**content/realms.yaml·realms[].gate 加载，2026-12-25 二批并入**——换皮一处改；
    /// 按境序：炼气→筑基门、筑基→金丹门）。12 息 = 1 岁（年↔息转换，TicksPerYear 一致性由
    /// StageWikiSyncTests 校验）。（DESIGN 3.2 玩家侧另有窗口前 ×0.1 与窗口后指数衰减的软沿
    /// ——实验室取硬窗口，口径更干净；窗口前 ×0.1 留作游戏侧细节。）
    /// </summary>
    public static readonly RealmGate[] Standard =
        ContentPack.Realms.Realms
            .Where(r => r.Gate is not null)
            .Select(r => new RealmGate(
                r.Gate!.WindowYears is { Count: >= 2 } ? r.Gate.WindowYears[0] * ContentPack.TicksPerYear : 0,
                r.Gate.WindowYears is { Count: >= 2 } ? r.Gate.WindowYears[1] * ContentPack.TicksPerYear : 0,
                r.Gate.Chance, r.Gate.Attempts,
                r.Gate.CooldownYears * ContentPack.TicksPerYear,
                r.Gate.FailDissipate))
            .ToArray();

    /// <summary>
    /// 按境位取门（**安全取法**——不依赖数组下标对位）：
    /// 直接读包 realms[realmIndex].gate，无门之境（如金丹封顶）返回 null。
    /// Standard 数组下标对位只在「无门境全排尾」时才成立——新增无门中段境时会整体错位，
    /// 故新代码一律走本方法；Standard 保留供既有测试对照包口径。
    /// </summary>
    public static RealmGate? GateOf(int realmIndex)
    {
        var r = realmIndex >= 0 && realmIndex < ContentPack.Realms.Realms.Count
            ? ContentPack.Realms.Realms[realmIndex]
            : null;
        if (r?.Gate is null) return null;
        return new RealmGate(
            r.Gate.WindowYears is { Count: >= 2 } ? r.Gate.WindowYears[0] * ContentPack.TicksPerYear : 0,
            r.Gate.WindowYears is { Count: >= 2 } ? r.Gate.WindowYears[1] * ContentPack.TicksPerYear : 0,
            r.Gate.Chance, r.Gate.Attempts,
            r.Gate.CooldownYears * ContentPack.TicksPerYear,
            r.Gate.FailDissipate);
    }
}
