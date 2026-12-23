namespace QiCycle.Domain.Rules;

/// <summary>
/// 保护费规则（v18 实物化·2026-12-22 拍板；v15 人口税的演进）：
/// 村社因众人聚拢而挡住妖兽（数人成村：人数过线或合力压过最强妖兽），
/// 受庇护的在册居民便按人头缴实物——<b>不缴灵气</b>，缴的是灵物：
/// 田头熟药（浅采留青）、荒年交兽（最肥整头）、以及每期一笔灵石（村里的「钱」）。
/// 镇与市是纯消费者：自坊市粮仓缴税粮、自坊市库存缴税石——市吃镇、镇吃村，皆以货之名。
/// 保护费只是一笔转移：不添一缕灵气、不铸一枚灵石；无人坐镇（权力真空）则无人来收，税断。
/// </summary>
public sealed record PollTaxRules(
    bool Enabled,
    long PerHeadStrands,          // 每头每期实物配额（缕——先药后兽；消费者层级自粮仓缴）
    int EveryTicks,               // 纳期（息/期）
    int ProtectedCultivatorCount, // 受庇护门槛：在册修士达此数（或合力压过妖兽）即妖兽退避
    int FlatStonesPerPeriod = 0)  // 每期每区加征灵石（枚——自坊市库存、不足按实缴；村里的钱上行）
{
    /// <summary>标准税则：每 60 息（5 年）一期，每名受庇护在册居民折 90 缕实物
    ///（年折 18 缕/人——田头两成收成；九村合计 ≈90 缕/息，恰是一镇的饱食流量），
    /// 另每村每期缴 6 枚灵石（市面流通的抽头——商路的采购金由此上行）；
    /// 人数门槛 3 与 SettlementRules.Standard.SafeCultivatorCount 同源。</summary>
    public static PollTaxRules Standard => new(true, 90, 60, 3, 6);

    /// <summary>无税之局（对照/关闭开关）。</summary>
    public static PollTaxRules Disabled => new(false, 0, 1, 3, 0);
}

/// <summary>
/// 保护费的纯规则：
///   • 受庇护判定（数人/合力压兽）——安全本身不产不耗一缕灵气，只决定税基是否存在。
///   征收的实物组成（药→兽→石）要动田、动林、动库存，属聚合根之事，见 Region.PayLevyInKind。
/// </summary>
public static class PollTax
{
    /// <summary>受庇护：无妖兽之林则天然安全；否则在册人数过线，或合力（灵气＋修为）压过最强妖兽。</summary>
    public static bool IsSheltered(
        bool hasBeasts,
        int residentCount,
        long groupPowerStrands,
        long strongestBeastStrands,
        int protectedCultivatorCount)
        => !hasBeasts
           || residentCount >= protectedCultivatorCount
           || groupPowerStrands >= strongestBeastStrands;
}
