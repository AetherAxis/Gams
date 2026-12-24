namespace QiCycle.Domain.Wilds;

/// <summary>货品两大部类：原始材料（种/采/挖/猎出来的）与加工成品（炼/画/铸/组装出来的）。</summary>
public enum GoodKind
{
    Raw,
    Processed,
}

/// <summary>
/// 货品品种单位：每个品种有**自己的单位**，并标明一个单位含多少灵气、品阶、部类与族。
/// 交易只按品种单位谈量（几束/几份/几块/几瓶/几条/几粒/几张/几杆/几面/几座/几柄/几支），不再用灵气当货品数量单位。
/// </summary>
public sealed record GoodUnit(
    string Crop, string Unit, long QiPerUnit, int Grade = 0,
    GoodKind Kind = GoodKind.Raw, string Family = "兽材")
{
    /// <summary>按域内平价（一枚灵石含灵气 1）折：一单位值多少灵石（单位含灵气即灵石数）。</summary>
    public double ParityStonesPerUnit => QiPerUnit;

    public override string ToString() => $"{Crop}（{Family}·{Grade}阶·1{Unit}含灵气{QiPerUnit}）";
}

/// <summary>
/// 世界局货品单位表——**2026-12-24 拍板「QiCycle 只含 wiki（1~3 章）之物品」：目录裁至 wiki 镜像 20 味**
/// （wiki 目录＝唯一正典；实验室从此随拍板入册同步，不再持全量；未来添加先拍板入册再进局）。
/// 附 A·野草（青芜）按「杂货」入市（冷启动活路之市籍——生态章之物，非目录味）。
///   • 原料部类（Raw · 12 味）：
///       - 谷米/鱼鲜（灵田与鱼泽所出·人工）：灵米 束 100（灵稻秋收之实）/灵鱼肉 份 100（家养灵鱼分解之肉）；
///       - 兽材（妖兽自动分解·野生 5 味）：妖兽血 瓶 100/妖筋 条 180/火狐皮 张 240/蛟龙皮 张 480/妖丹 枚 600（概率位）；
///         兽骨 根 120（人工——家养灵鱼分解之骨：鱼骨＝兽骨，分解表无骨）；
///       - 矿石（矿脉副产·人工）：铁矿石 块 60/灵铁矿 块 120/赤铜矿 块 180/玄银矿 块 300。
///   • 成品部类（Processed · 8 味）：
///       - 丹药（按粒）：辟谷丹 200——灵米＋灵鱼肉合炼的口粮丹（凡品不按药味数计阶）；
///       - 符笔（按支·180·一阶）：妖筋一条成笔（净方），耐 24 画磨废归天；
///       - 仙剑（按柄）：青锋剑 600（铁矿石×10 守恒）；
///       - 灵符（按张·850·一阶）：火球符——绘符引灵（天地直取），纸身不入账；
///       - 阵法（阵旗 杆 360/阵盘 面 660/护山阵 座 1380/聚灵阵 座 1020）——
///         阵材照炼器守恒口径合炼、布阵者组装（护山阵＝阵旗×2＋阵盘×1；聚灵阵＝阵旗×1＋阵盘×1，
///         另嵌灵石为眼——灵石是钱不入目录）。
/// 已裁撤（原全量 42 味中不在 wiki 目录者，未来随拍板回册）：六味灵药（碧穗参等）、四阶丹
/// （凝元/固元/筑基/九转——凝元丹方已悟、无料可炼）、星陨铁、符材四味（符纸/灵竹/朱砂/灵墨）、
/// 通名妖兽皮、聚灵/护身/破煞/天雷四符、流光/太虚/诛仙三剑、七法器（含万魂幡——鬼修线随幡撤出世界局）。
/// 所有买卖、挂单、寄售、合炼取料都先折成单位，再按单位含灵气入灵气账；原料与成品同用一套单位交易口径。
/// </summary>
public static class GoodCatalog
{
    // ── 原料·谷米（灵田第一作物灵稻之实——秋收入仓即灵米）──
    public static readonly GoodUnit Rice = new("灵米", "束", 100, 0, GoodKind.Raw, "谷米");

    // ── 原料·鱼鲜（兽栏侧鱼泽·家养灵鱼分解之肉——鱼骨＝兽骨不另立味；野鱼不分解）──
    public static readonly GoodUnit FishMeat = new("灵鱼肉", "份", 100, 0, GoodKind.Raw, "鱼鲜");

    // ── 原料·兽材（妖兽自动分解——血/筋/狐皮/蛟皮/妖丹为野生五味；兽骨为鱼泽人工味）──
    public static readonly GoodUnit BeastBlood = new("妖兽血", "瓶", 100, 1, GoodKind.Raw, "兽材");
    public static readonly GoodUnit BeastSinew = new("妖筋", "条", 180, 2, GoodKind.Raw, "兽材");
    public static readonly GoodUnit FoxHide = new("火狐皮", "张", 240, 3, GoodKind.Raw, "兽材");
    public static readonly GoodUnit FloodDragonHide = new("蛟龙皮", "张", 480, 4, GoodKind.Raw, "兽材");
    public static readonly GoodUnit DemonCore = new("妖丹", "枚", 600, 5, GoodKind.Raw, "兽材");
    public static readonly GoodUnit BeastBone = new("兽骨", "根", 120, 1, GoodKind.Raw, "兽材");

    // ── 原料·矿石（挖矿所得，炼器/铸剑/制阵之料；灵石另作货币不入货品表；星陨铁待仙剑高阶线放出）──
    public static readonly GoodUnit IronOre = new("铁矿石", "块", 60, 0, GoodKind.Raw, "矿石");
    public static readonly GoodUnit SpiritIronOre = new("灵铁矿", "块", 120, 1, GoodKind.Raw, "矿石");
    public static readonly GoodUnit RedCopperOre = new("赤铜矿", "块", 180, 2, GoodKind.Raw, "矿石");
    public static readonly GoodUnit MysticSilverOre = new("玄银矿", "块", 300, 3, GoodKind.Raw, "矿石");

    // ── 野草（青芜）市籍：冷启动活路整株易主折卖——生态章之物，杂货桶不入目录味 ──
    public static readonly GoodUnit Misc = new(ChiefMarket.MiscCrop, "份", 100, 0, GoodKind.Raw, "杂货");

    // ── 成品·丹药（按粒——口粮丹：生食半损、丹食全额）──
    public static readonly GoodUnit RationPill = new("辟谷丹", "粒", 200, 0, GoodKind.Processed, "丹药");

    // ── 成品·符笔（按支·180·一阶，百工方造的绘符之器：净方妖筋一条，耐 24 画，磨废灵气归天）──
    public static readonly GoodUnit SpiritBrush = new("符笔", "支", 180, 1, GoodKind.Processed, "符笔");

    // ── 成品·仙剑（按柄，铸出来的——仙剑首品·攻击之器）──
    public static readonly GoodUnit QingFengSword = new("青锋剑", "柄", 600, 1, GoodKind.Processed, "仙剑");

    // ── 成品·灵符（按张，画出来的）——储能消耗品，不是被吸收的：
    //    符含灵气＝引灵（天地钱包直取——纸身不含灵气、不入账），用符做功归天、符身报废（见 TalismanRules）──
    public static readonly GoodUnit FireBallTalisman = new("火球符", "张", 850, 1, GoodKind.Processed, "灵符");

    // ── 成品·阵法（阵旗/阵盘为布阵之料，护山阵/聚灵阵为组装之阵——工艺在器坊、归属在布阵）──
    public static readonly GoodUnit FormationFlag = new("阵旗", "杆", 360, 1, GoodKind.Processed, "阵法");
    public static readonly GoodUnit FormationPlate = new("阵盘", "面", 660, 1, GoodKind.Processed, "阵法");
    public static readonly GoodUnit MountainGuardArray = new("护山阵", "座", 1380, 1, GoodKind.Processed, "阵法");
    public static readonly GoodUnit SpiritGatherArray = new("聚灵阵", "座", 1020, 1, GoodKind.Processed, "阵法");

    /// <summary>野生分解兽材（妖兽自动分解五味——猎获轮出）。</summary>
    public static readonly IReadOnlyList<GoodUnit> BeastMaterials = new[]
    {
        BeastBlood, BeastSinew, FoxHide, FloodDragonHide, DemonCore,
    };

    /// <summary>鱼泽所出（兽栏侧鱼泽·家养灵鱼分解——灵鱼肉与鱼骨＝兽骨，人工两味）。</summary>
    public static readonly IReadOnlyList<GoodUnit> FishPondGoods = new[]
    {
        FishMeat, BeastBone,
    };

    /// <summary>矿石（挖矿副产，炼器/铸剑/制阵之料）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Ores = new[]
    {
        IronOre, SpiritIronOre, RedCopperOre, MysticSilverOre,
    };

    /// <summary>丹药成品（按粒）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Pills = new[]
    {
        RationPill,
    };

    /// <summary>灵符成品（按张——储能消耗品）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Talismans = new[]
    {
        FireBallTalisman,
    };

    /// <summary>仙剑成品（按柄）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Swords = new[]
    {
        QingFengSword,
    };

    /// <summary>阵法成品（阵材＋组装之阵——布阵章陈列）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Formations = new[]
    {
        FormationFlag, FormationPlate, MountainGuardArray, SpiritGatherArray,
    };

    /// <summary>生食/市仓原料（灵米＋灵鱼肉＋杂货〔野草〕）——仓与生食只看这一部，不把矿石、兽材、成品当生粮吃。</summary>
    public static readonly IReadOnlyList<GoodUnit> Edible = new[]
    {
        Rice, FishMeat, Misc,
    };

    /// <summary>原料部类（谷米＋鱼鲜＋兽材〔野5＋骨〕＋矿石＋杂货）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Raw = new[]
    {
        Rice, FishMeat, BeastBlood, BeastSinew, FoxHide, FloodDragonHide, DemonCore, BeastBone,
        IronOre, SpiritIronOre, RedCopperOre, MysticSilverOre, Misc,
    };

    /// <summary>成品部类（丹药＋符笔＋仙剑＋灵符＋阵法）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Processed = Pills.Concat(new[] { SpiritBrush })
        .Concat(Swords).Concat(Talismans).Concat(Formations).ToArray();

    /// <summary>全部品种（原料＋成品）——遍历单位表、按品种分簿用。</summary>
    public static readonly IReadOnlyList<GoodUnit> All = Raw.Concat(Processed).ToArray();

    private static readonly Dictionary<string, GoodUnit> ByCrop = All.ToDictionary(u => u.Crop);

    /// <summary>按品种取单位；未登记品种按「份、每份含灵气 100、原料杂项」兜底（兼容测试品种）。</summary>
    public static GoodUnit Of(string crop)
        => ByCrop.TryGetValue(crop, out var spec) ? spec : new GoodUnit(crop, "份", 100, 0, GoodKind.Raw, "杂项");

    /// <summary>若干单位折合含灵气（内部记账口径）。</summary>
    public static long QiFor(string crop, long units)
        => checked(units * Of(crop).QiPerUnit);

    /// <summary>含灵气折合单位（仅整单位交易；余数留在卖家/仓里不参与成交）。</summary>
    public static long UnitsIn(string crop, long qi)
        => qi / Of(crop).QiPerUnit;

    /// <summary>单位含灵气折域内平价灵石（1 石＝1 灵气）。</summary>
    public static double ParityStonesPerUnit(string crop)
        => Of(crop).ParityStonesPerUnit;
}
