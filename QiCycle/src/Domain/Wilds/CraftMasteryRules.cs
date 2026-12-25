namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Mortals;

/// <summary>
/// 四艺规模效应（2026-12-26 拍板）：
///   • 丹 / 器 / 符 / 阵四门各记各的——炼丹只熟练炼丹、炼器只熟练炼器、制符只熟练制符、阵法只熟练阵法；
///   • 同一门里每掌握一种，下一方所需失败次数减 1（floor 0）——「掌握的种类越多，下一件就更容易悟出来」；
///   • 掌握＝该方已成功炼成过（或累计失败达到实际所需），0 败方（万魂幡造幡）须真炼成过一次才算掌握；
///   • 门类按方属划分：丹＝丹房诸方；符＝灵符；阵＝护山阵/聚灵阵（阵法师合阵）；
///     器＝其余器坊合炼方（符笔/青锋剑/阵旗/阵盘/万魂幡——阵旗阵盘工艺在器坊）。
/// </summary>
public static class CraftMasteryRules
{
    public const string PillCategory = "丹";
    public const string ArtifactCategory = "器";
    public const string TalismanCategory = "符";
    public const string ArrayCategory = "阵";

    private static readonly Lazy<Dictionary<string, string>> CategoryByProduct = new(() =>
    {
        var map = new Dictionary<string, string>();
        foreach (var p in ContentPack.Recipes.Pills) map[p.Product] = PillCategory;
        foreach (var r in CraftCatalog.All)
            map[r.Product] = CraftCatalog.IsTalisman(r.Product) ? TalismanCategory
                : ArrayRules.IsArray(r.Product) ? ArrayCategory
                : ArtifactCategory;
        return map;
    });

    private static readonly Lazy<Dictionary<string, string[]>> ProductsByCategory = new(() =>
        CategoryByProduct.Value
            .GroupBy(kv => kv.Value)
            .ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToArray()));

    /// <summary>方属门类（未知方按器门兜底——调用方均先过方谱校验）。</summary>
    public static string CategoryOf(string product)
        => CategoryByProduct.Value.TryGetValue(product, out var category) ? category : ArtifactCategory;

    /// <summary>某门类下全部方名。</summary>
    public static IReadOnlyList<string> ProductsIn(string category)
        => ProductsByCategory.Value.TryGetValue(category, out var products) ? products : Array.Empty<string>();

    /// <summary>某人在某门类中已掌握的种类数（0 败方须成功炼成过才算）。</summary>
    public static int MasteredKindCount(Cultivator? crafter, string category)
        => crafter is null ? 0 : MasteredInCategory(crafter, category).Count;

    /// <summary>
    /// 某方对本人的实际所需失败数＝方之 mastery − 同门已掌握的其他种类数（floor 0）。
    /// 已成功炼成过的方直接视作已掌握（其后续炼制必成——失败数按实际所需判定）。
    /// </summary>
    public static int RequiredFailsFor(Cultivator? crafter, string product)
    {
        var baseMastery = ContentPack.MasteryOf(product);
        if (crafter is null) return Math.Max(0, baseMastery);
        if (baseMastery <= 0) return 0;
        var category = CategoryOf(product);
        var mastered = MasteredInCategory(crafter, category);
        mastered.Remove(product); // 折扣只看同门其他已掌握种类
        return Math.Max(0, baseMastery - mastered.Count);
    }

    /// <summary>
    /// 本人已掌握的同门方集合：成功炼成过者直接入册；凡试过且累计失败达到
    /// （原 mastery − 已掌握其他种类数）者亦入册——已掌握越多、门槛越低，逐轮收敛。
    /// </summary>
    private static HashSet<string> MasteredInCategory(Cultivator crafter, string category)
    {
        var mastered = new HashSet<string>();
        var products = ProductsIn(category);
        foreach (var product in products)
            if (crafter.HasCraftSuccess(product))
                mastered.Add(product);

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var product in products)
            {
                if (mastered.Contains(product)) continue;
                var baseMastery = ContentPack.MasteryOf(product);
                if (baseMastery <= 0) continue; // 免败方须真炼成过才计数
                var fails = crafter.CraftFailsOf(product);
                if (fails <= 0) continue;       // 没试过的方不因折扣白算掌握
                var required = Math.Max(0, baseMastery - mastered.Count);
                if (fails < required) continue;
                mastered.Add(product);
                changed = true;
            }
        }
        return mastered;
    }
}
