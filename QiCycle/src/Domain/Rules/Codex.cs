namespace QiCycle.Domain.Rules;

/// <summary>
/// 典（标准设定）——与 DESIGN.md 3.3 灵根表、7.1 村民名册对齐的经典值。
/// 名册是叙事落款（账本认编号、名册认人），灵根是规则——都从规格来。
/// </summary>
public static class Codex
{
    /// <summary>标准灵根谱（DESIGN.md 3.3：权重合计 100）。</summary>
    public static readonly SpiritRoot[] StandardRoots =
    {
        new("伪根", 0.5, 30),
        new("凡品灵根", 1.0, 34),
        new("地品灵根", 1.5, 22),
        new("天品灵根", 2.2, 11),
        new("混沌灵根", 3.5, 3),
    };

    /// <summary>村中名册（DESIGN.md 7.1，重名按代次加注：李青山·2）。</summary>
    public static readonly string[] VillageNames =
    {
        "李青山", "王铁柱", "赵灵溪", "陈守拙", "周不器", "吴幼薇",
        "郑孤鹤", "孙采薇", "柳惊鸿", "石敢当", "孟小楼", "钱多福",
    };

    /// <summary>炼气期（DESIGN.md 3.1：九层 · base 160 · 采速 10 · 成数 92% · 寿元基线不延）。</summary>
    public static readonly RealmCfg QiRefining = new(
        "炼气", new[] { "一层", "二层", "三层", "四层", "五层", "六层", "七层", "八层", "九层" },
        BaseNeedStrands: 160, HarvestRateStrands: 10, BreakChance: 0.92, BonusLifeYears: 0, GongfaMult: 1.0);

    /// <summary>筑基期（三层 · base 1900 · 采速 20 · 成数 85% · 延寿 40 岁 · 聚灵诀 ×1.6）。</summary>
    public static readonly RealmCfg Foundation = new(
        "筑基", new[] { "初期", "中期", "后期" },
        BaseNeedStrands: 1900, HarvestRateStrands: 20, BreakChance: 0.85, BonusLifeYears: 40, GongfaMult: 1.6);

    /// <summary>金丹期（三层 · base 7600 · 采速 40 · 成数 75% · 延寿 60 岁 · 金丹九转功 ×2.4）。</summary>
    public static readonly RealmCfg GoldenCore = new(
        "金丹", new[] { "初期", "中期", "后期" },
        BaseNeedStrands: 7600, HarvestRateStrands: 40, BreakChance: 0.75, BonusLifeYears: 60, GongfaMult: 2.4);

    /// <summary>全村天梯（DESIGN.md 2.9：村容炼气出筑基——金丹要更大的天地，见后续阶梯）。</summary>
    public static readonly RealmCfg[] VillageLadder = { QiRefining, Foundation };
}
