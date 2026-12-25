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
/// 修士规则（阶梯二·三——DESIGN.md 2.2 账户体系/3.1 境界表对齐）。
/// 阶梯二：Appetite 采集（无界）+ 空天梯（无境界无突破）。
/// 阶梯三：ByNeed 采集（按需割）+ 本地天梯（村＝炼气出筑基）——
/// 修为（invested）成为修士持有的锁仓形式，突破失败溃散四成归还钱包。
/// </summary>
public sealed record MortalRules(
    int PopCap,                // 人口上限（村 8）
    int PopFloor,              // 生态保底：不足此数必有新血觉醒（村庄不灭）
    double AwakenEvery,        // 觉醒节律（息/次期望）
    double AwakenChance,       // 觉醒机缘（常态掷骰）
    long MortalLifespanMin,    // 寿元下限（息，60 岁 × 12 息/年）
    long MortalLifespanMax,    // 寿元上限（息，82 岁）
    long HarvestBaseStrands,   // 采集基数（缕/息——空天梯时用；有天梯用境界采速×功法）
    long ShallowLeaveStrands,  // 浅采下手线（留青：每株至少留存，植株存续）
    bool GreedyHarvest,        // 贪婪采集（见株割到死——对照病根，非默认）
    IReadOnlyList<SpiritRoot> Roots,          // 灵根谱
    IReadOnlyList<string> AwakenerNames,      // 名册（叙事落款）
    HarvestPolicy HarvestPolicy,              // 采集策略（阶梯二 Appetite / 阶梯三 ByNeed）
    IReadOnlyList<RealmCfg> Realms,           // 本地天梯（空 = 无境界之局）
    double BreakChanceMult,    // NPC 突破成数系数（× 境界表）
    double BreakEvery,         // 突破尝试节律（息，期望）
    double BreakJitter,        // 突破尝试抖动（±息）
    IReadOnlyList<RealmGate>? Gates = null)   // 大境界之门（v16；空 = 无门之局，旧局随机流不动）
{
    /// <summary>门之启用（空表 = 无门）。</summary>
    public bool HasGates => Gates is { Count: > 0 };

    /// <summary>无人之局（阶梯一：无修士，纯载体循环）。</summary>
    public static MortalRules Disabled =>
        new(0, 0, 60.0, 0.5, 720, 984, 10, 100, false,
            Array.Empty<SpiritRoot>(), Array.Empty<string>(),
            HarvestPolicy.Appetite, Array.Empty<RealmCfg>(), 0.9, 18.0, 6.0);

    /// <summary>无境界之局（阶梯二：修士只采集与坐化，采集无界）。</summary>
    public static MortalRules Realmless(bool greedy) =>
        new(8, 3, 60.0, 0.5, 720, 984, 10, 100, greedy,
            Codex.StandardRoots, Codex.VillageNames,
            HarvestPolicy.Appetite, Array.Empty<RealmCfg>(), 0.9, 18.0, 6.0);
}

/// <summary>v16「门槛」装配：给一方天地装上大境界之门（并可调人口密度——
/// 守恒盘上人越多人均越薄，「修士足够多」与「筑基很难」是同一个旋钮）。</summary>
public static class RulebookGates
{
    /// <summary>装门（DESIGN 3.2 升格天地之法）。pop &gt; 0 = 目标人口密度：
    /// 同时上调人口上限与觉醒节律（人口平衡 = 寿元 ÷ 觉醒间隔——只抬上限不抬节律，
    /// 村里照样只有七八人：天花板不生人）。</summary>
    public static Rulebook WithGates(this Rulebook book, int pop = -1)
        => book with
        {
            Mortals = book.Mortals with
            {
                Gates = RealmGate.Standard,
                PopCap = pop < 0 ? book.Mortals.PopCap : pop,
                AwakenEvery = pop < 0
                    ? book.Mortals.AwakenEvery
                    : Math.Max(1.5, 850.0 * book.Mortals.AwakenChance / pop),
            },
        };
}

/// <summary>
/// 规则册——一方天地的参数（不可变，按阶梯分页）。
/// 数值与 DESIGN.md 五·数值总表对齐（灵植 12 株·12 缕/息·上限 3000；村盘 10 万缕；
/// 村民 8 人·保底 3·炼气采速 10·寿元 60–82 岁·灵根谱 3.3；境界表 3.1；
/// 妖兽 2 头·90 息·10 缕/息·上限 3000；灵石封灵 100·凝速 20 息·矿容 40·天然 5 枚）。
/// <b>灵药寿限</b>为阶梯一新增规则（DESIGN.md 原设定灵植不死）。
/// 后续阶梯在此册上逐级加页，不改前面的页。
/// </summary>
public sealed record Rulebook(
    string RegionName,
    long TotalStrands,       // 立账之盘（永不变）
    FloraRules Flora,
    BeastRules Beasts,       // 妖兽林（阶梯四；禁用 = 无此环）
    StoneRules Stones,       // 灵石矿（阶梯四；禁用 = 无此环）
    WandererRules Wanderer,  // 游方修士·玩家代理（阶梯四；禁用 = 无人开环）
    MarketRules Market,      // 坊市（阶梯五；禁用 = 无市可赶）
    WarRules War,            // 战争（阶梯五·五；禁用 = 无战争之局——随机流不动）
    MortalRules Mortals,
    double GrowthFloor,      // 浓度负反馈：长势下限
    double GrowthSpan)       // 长势跨度（满盘时 = floor + span）
{
    /// <summary>纯消费者层级（v18 灵物经济，2026-12-22 拍板）：无灵田、无妖兽、无矿——
    /// 本地不产一缕、不凝一石，修士唯吃商路与保护费运上来的灵物（生产者只在村里；
    /// 镇与市是九村聚集之地，高级消费者）。修士的「田」是坊市粮仓（强版：不吃钱包）。</summary>
    public bool PureConsumerTier => Flora.HerbSlots == 0 && Beasts.BeastSlots == 0 && Stones.MineCap == 0;

    /// <summary>阶梯五标准局：青禾村（村盘 10 万缕）——坊市入局（演化开张 · 商队运石 ·
    /// 平价收药 · 粮仓存药回流），万物与游方修士同阶梯四。greedyHarvest = true 即 v9 病根对照。
    /// withWanderer = false 即无人开环局（妖兽与矿冻结为死期存款——A/B 对照面）。</summary>
    public static Rulebook Stage5(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false, bool withWanderer = true)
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
            new BeastRules(
                BeastSlots: 2,
                BeastSpawnEvery: 90.0,
                BeastSpawnJitter: 0.5,
                BeastIntakeStrands: 10,
                BeastStorageCap: 3_000),
            new StoneRules(
                SealedQi: 100,
                MineCap: 40,
                MineSeed: 5,
                MineInterval: 20.0,
                MineJitter: 0.5,
                CirculatingSoftTarget: 600,
                DigBatch: 5,
                DigCooldown: 30.0),
            new WandererRules(
                Present: withWanderer,
                LifespansInTicks: new[] { 960L, 2400L, 6000L }, // 80/200/500 岁（DESIGN.md 3.1 玩家列；2026-12-25 金丹 300→500）
                HuntEvery: 150.0,
                HuntJitter: 0.4),
            new MarketRules(
                OpenThreshold: 2,        // 村中另有 2 名修士，集市自然成形
                HaulEvery: 30.0,         // 商队约 30 息一枚
                HaulJitter: 0.3,
                StockSoftLine: 300,      // 库存软线：低于才来抢运
                ReliefCapStrands: 200,   // 存药回流单次至多 200 缕
                TradeEvery: 50.0,        // 游方修士约 50 息赶一趟集
                TradeJitter: 0.3,
                SellBatchMax: 5),        // 一趟至多整株售予 5 株
            WarRules.Disabled,
            new MortalRules(
                PopCap: 8,
                PopFloor: 3,
                AwakenEvery: 60.0,
                AwakenChance: 0.5,
                MortalLifespanMin: 720,   // 60 岁 × 12 息/年
                MortalLifespanMax: 984,   // 82 岁
                HarvestBaseStrands: 10,
                ShallowLeaveStrands: 100, // 下手线：留青
                GreedyHarvest: greedyHarvest,
                Roots: Codex.StandardRoots,
                AwakenerNames: Codex.VillageNames,
                HarvestPolicy: Rules.HarvestPolicy.ByNeed,
                Realms: Codex.VillageLadder, // 村容炼气出筑基（金丹要更大的天地）
                BreakChanceMult: 0.9,
                BreakEvery: 18.0,           // 12–24 息一掷（EconLab 口径）
                BreakJitter: 6.0),
            GrowthFloor: 0.2,
            GrowthSpan: 1.3);

    /// <summary>阶梯五·五标准局：战争入局（兽潮泄洪 + 内战汰弱——阵亡全额尸解归还钱包，
    /// 循环的强制回流泵），万物、游方修士与坊市同阶梯五。兽潮压力阈值 2400 饱和兽·息
    /// （单兽冻 200 年则潮起、双兽减半）；内战饥馑阈值 2400 人·息（荒田之下饥饿淤满则内斗）。</summary>
    public static Rulebook StageWars(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false, bool withWanderer = true)
        => Stage5(regionName, totalStrands, greedyHarvest, withWanderer) with
        {
            War = new WarRules(TidePressureTicks: 2_400, FaminePressureTicks: 2_400),
        };

    /// <summary>镇标准局（阶梯六·v18 灵物经济）：临江镇 100 万缕——镇容炼气直上金丹。
    /// 撤产（2026-12-22 拍板）：镇无灵田、无妖兽、无矿——镇是九村聚集之地，本地不产一缕
    /// （妖兽亦栖乡野）；钱粮皆自乡脚运上来（保护费＋商路）。坊市照开、战争照在
    ///（饥馑内战：粮尽则汰弱——消费者层级的死亡出口）。游方修士不在此生——
    /// World 会让村中封顶者与游方者徙入。</summary>
    public static Rulebook Town(string regionName = "临江镇", long totalStrands = 1_000_000)
        => StageWars(regionName, totalStrands, withWanderer: false) with
        {
            Beasts = BeastRules.Disabled,
            Stones = StoneRules.Disabled,                          // v18 撤产：镇无矿
            Flora = Stage5().Flora with { HerbSlots = 0 },        // v18 撤产：镇无灵田（田在村里）
            Mortals = Stage5().Mortals with
            {
                Realms = Codex.TownLadder,    // 镇容筑基直上金丹
                AwakenerNames = Codex.TownNames,
            },
        };

    /// <summary>市标准局（阶梯六·v18 灵物经济）：云都 935 万缕——市即金丹之巅（至境无上级：
    /// 封顶者徙入，坐化即归还本市钱包）。撤产：市无灵田、无妖兽、无矿——市是九镇聚集之地，
    /// 纯消费者；修士如云（20 人），全吃镇上缴来的保护费与商路灵材。</summary>
    public static Rulebook City(string regionName = "云都", long totalStrands = 9_350_000)
        => StageWars(regionName, totalStrands, withWanderer: false) with
        {
            Beasts = BeastRules.Disabled,
            Stones = StoneRules.Disabled,     // 市无矿：灵石自下而上，全靠商路与保护费
            Flora = Stage5().Flora with { HerbSlots = 0 },        // v18 撤产：市无灵田（田在村里）
            Mortals = Stage5().Mortals with
            {
                PopCap = 20,                  // 修士如云
                Realms = Codex.TownLadder,    // 市即金丹之巅
                AwakenerNames = Codex.CityNames,
            },
        };

    /// <summary>阶梯四标准局：万物与游方修士入局，无坊市（无市可赶——阶梯五的对照面）。</summary>
    public static Rulebook Stage4(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false, bool withWanderer = true)
        => Stage5(regionName, totalStrands, greedyHarvest, withWanderer) with
        {
            Market = MarketRules.Disabled,
            War = WarRules.Disabled, // 无战争之局（随机流不动——阶梯一~五的页不改）
        };
    /// <summary>阶梯三标准局：天梯到筑基、按需采集（无妖兽无矿——纯灵田经济）。</summary>
    public static Rulebook Stage3(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false)
        => Stage4(regionName, totalStrands, greedyHarvest, withWanderer: false) with
        {
            Beasts = BeastRules.Disabled,
            Stones = StoneRules.Disabled,
            Wanderer = WandererRules.Disabled,
        };

    /// <summary>阶梯二标准局：无境界之局（修士无界采集——阶梯三的对照面）。</summary>
    public static Rulebook Stage2(string regionName = "青禾村", long totalStrands = 100_000,
        bool greedyHarvest = false)
        => Stage3(regionName, totalStrands, greedyHarvest) with
        {
            Mortals = MortalRules.Realmless(greedyHarvest)
        };

    /// <summary>阶梯一标准局：无人之局（修士规则彻底禁用——纯载体循环）。</summary>
    public static Rulebook Stage1(string regionName = "青禾村", long totalStrands = 100_000)
        => Stage3(regionName, totalStrands) with { Mortals = MortalRules.Disabled };
}
