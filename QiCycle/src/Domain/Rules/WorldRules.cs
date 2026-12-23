namespace QiCycle.Domain.Rules;

/// <summary>
/// 天下规则（阶梯六——区划隶属与人货上行的节律）。
///
/// 区划是人类规则（DESIGN.md 〇）：几张盘、怎么隶属，想怎么划就怎么划——账本只认
/// 「各区各自立账、灵气不出本区」，跨区唯人、货可携。本规则管三件人事的节律：
/// 封顶者束装上行（盘桓数息——地方困不住大道，人往高处走；上级人满再候）；
/// 上级坊市商队下乡<b>收购</b>（v18 有对价：平价买药、灵石付账——货上行、钱下行；
/// 纯消费者层级卖的是粮仓余粮，口粮留软线之下）；
/// 保护费（v18 实物化：受庇护的居民按人头缴灵物——药、兽、灵石，逐级上行入上级坊市）。
/// </summary>
public sealed record WorldRules(
    double CaravanEvery,      // 商队下乡节律（息/趟期望）
    double CaravanJitter,     // 商队节律抖动（×[1−j, 1+j]）
    long CaravanPlantQiCap,   // 单趟收药上限（缕——只割熟药，田里留青；按买方预算折减）
    double EmigrateAfter,     // 封顶盘桓（息——束装启程前的犹豫）
    double EmigrateJitter,    // 盘桓抖动（×[1−j, 1+j]）
    double EmigrateRetry,     // 上级人满再候（息——老家窝着老修士）
    PollTaxRules Poll)        // 保护费（v18 实物化：受庇护居民按人头缴灵物，上行入上级坊市）
{
    /// <summary>标准节律（v18：商队 12 息一趟（一年一集——市集节律），盘桓 90 息，
    /// 人满再候 60 息，单趟至多 1,200 缕熟药（12 枚平价货款）——按买方库存折预算；
    /// 保护费 60 息一期，每头 90 缕实物＋每区 6 枚灵石。商路与税粮两道合计
    /// ≈20 缕/息/村（产能两成——顶级捕食者的可持续取食率）。</summary>
    public static WorldRules Standard => new(
        CaravanEvery: 12.0, CaravanJitter: 0.3,
        CaravanPlantQiCap: 1_200,
        EmigrateAfter: 90.0, EmigrateJitter: 0.3, EmigrateRetry: 60.0,
        Poll: PollTaxRules.Standard);
}

/// <summary>
/// 天下规则册（阶梯六聚合根的参数）——三级区划的当前呈现：
/// 青禾村隶属临江镇隶属云都（各为其层级之代表，余者同构省略、不入此账）。
/// 换划分改此册，区账一行不动。
/// 全图恒等式：立账三盘 == 三区（钱包 + 万物 + 修士）——跨区各记两笔，互抵，恒等式不动分毫。
/// </summary>
public sealed record WorldRulebook(
    string WorldName,
    WorldRules Hierarchy,
    IReadOnlyList<Rulebook> Villages,   // 村（第一个是青禾村——游方故乡、代表口径）
    IReadOnlyList<Rulebook> Towns,      // 镇（第一个是临江镇）
    Rulebook City)
{
    /// <summary>代表村（青禾村）。</summary>
    public Rulebook Village => Villages[0];

    /// <summary>代表镇（临江镇）。</summary>
    public Rulebook Town => Towns[0];

    /// <summary>阶梯六标准局：1 村 · 1 镇 · 1 市（各为其层级之代表；三盘合计 1045 万，一郡一账）。
    /// withWanderer = false 即无游方对照局。</summary>
    public static WorldRulebook Stage6(bool withWanderer = true, bool withGates = false,
        int villagePop = -1, int townPop = -1, int cityPop = -1)
        => Stage6Full(1, 1, withWanderer, withGates, villagePop, townPop, cityPop);

    /// <summary>
    /// 全量世界局（v17 一郡一账后多村多镇=配置）：villages 个村 · towns 个镇 · 1 个市
    /// （村嵌套于镇、镇嵌套于市——皆地盘，不分账）。村名从村名谱循环取用（重名加代次）。
    /// 默认 30 村 · 3 镇 · 1 市＝现实口径（2026-12-22 拍板，同日修订：市辖 3 镇、
    /// 镇辖 10 村——每镇恰下辖 10 个村；早间口径 81 村 · 9 镇仍可显式配置）；
    /// 人口金字塔换算口径（99 村 · 8 镇，每镇 12–13 村）亦可显式配置。
    /// 总盘随规模走：30×10万＋3×100万＋935万＝1535 万（代表局 1+1+1 为 1045 万）。
    /// </summary>
    public static WorldRulebook Stage6Full(int villages = 30, int towns = 3, bool withWanderer = true,
        bool withGates = false, int villagePop = -1, int townPop = -1, int cityPop = -1)
    {
        var villageRules = new Rulebook[villages];
        for (var i = 0; i < villages; i++)
        {
            var v = Rulebook.StageWars(
                regionName: i == 0 ? "青禾村" : VillageName(i),
                totalStrands: 100_000,
                withWanderer: withWanderer && i == 0); // 游方只在代表村
            if (withGates) v = v.WithGates(villagePop);
            villageRules[i] = v;
        }
        var townRules = new Rulebook[towns];
        for (var j = 0; j < towns; j++)
        {
            var t = Rulebook.Town(regionName: j == 0 ? "临江镇" : $"临江镇·{j + 1}");
            if (withGates) t = t.WithGates(townPop);
            townRules[j] = t;
        }
        var city = Rulebook.City();
        if (withGates) city = city.WithGates(cityPop);
        return new("云都郡", WorldRules.Standard, villageRules, townRules, city);
    }

    private static readonly string[] VillageNamePool =
    {
        "柳溪村", "石桥村", "杏花村", "白鹭村", "红枫村", "清泉村", "黑山村", "黄泥村", "紫竹村", "落霞村",
    };

    private static string VillageName(int index) // index ≥ 1：谱内直取，谱尽加代次
    {
        var base0 = index - 1;
        var name = VillageNamePool[base0 % VillageNamePool.Length];
        var gen = base0 / VillageNamePool.Length;
        return gen == 0 ? name : $"{name}·{gen + 1}";
    }
}
