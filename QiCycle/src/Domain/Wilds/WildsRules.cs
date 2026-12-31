using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阶梯七「荒野垦殖」（DESIGN.md，2026-12-22 拍板：从零重立，逐条设定）总规则：
/// 撤掉预设区划与每息自动吐纳——天地只是一潭沉睡的灵气（唯一钱包），
/// 一切显性产出都是劳动的结果。
///
/// 荒·一【野草自生】：散生灵草慢自生（一息两缕）、限株封顶——野采是活路，不是主路。
///   荒·一·采【一岁一采】（2026-12-31 拍板「去一次只能采一株·防一人竭泽而渔」）：
///   野采（tally＝真采野外自生之草）每人采一株后 12 息内不得再采——公地节律：与灵田一年一熟、
///   矿洞一年一采同拍；只约住连采的竭泽者（散修本就供给受限、节律不 binding），
///   系统过手（安家种本/野药年采——生成即采 tally=false）不受此律。
/// 荒·二【饿兽上门 · 游兽噬人】：冷启动第一息必至一头饿兽（自走棋野怪波）；之后灵兽
/// 游荡而来、主动袭人——威胁催生修炼的需求。
/// 田·四【事实首领】（2026-12-23 拍板「没有村长——占多少灵田」）：兽波额外一头直冲
/// **该地田最多者**（冲的是田账上涌现的出头鸟不是实力）——枪打出头鸟，天地给
/// 土地兼并上自然反压；胜负仍只看实力。
/// 田·二【夺田】：同田可以力夺——实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却。
/// </summary>
public sealed record WildsRules(
    int HerbSproutEveryTicks = 24,
    int MaxWildHerbs = 3,
    long WildHerbIntakePerTick = 2,
    /// <summary>一岁一采（2026-12-31 拍板）：野采（真采·tally）每人采一株后的冷却息数——
    /// 12 息＝一次宿营日＝一「年」，与田一年一熟/矿一年一采同拍。0＝关闭（测试用）。</summary>
    int WildGatherCooldownTicks = 12,
    long FirstBeastAtTick = 1,
    long FirstBeastQi = 3,
    int BeastArriveEveryTicks = 40,
    int MaxWildBeasts = 2,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    /// <summary>困兽阵困力时长（息）——受困兽滞留阵中待人猎之；困久自破（2026-12-28 拍板·阵④），破困兽遁走蕴灵归天。</summary>
    int TrapArrayHoldTicks = 24,
    long MortalBloodPower = 5,
    long ChiefHuntQiMin = 80,
    long ChiefHuntQiMax = 240,
    /// <summary>节律掷骰（随机性优先）：true＝野草破土/游兽来兽的节律按期望同律掷骰（每息 1/基律 概率）；
    /// false＝刻板等距（Tick % 基律）——单域规则测试用 false 锁定时序。</summary>
    bool JitterCadence = false,
    /// <summary>T2+ 妖兽蕴灵按段缩放（false=全段统一 WanderingBeastQi 范围·测试默认；
    /// true=T2+ 饱兽蕴灵＝掉落合计 800/1100/1400 缕·世界局 D 组开启——
    /// T2+ 兽材供应链由此打通：强兽皮厚肉多·材料丰厚，但战力也高需武装/护阵方能猎）。</summary>
    bool BeastTierQiScaling = false)
{
    public static WildsRules Standard => new();

    /// <summary>
    /// 温世（2026-12-23 拍板「调一下兽祸强度，让人能活久点」）：
    /// 兽祸三闸一起松——**来稀**（节律 40→120 息，三年一头）、**来弱**（蕴灵 20~40 缕，
    /// 凡体血气 5＋几缕野气即可拒之）、**咬得少**（冷却 30→90 息，饱食期拉长）。
    /// 威胁仍在（饿兽首波照旧、冲头鸟兽不减）——需求引擎不熄火，只是人口磨盘放慢：
    /// 人均寿 5 岁 → 目标 20 岁上下，攒得动中期的饭。
    /// </summary>
    public static WildsRules Mild => new()
    {
        BeastArriveEveryTicks = 120,     // 三年一头（原 40 息）
        WanderingBeastQiMin = 20,
        WanderingBeastQiMax = 40,        // 弱兽（原上限 120——20~120 的骰子一半是绝杀）
        BeastAttackCooldownTicks = 90,   // 饱食三个月（原 30 息）
    };
}

/// <summary>
/// 地点禀赋（2026-12-23 世界局「几个带禀赋的地点」）：
/// 每个地点自带自己的野草容量/生发、游兽压力、田亩肥力、矿脉丰度、人口承载力与聚落互保。
/// **一地一禀赋不是锁**——禀赋只是天地给的底子；人能做什么仍由规则与劳动决定。
/// 未注册任何地点时，世界走旧版单一「旷野」口径（WildsRules 全局参数）——向后兼容。
/// </summary>
public sealed record WildsSiteRules(
    string Name,
    string Endowment = "荒地",
    int MaxWildHerbs = 3,
    int HerbSproutEveryTicks = 24,
    long WildHerbIntakePerTick = 2,
    int MaxWildBeasts = 2,
    int BeastArriveEveryTicks = 40,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    long OpeningBeastQi = 0,
    int FarmYieldPercent = 100,
    int MineYieldPercent = 100,
    int MineDepletionPerHarvestPercent = 0,
    int MortalCapacity = 8,
    int SettlementAidPercent = 0,
    int BeastTidePerPop = 10,
    int BeastTideWaveSize = 3,
    int BeastTideCooldownTicks = 600)
{
    /// <summary>兽潮门槛（2026-12-26 拍板「人口达到多少，增加兽潮」）：每 <see cref="BeastTidePerPop"/> 人
    /// 触发一波兽潮（额外 <see cref="BeastTideWaveSize"/> 头强兽直扑聚居地——不占游荡上限·冲最弱）；
    /// 人口越多兽潮越频——修士必须靠修炼/防御（护山阵/灵符）/攻击（剑/炼体）螺旋上升。0＝无兽潮。</summary>
    public int BeastTideThreshold => BeastTidePerPop > 0 ? BeastTidePerPop : int.MaxValue;

    /// <summary>地点的一行禀赋摘要（报告用）。</summary>
    public string Describe() =>
        $"{Name}（{Endowment}：野草{MaxWildHerbs}株·{HerbSproutEveryTicks}息生·每株每息吸灵气{WildHerbIntakePerTick}"
        + $" · 游兽{MaxWildBeasts}头·每{BeastArriveEveryTicks}息来·含灵气{WanderingBeastQiMin}~{WanderingBeastQiMax}"
        + (OpeningBeastQi > 0 ? $" · 开野饿兽含灵气{OpeningBeastQi}" : "")
        + (FarmYieldPercent != 100 ? $" · 田肥{FarmYieldPercent}%" : "")
        + (MineYieldPercent != 100 ? $" · 矿丰{MineYieldPercent}%" : "")
        + (MineDepletionPerHarvestPercent > 0 ? $" · 矿脉每采衰{MineDepletionPerHarvestPercent}%" : "")
        + (SettlementAidPercent > 0 ? $" · 聚落互保{SettlementAidPercent}%" : "")
        + $" · 人口承载{MortalCapacity}）";
}

/// <summary>
/// 荒野载体（一株野草 / 一头游兽）——蕴灵容器，上限按三品总表。
/// 草慢吸灵（荒·一）；兽不吐纳，只是荒野里的蕴灵行走者（荒·二）。
/// 死则袋律：兽把储物袋舔走——袋挂兽身不计时（毙兽者连袋尽得）。
/// </summary>
public sealed class WildsCarrier
{
    private MicroAccumulator _intake;

    public bool IsHerb { get; }
    public int Grade { get; }

    /// <summary>所在地点（地点禀赋：野草/游兽各归其地；null＝旧版不分区旷野）。</summary>
    public string? Location { get; }

    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    /// <summary>袭击冷却（息）——兽专用，草恒 0。</summary>
    internal int AttackCooldown { get; set; }

    /// <summary>冲出头鸟的兽记着要冲的人（田·四——冲的是田账；目标亡则退回袭最弱）。</summary>
    internal CultivatorId? HuntTarget { get; set; }

    /// <summary>受困起始息（困兽阵·2026-12-28 拍板·阵④——-1＝未困；困久自破遁走蕴灵归天）。</summary>
    internal long TrappedSinceTick { get; set; } = -1;

    /// <summary>兽舔走的储物袋（死则袋律——挂兽身不计时；毙兽者连袋尽得）。</summary>
    internal DeathBag? CarriedBag { get; set; }

    /// <summary>游兽段位（1~4——兽段对齐 2026-12-26：段定物种与妖丹TN；0＝抽象游兽未挂段）。</summary>
    internal int SpeciesTier { get; }

    internal WildsCarrier(bool isHerb, int grade, string? location = null, int speciesTier = 0)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
        Location = location;
        SpeciesTier = speciesTier; // 游兽段（1~4——具名物种掷定时挂；0＝未挂，杀兽按旧蕴灵线走）
    }

    internal long AccumulateIntake(long microPerTick) => _intake.Accumulate(microPerTick);

    internal void Grow(Qi amount) => Stored += amount;

    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        return stored;
    }
}

/// <summary>
/// 涌·一诀名目录——**自内容包读（content/manuals.yaml，2026-12-25 二批并入）**：
/// 机制键（id）绑定涌现机制（谁疼谁悟/一技一悟——逻辑在代码），诀名与叙事是皮进包；
/// 换皮一处改（名字是皮）。四诀（九拍撤丹方诀、十拍撤吐纳诀——修行之门改引气丹）：
/// 聚灵阵/护山阵/炼器诀/鬼修诀。
/// </summary>
public static class EmergenceCatalog
{
    // 2026-12-25 十一拍「诀谱清空」＋十二拍「没有可传授的知识——一切技能都靠失败积累」：
    // 聚灵/护山阵归手艺（做好成品直接用·组装靠烧）、炼器诀撤（配方+剑就行——战力加成同撤）、
    // 鬼修改两步手艺（造幡 mastery 0＝免败＋用幡 3 败「积累过后才入」）。世上再无「诀」——
    // 涌·一目录空、传授/孤本/求购全线休眠（类保留：未来知识随拍板回册再接线）。
}

/// <summary>
/// 万魂幡 · 摄魂炼魂（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）：
///   • 万魂幡（法器·杆·2400 含灵气·四阶）是摄魂载体：幡主杀生（决斗胜出/猎杀妖兽/劫杀得手）时，
///     从亡者/妖兽的残灵中截取一魂；每魂自带 <see cref="CarrierQiPerSoul"/> 含灵气（自死者灵气划入，
///     不增一缕——只在「人/兽 → 幡」之间易主）；
///   • 幡由器坊合造（百工谱八方之一：妖丹×1＋火狐皮×2＋兽骨×4＋妖筋×4＋铁矿石×2＝2400 缕），
///     劫修自市上买入后装幡持用；幡之灵气计入持有恒等式（SoulBannerQi，人亡随 TakeAll 归天或归胜者）；
///   • 只有习得【鬼修诀】的幡主才能炼魂：<see cref="WildsWorld.RefineSoul"/> 化去一魂，残灵全额入体；
///   • 无幡不摄、未入鬼修不炼；幡主坐化/被噬/伏诛，幡中残灵与幡之灵气随 TakeAll 一并归天或归胜者，账仍平。
/// </summary>
public static class SoulRules
{
    /// <summary>一魂所携残灵（含灵气）：摄魂时自死者/妖兽灵气中划入幡中，炼魂时全额归幡主。</summary>
    public const long CarrierQiPerSoul = 50;

    /// <summary>万魂幡名（GoodCatalog 已登记：法器·杆·2400·四阶）。</summary>
    public const string BannerName = "万魂幡";

    /// <summary>用幡手艺（2026-12-25 十一拍·鬼修第二步）：摄魂失败次数门槛——入不了幡直到烧满此数
    /// （「先买万魂幡，一开始是入不了幡，然后积累过后才入」——造幡免败（mastery 0）是第一步、用幡此数是第二步）。</summary>
    public const int UseMasteryFails = 3;

    /// <summary>摄魂符名（灵符·2026-12-28 拍板防具/功能符批——身怀此符者残灵有守：
    /// 决斗败亡时符自焚护魂，残灵不得入幡；符灵做功归天）。</summary>
    public const string GuardTalismanName = "摄魂符";
}

/// <summary>
/// 社·附庸（2026-12-24 自主拍板「直接全部干完」）：
///   • 投靠自愿——同地修士可投一主：一人一主（主可多附庸）、链各连各（非传递）、不互投；
///   • 岁贡一成（义务·负向）——每年岁首附庸向主贡身家一成（<see cref="PoorTributeExemptStones"/>
///     灵晶以下免贡：穷附庸不掏）；点对点移灵晶，枚数账；
///   • 人祸互保（正向）——拦路劫结算时苦主一侧计入同地主/附庸 <see cref="GuardAidPercent"/> 成实力
///     （天灾兽袭走聚落互保，不叠不混；决斗/夺田是私约名分之争，附庸不插手——弱者翻盘的路不能堵）；
///   • 去留自由（请辞零残留）；主亡自散（附庸之约随主灭——名分随人灭）。
/// </summary>
public static class VassalRules
{
    /// <summary>岁贡比例（%——身家一成）。</summary>
    public const int TributePercent = 10;

    /// <summary>免贡线（灵晶）——身家不足此数不贡：穷附庸不掏。</summary>
    public const int PoorTributeExemptStones = 10;

    /// <summary>单附庸岁贡封顶（灵晶·2026-12-27 负向调节）：附庸是寒门不是矿——岁贡过万灵晶
    /// 就成了「供养产业主」的税，钱单向泵入田主（财富集中 75~90% 的主因）；
    /// 封顶 1000 灵晶/附庸·年＝保护费口径（人身庇护的对价），不是身家抽成。</summary>
    public const int TributeCapStones = 1000;

    /// <summary>人祸互保出力比例（%）——同地主/附庸各以三成实力入苦主一侧。</summary>
    public const int GuardAidPercent = 30;
}

/// <summary>
/// 社·三社义仓档（R3·2026-12-29 自世界局下沉——规则归领域，应用层只挑时机与名单）：
///   • 会费【流通律·2026-12-27 拍板「不想让任何一个节点聚集东西·让它流通起来」】——
///     富余成员纳「流水基线＋身家一成」**不设封顶**（旧 1000 帽曾让巨富年入数万只纳千·钱单向聚集），
///     但留底（<see cref="DueFloor"/>）不夺活命本钱；会费当年全额回流（悬赏→周济→补缺），不留隔年陈账；
///   • 悬赏先于周济（猎户拿命换的赏钱不能被人头周济挤没）：每毙一头 <see cref="BountyPerHead"/> 灵晶、
///     每人每年至多 <see cref="BountyHeadsPerYear"/> 头、出自会费——点对点无账外库；
///   • 周济以 <see cref="ReliefHand"/> 灵晶一手按支付力最贫次序轮济（极端兜底全额给最贫者）。
/// 灵晶枚数账点对点只移不增（与岁贡同律），不入灵气流水。
/// </summary>
public sealed record FactionRules(
    int DueFloor, int DueBase, int DueRatePercent, int BountyPerHead, int BountyHeadsPerYear, int ReliefHand)
{
    /// <summary>农社/百工行会：留底 3000、基线 100、身家一成。</summary>
    public static FactionRules Guild => new(3_000, 100, 10, 100, 3, 100);

    /// <summary>猎妖队（赏金行会）：留底 200、基线 20、一成——薄有积蓄即纳。</summary>
    public static FactionRules BountyGuild => new(200, 20, 10, 100, 3, 100);
}

