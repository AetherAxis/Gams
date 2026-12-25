namespace QiCycle.Domain.Rules;

using QiCycle.Content;

/// <summary>
/// 典（标准设定）——**境界与灵根自内容包读（content/realms.yaml，2026-12-25 二批并入）**：
/// 境名/层表/需求/成数/延寿/功法倍率与灵根谱全是皮（换皮一处改）。
/// 2026-12-26 裁定：村/镇/市三名册随旧世界出清——荒野世界局人名出生时即席起（农/矿/猎/丹…）。
/// </summary>
public static class Codex
{
    /// <summary>标准灵根谱（content/realms.yaml·spiritRoots——权重合计 100）。</summary>
    public static readonly SpiritRoot[] StandardRoots =
        ContentPack.Realms.SpiritRoots.Select(r => new SpiritRoot(r.Name, r.Mult, r.Weight)).ToArray();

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

    /// <summary>世界局天梯（炼气=0、筑基=1、金丹=2——金丹圆满即人间至境）。</summary>
    public static readonly RealmCfg[] TownLadder = { QiRefining, Foundation, GoldenCore };
}
