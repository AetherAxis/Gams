namespace QiCycle.Domain.Rules;

/// <summary>
/// 天下规则（阶梯六——区划隶属与人货上行的节律）。
///
/// 区划是人类规则（DESIGN.md 〇）：几张盘、怎么隶属，想怎么划就怎么划——账本只认
/// 「各区各自立账、灵气不出本区」，跨区唯人、货可携。本规则管三件人事的节律：
/// 封顶者束装上行（盘桓数息——地方困不住大道，人往高处走；上级人满再候）；
/// 上级坊市商队下乡收货（熟药与余石——只割熟药、只收余粮，给乡下留活路）；
/// 人口税（v15：受庇护的在册居民按人头缴税，逐级上行入坐镇者腰包——税只是一笔转移）。
/// </summary>
public sealed record WorldRules(
    double CaravanEvery,      // 商队下乡节律（息/趟期望）
    double CaravanJitter,     // 商队节律抖动（×[1−j, 1+j]）
    long CaravanPlantQiCap,   // 单趟收药上限（缕——只割熟药，田里留青）
    int CaravanStonesCap,     // 单趟收石上限（枚）
    int CaravanStoneFloor,    // 下级坊市库存留底（枚——不给乡下留空货架）
    double EmigrateAfter,     // 封顶盘桓（息——束装启程前的犹豫）
    double EmigrateJitter,    // 盘桓抖动（×[1−j, 1+j]）
    double EmigrateRetry,     // 上级人满再候（息——老家窝着老修士）
    PollTaxRules Poll)        // 人口税（v15：受庇护居民按人头缴税，上行入坐镇者）
{
    /// <summary>标准节律（v11 口径：商队 60 息/趟，盘桓 90 息，人满再候 60 息，
    /// 单趟至多 300 缕熟药或 2 枚余石、坊市留底 30 枚；v15 加人口税：60 息一期每头 10 缕）。</summary>
    public static WorldRules Standard => new(
        CaravanEvery: 60.0, CaravanJitter: 0.3,
        CaravanPlantQiCap: 300, CaravanStonesCap: 2, CaravanStoneFloor: 30,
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
    Rulebook Village,
    Rulebook Town,
    Rulebook City)
{
    /// <summary>阶梯六标准局：云都郡——村 10 万 · 镇 100 万 · 市 935 万（合计 1045 万）。
    /// 三区各自全套（灵田、坊市、战争、天梯；村独有妖兽林，市无矿）。
    /// withWanderer = false 即全程无游方修士的对照局。</summary>
    public static WorldRulebook Stage6(bool withWanderer = true, bool withGates = false,
        int villagePop = -1, int townPop = -1, int cityPop = -1)
    {
        var village = Rulebook.StageWars(regionName: "青禾村", totalStrands: 100_000, withWanderer: withWanderer);
        if (withGates) village = village.WithGates(villagePop);
        return new(
            "云都郡",
            WorldRules.Standard,
            village,
            withGates ? Rulebook.Town().WithGates(townPop) : Rulebook.Town(),
            withGates ? Rulebook.City().WithGates(cityPop) : Rulebook.City());
    }
}
