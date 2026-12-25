namespace QiCycle.Domain.Rules;

using QiCycle.Content;

/// <summary>
/// 典（标准设定）——**境界与灵根自内容包读（content/realms.yaml，2026-12-25 二批并入）**：
/// 境名/层表/需求/成数/延寿/功法倍率与灵根谱全是皮（换皮一处改）；名册（村/镇/市）
/// 仍是代码内叙事常量（换皮随拍板迁包）。名册是叙事落款（账本认编号、名册认人）。
/// </summary>
public static class Codex
{
    /// <summary>标准灵根谱（content/realms.yaml·spiritRoots——权重合计 100）。</summary>
    public static readonly SpiritRoot[] StandardRoots =
        ContentPack.Realms.SpiritRoots.Select(r => new SpiritRoot(r.Name, r.Mult, r.Weight)).ToArray();

    /// <summary>村中名册（DESIGN.md 7.1，重名按代次加注：李青山·2）。</summary>
    public static readonly string[] VillageNames =
    {
        "李青山", "王铁柱", "赵灵溪", "陈守拙", "周不器", "吴幼薇",
        "郑孤鹤", "孙采薇", "柳惊鸿", "石敢当", "孟小楼", "钱多福",
    };

    /// <summary>镇中名册（水陆码头气象——账本认编号，名册认人）。</summary>
    public static readonly string[] TownNames =
    {
        "沈万舟", "顾潮生", "裴九龄", "崔望津", "韩沉香", "苏半城",
        "白鹤年", "岳停云", "洛千帆", "温挽澜", "齐观澜", "聂听涛",
    };

    /// <summary>市中名册（郡治气象——金丹辈出之地）。</summary>
    public static readonly string[] CityNames =
    {
        "萧执玉", "楚天阔", "谢玄机", "姜太清", "严守中", "商无涯",
        "阮步虚", "燕归鸿", "祝长生", "桑晚照", "华衔山", "明尘子",
    };

    private static RealmCfg RealmOf(string id)
    {
        var r = ContentPack.Realm(id);
        return new RealmCfg(r.Name, r.LayerNames.ToArray(), r.Base, r.HarvestRate,
            r.BreakChance, r.BonusLifeYears, r.GongfaMult);
    }

    /// <summary>炼气期（content/realms.yaml·qi_refining——九层 · base 160 · 采速 10 · 成数 92%）。</summary>
    public static readonly RealmCfg QiRefining = RealmOf("qi_refining");

    /// <summary>筑基期（content/realms.yaml·foundation——三层 · base 1900 · 采速 20 · 成数 85% · 延寿 40 岁）。</summary>
    public static readonly RealmCfg Foundation = RealmOf("foundation");

    /// <summary>金丹期（content/realms.yaml·core——三层 · base 7600 · 采速 40 · 成数 75% · 延寿 60 岁）。</summary>
    public static readonly RealmCfg GoldenCore = RealmOf("core");

    /// <summary>全村天梯（DESIGN.md 2.9：村容炼气出筑基——金丹要更大的天地，见后续阶梯）。</summary>
    public static readonly RealmCfg[] VillageLadder = { QiRefining, Foundation };

    /// <summary>镇市天梯（DESIGN.md 〇/一.5：镇容筑基直上金丹；市即金丹之巅——至境无上级）。
    /// 与村梯同序（炼气=0、筑基=1、金丹=2），故跨区者的境位不需换算。</summary>
    public static readonly RealmCfg[] TownLadder = { QiRefining, Foundation, GoldenCore };
}
