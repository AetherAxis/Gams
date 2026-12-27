namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Rules;

/// <summary>
/// 修【修炼与破境】规则参数——**境界绑定自内容包读（content/realms.yaml，2026-12-25 二批并入）**：
/// 丹名（门丹/层丹对口）、寿元上限、门参数（窗口/限次/冷却/τ）、层段对口全在包里（换皮一处改
/// ——武道版境界/食药/资质全换）；本 record 只持**机制参数**（年息/消化期/层段折扣/门内败散）。
/// 天梯与对口见包：炼气 9 层（入二/三层口粮、入四~六层凝元丹、入七~九层固元丹）→ 筑基门（筑基丹）；
/// 筑基 3 层（入中/后期培元丹）→ 金丹门（九转金丹）；金丹 3 层封顶（小层不设段、圆满即人间至境）。
/// 灵根＝消化收率（定标挂炼化需求——需求÷倍率，不生不灭）；小层稳步成数在包 realms[].breakChance；
/// 破境延寿：寿元抬至新境上限（LifespanTicksFor）；寿尽坐化：全额归还天地（修·四）。
/// </summary>
public sealed record CultivationRules(
    int TicksPerYear = 12,
    long PillDigestTicks = 12,           // 丹炼化期：一年（服丹闭关——突破的时间瓶颈）
    long RawHerbDigestTicks = 24,        // 生药炼化期：两年（原料难化——慢且半损）
    long BeastLootDigestTicks = 24,      // 兽躯炼化期：两年（杀兽即吞——妖兽是行走的熟粮，全额但也要化）
    int TierDiscountPercent = 50)        // 层段折扣：境界每高一段对低阶药打对折
{
    public static CultivationRules Standard => new();

    /// <summary>realmIndex 对应的包境界（越界抛——金丹封顶境在包内，无门无段）。</summary>
    private static PackRealm RealmAt(int realmIndex)
        => realmIndex >= 0 && realmIndex < ContentPack.Realms.Realms.Count
            ? ContentPack.Realms.Realms[realmIndex]
            : throw new ArgumentOutOfRangeException(nameof(realmIndex), $"无此境位 {realmIndex}");

    /// <summary>本境末层门丹（炼气→筑基丹、筑基→九转金丹；金丹封顶无门返回 null）。</summary>
    public string? GatePillFor(int realmIndex) => RealmAt(realmIndex).Gate?.Pill;

    /// <summary>
    /// 子门丹（2026-12-28 拍板「练气三段套娃·中后期之间加门丹」）：
    /// 当前层是某个带 subGate 的 stage 的末层时，返回子门丹名；否则 null。
    /// 子门是同境之内段与段之间的门——如练气六层末→七层须破障丹。
    /// </summary>
    public string? SubGatePillFor(int realmIndex, int layer)
    {
        var currentLayerNumber = layer + 1; // 1-based
        var stage = RealmAt(realmIndex).Stages.FirstOrDefault(s => currentLayerNumber >= s.FromEnter && currentLayerNumber <= s.ToEnter);
        if (stage?.SubGate == null) return null;
        // 只在 stage 的末层（currentLayerNumber == toEnter）才要掷子门
        return currentLayerNumber == stage.ToEnter ? stage.SubGate.Pill : null;
    }

    /// <summary>子门是否在此层（用于 Cultivate 返回 AtSubGate）。</summary>
    public bool IsAtSubGate(int realmIndex, int layer)
        => SubGatePillFor(realmIndex, layer) != null;

    /// <summary>子门的门参数（窗口/成数/限次/冷却/τ·已转换为息）—— null＝无子门。</summary>
    public RealmGate? SubGateOf(int realmIndex, int layer)
    {
        var currentLayerNumber = layer + 1;
        var stage = RealmAt(realmIndex).Stages.FirstOrDefault(s => currentLayerNumber >= s.FromEnter && currentLayerNumber <= s.ToEnter);
        if (stage?.SubGate is not { } sg) return null;
        if (currentLayerNumber != stage.ToEnter) return null;
        return new RealmGate(
            sg.WindowYears is { Count: >= 2 } ? sg.WindowYears[0] * TicksPerYear : 0,
            sg.WindowYears is { Count: >= 2 } ? sg.WindowYears[1] * TicksPerYear : 0,
            sg.Chance, sg.Attempts,
            sg.CooldownYears * TicksPerYear,
            sg.FailDissipate);
    }

    /// <summary>子门后衰减 τ（息）。</summary>
    public double SubGateTauTicksFor(int realmIndex, int layer)
    {
        var currentLayerNumber = layer + 1;
        var stage = RealmAt(realmIndex).Stages.FirstOrDefault(s => currentLayerNumber >= s.FromEnter && currentLayerNumber <= s.ToEnter);
        return stage?.SubGate is { } sg && currentLayerNumber == stage.ToEnter
            ? sg.TauYears * TicksPerYear : 0;
    }

    /// <summary>本境寿元上限（息＝包 lifespanYears × TicksPerYear）。</summary>
    public long LifespanTicksFor(int realmIndex) => RealmAt(realmIndex).LifespanYears * TicksPerYear;

    /// <summary>未来放出境界寿元预置（息）——元婴 1000 年（未入局）。</summary>
    public long FutureRealmLifespanTicks(int index)
        => ContentPack.Realms.FutureRealms[index].LifespanYears * TicksPerYear;

    /// <summary>
    /// 未来境门丹名（2026-12-27 拍板「金丹不是结局——升级即套娃·换环境换供养单位」）：
    /// 破婴丹/化神丹/破虚丹已定名（realms.yaml·futureRealms.gatePill）——放出时
    /// ① 境条目搬进 realms 主表；② goods.yaml 加同名门丹一味（pillRole: gate）；
    /// ③ 供养链结构不变（新境的资源需求＝新一批练气级劳动）。
    /// </summary>
    public string? FutureGatePillFor(int futureIndex)
        => ContentPack.Realms.FutureRealms[futureIndex].GatePill;

    /// <summary>本境门后衰减 τ（息——窗口外软沿：越窗每岁衰减，GateChanceOf 用）。</summary>
    public double GateTauTicksFor(int realmIndex)
        => (RealmAt(realmIndex).Gate?.TauYears ?? 0) * TicksPerYear;

    /// <summary>
    /// 层进对口来源（content/realms.yaml·stages——进入的层号 fromEnter~toEnter 匹配）：
    ///   • 练气入二/三层＝灵米/灵鱼肉/妖兽肉/辟谷丹（口粮：生食半损·入体半数；辟谷丹全额）；
    ///   • 入四~六层＝凝元丹；入七~九层＝固元丹；筑基入中/后期＝培元丹；
    ///   • 末层走门（门丹）、金丹小层不设段——返回 null＝不做层段对口气限制。
    /// 对口气按来源名记（Cultivator._pillQi），吃别的（野粟、错层丹等）不算。
    /// **段位校验**（<see cref="IsSourceTierValid"/>，2026-12-26 拍板「吃食侧按 tier 校验」）：
    /// 对口名单之上再查料段——来源品的 tier 不得超过修士段＋2（跨段放宽同配方对齐律；
    /// 低段人吃高段物允许〔越级不折〕，高段物低段人吃不着是经济的事）；tier 查不到（未登记）
    /// 按 T0 放行——名单本身已是对口硬门，段位校验只是补第二道闸。
    /// </summary>
    public IReadOnlyList<string>? LayerSourcesFor(int realmIndex, int layer)
    {
        var enter = layer + 2; // 进入的层号（1 起）：当前层索引 layer，目标层号＝layer+2
        var stage = RealmAt(realmIndex).Stages.FirstOrDefault(s => enter >= s.FromEnter && enter <= s.ToEnter);
        return stage is null ? null : stage.Sources;
    }

    /// <summary>
    /// 吃食侧段位校验（2026-12-26 拍板）：某修士（段 tier）吃某来源品（段 goods tier）是否入账。
    /// 规则：来源 tier ≤ 修士 tier＋2（跨段放宽 2 档——与配方对齐律同尺；越级〔高段人吃低段物〕恒过）。
    /// 越两档以上＝「错层食」——吃了不入对口账（对口气不记），只有层段折扣的惩罚还不够狠：
    /// 段差三档以上的东西根本养不动这段的修士（灵米养不动金丹的字面化）。
    /// </summary>
    public static bool IsSourceTierValid(int eaterTier, string sourceName)
    {
        var sourceTier = ContentPack.Goods.Goods
            .FirstOrDefault(g => g.Name == sourceName)?.Tier ?? 0;
        return sourceTier <= eaterTier + MaxSourceTierGap;
    }

    /// <summary>吃食侧跨段放宽档数（与配方对齐律 MaxCrossTierGap 同尺——至少一料当段的精神）。</summary>
    public const int MaxSourceTierGap = 2;

    /// <summary>
    /// 层进所需单一对口丹（stages 单源段即层丹——凝元/固元/培元）；口粮多源段与无段
    /// （末层走门、金丹小层）为 null。旧调用方/测试兼容保留。
    /// </summary>
    public string? LayerPillFor(int realmIndex, int layer)
    {
        var sources = LayerSourcesFor(realmIndex, layer);
        return sources is { Count: 1 } ? sources[0] : null;
    }
}

/// <summary>修·一 小层修炼的结果（同境之内稳步：掷败灵气不动，可再来）。</summary>
public enum CultivateResult
{
    /// <summary>炼化成、层进一。</summary>
    Advanced,
    /// <summary>攒的还不够本层需求（先去劳动）。</summary>
    NotFull,
    /// <summary>诀不在手（无诀不炼——攒满也不掷，灵气原地不动：散气不入脉）。</summary>
    NoIgnition, // 修行未启（十拍：未服引气丹——开脉靠药不靠诀，攒满也压不动层）
    /// <summary>末层已破满——再往上是门，走 Breakthrough。</summary>
    AtLastLayer,
    /// <summary>子门挡路（段末层满·须破障丹子门——同境之内段与段之间的门·走 SubGateBreakthrough）。</summary>
    AtSubGate,
    /// <summary>天梯之巅（金丹圆满即人间至境——再无层可破）。</summary>
    Capped,
    /// <summary>小层成数没掷中（92/85/75）——灵气分毫不动，原地再试。</summary>
    LayerChanceMissed,
    /// <summary>层进需对口来源（练气 1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹；4-6 层凝元丹；7-9 层固元丹；筑基期培元丹）——对口气不足整层需求（每一缕皆须对口），攒满也不掷。</summary>
    NeedPill,
}

/// <summary>修·二 大境界之门的结果（墙的拒绝各有各的狠）。</summary>
public enum BreakthroughResult
{
    /// <summary>破门：境界晋升、寿元抬至新境上限。</summary>
    Success,
    /// <summary>门内掷败：攒份六成溃散归天、冷却开始、限次记一。</summary>
    Fail,
    /// <summary>还没到末层（同境之内还有层可爬）。</summary>
    NotAtLastLayer,
    /// <summary>末层需求没攒满（丹是钥匙不是电梯——攒不攒得满是经济的事）。</summary>
    NotFull,
    /// <summary>对口门丹气不足（硬前置——门之需求每一缕皆须来自对应门丹；吃别的、普通灵气攒得再满也进不了门）。</summary>
    NoPill,
    /// <summary>一生限次已用尽（此生再无门）。</summary>
    OutOfAttempts,
    /// <summary>门后冷却未过（败者疗伤）。</summary>
    Cooldown,
    /// <summary>药力蕴藏未化（闭关中——含门丹在内任何蕴藏未化为可用灵气前不掷门；本息不掷、丹不退）。</summary>
    Retreating,
    /// <summary>金丹之上无境（人间至境——坐化是唯一出口）。</summary>
    Capped,
}
