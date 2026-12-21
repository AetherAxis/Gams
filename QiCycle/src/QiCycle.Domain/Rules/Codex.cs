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
}
