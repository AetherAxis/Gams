namespace QiCycle.Domain.Wilds;

using QiCycle.Content;

/// <summary>
/// 配方对齐律（2026-12-26 拍板「每一个阶段只能吃对应的丹才能升级，同理配方也需要对应的灵药＋灵兽材料」）：
///   • **段随人**——修士段 Tier ＝ RealmIndex×3＋Layer/3（0 凡人前~8 金丹后，见 <see cref="Mortals.Cultivator.Tier"/>）；
///   • **料有段**——goods.yaml `tier` 字段（T0 凡人前~T5 金丹——料服务段的下界）；
///   • **方对齐**——成品的段位＝配方诸料段位的**最大值**（主料定段：高阶丹必含高阶药——
///     凝元丹＝碧穗参T2 → 方段 T2；筑基丹＝寒泉莲T3 → 方段 T3；万魂幡＝妖丹T4 → 方段 T4）；
///   • **量比折衷**（同拍板「有的原材料可以通用一下，减少需要的原材料总量」）——
///     大方里的小料是**份量担当不是段位担当**（万魂幡：妖丹T4 定段，兽骨×4/妖筋×4/铁矿石×2
///     是杆索坠的量——段 T1 但量大管够）；故放宽规则有两条，满足任一即过：
///     ① **段差 ≤ <see cref="MaxCrossTierGap"/>**（跨段放宽——方段 T3 允许掺 T1 料）；
///     ② **份数 ≥ <see cref="BulkUnitsThreshold"/>**（量比放宽——占方 4 单位及以上的大宗料不限段，
///        骨/筋/矿/米的「堆量」角色；方段定的从来是主料）。
///   • **校验时点**——包加载校验（<see cref="ValidatePack"/>，测试即守卫）：配错即红，不上局。
/// </summary>
public static class RecipeTierRules
{
    /// <summary>跨段放宽档数（方段与料段之差至多 2——「至少一个配料是当前阶就行」的放宽上限）。</summary>
    public const int MaxCrossTierGap = 2;

    /// <summary>量比放宽门槛（单位数 ≥ 此值的大宗料不限段——堆量角色，段不校）。</summary>
    public const long BulkUnitsThreshold = 4;

    /// <summary>
    /// **通用料豁免**（2026-12-26 拍板「有的原材料可以通用一下，减少需要的原材料总量」的字面化）：
    /// 这些料是「盐」——任何段的大方里都能当辅料/配重（铁矿石坠/妖筋索/兽骨杆），段不校。
    /// 名单即内容包正本之外的机内白名单（六味：铁矿/灵铁/铜/银/血/筋——皆「同物各段通用」之例）。
    /// </summary>
    public static readonly HashSet<string> UniversalIngredients = new()
    {
        "铁矿石", "灵铁矿", "赤铜矿", "玄银矿", "妖兽血", "妖筋",
    };

    /// <summary>某配方的方段＝诸料段位最大值（未登记品种按 T0 兜底——校验会先报缺味）。</summary>
    public static int RecipeTierOf(IReadOnlyList<PillIngredient> ingredients)
        => ingredients.Count == 0
            ? 0
            : ingredients.Max(i => GoodCatalog.Of(i.Crop).Tier);

    /// <summary>
    /// 校验一个配方（丹/器/阵/符同律）：返回错配清单（空＝过）。
    /// 错配＝料段 &lt; 方段且两条放宽皆不沾：段差 &gt; <see cref="MaxCrossTierGap"/> **且**份数 &lt; <see cref="BulkUnitsThreshold"/>。
    /// </summary>
    public static IReadOnlyList<string> Validate(string product, IReadOnlyList<PillIngredient> ingredients)
    {
        var errors = new List<string>();
        if (ingredients.Count == 0) return errors;
        var recipeTier = RecipeTierOf(ingredients);
        foreach (var ing in ingredients)
        {
            var ingTier = GoodCatalog.Of(ing.Crop).Tier;
            var gap = recipeTier - ingTier;
            if (gap <= MaxCrossTierGap) continue;              // ① 段差在放宽内
            if (ing.Units >= BulkUnitsThreshold) continue;     // ② 大宗堆量料不限段
            if (UniversalIngredients.Contains(ing.Crop)) continue; // ③ 通用料（盐）不限段
            errors.Add($"{product}（方段 T{recipeTier}）错配 {ing.Crop}×{ing.Units}（T{ingTier}·差 {gap} 档且非大宗/非通用）");
        }
        return errors;
    }

    /// <summary>
    /// 包全量校验（丹房十七方＋百工二十二方）：任何错配抛 InvalidOperationException（带清单）——
    /// 测试即守卫、启动即哨兵（StageWikiSyncTests 调用；SimRunner/WildsWorld 构造亦可调）。
    /// </summary>
    public static void ValidatePack()
    {
        var errors = new List<string>();
        foreach (var p in ContentPack.Recipes.Pills)
            errors.AddRange(Validate(p.Product,
                p.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()));
        foreach (var c in ContentPack.Recipes.Crafts)
            errors.AddRange(Validate(c.Product,
                c.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()));
        if (errors.Count > 0)
            throw new InvalidOperationException("配方对齐律违例（料段与方段跨段超限且非大宗）：\n" + string.Join("\n", errors));
    }
}
