namespace QiCycle.Domain.Wilds;

/// <summary>百工方：成品（灵符/仙剑/法器）＋用料（各品种单位）＋品阶。合炼与丹同口径：成品含灵气＝各料含灵气之和。</summary>
public sealed record CraftRecipe(string Product, int Grade, IReadOnlyList<PillIngredient> Ingredients);

/// <summary>
/// 百工谱（2026-12-24「灵符/仙剑/法器/矿石/符材/兽材都要用上」）：
/// 把原料部类的矿石（5）、符材（4）、兽材（7）全量接进成品部类（灵符4/仙剑4/法器7，含鬼修本命法器万魂幡）。
/// 每方用料含灵气之和恒等于成品单位含灵气（加工不增一缕）；品阶越高工费溢价越高（价差＝阶差）。
/// </summary>
public static class CraftCatalog
{
    public static readonly IReadOnlyList<CraftRecipe> All = new[]
    {
        // ── 灵符（纸符/兽皮符两路，用符材与兽材）──
        new CraftRecipe("聚灵符", 1, new[] { new PillIngredient("符纸", 6), new PillIngredient("灵竹", 3), new PillIngredient("灵墨", 2) }),
        new CraftRecipe("护身符", 2, new[] { new PillIngredient("妖兽皮", 4), new PillIngredient("朱砂", 5) }),
        new CraftRecipe("破煞符", 3, new[] { new PillIngredient("蛟龙皮", 1), new PillIngredient("妖兽血", 6), new PillIngredient("朱砂", 6) }),
        new CraftRecipe("天雷符", 4, new[] { new PillIngredient("火狐皮", 5), new PillIngredient("灵墨", 4), new PillIngredient("灵竹", 6) }),
        // ── 仙剑（矿材为主）──
        new CraftRecipe("青锋剑", 1, new[] { new PillIngredient("铁矿石", 10) }),
        new CraftRecipe("流光剑", 2, new[] { new PillIngredient("灵铁矿", 7), new PillIngredient("赤铜矿", 2) }),
        new CraftRecipe("太虚仙剑", 3, new[] { new PillIngredient("玄银矿", 3), new PillIngredient("赤铜矿", 5), new PillIngredient("灵铁矿", 5) }),
        new CraftRecipe("诛仙剑", 4, new[] { new PillIngredient("星陨铁", 2), new PillIngredient("玄银矿", 5), new PillIngredient("妖丹", 1), new PillIngredient("赤铜矿", 5), new PillIngredient("灵铁矿", 5) }),
        // ── 法器（矿材＋兽材）──
        new CraftRecipe("护心镜", 1, new[] { new PillIngredient("赤铜矿", 2), new PillIngredient("灵铁矿", 2) }),
        new CraftRecipe("缚妖索", 2, new[] { new PillIngredient("妖筋", 1), new PillIngredient("兽骨", 6) }),
        new CraftRecipe("镇魂铃", 2, new[] { new PillIngredient("玄银矿", 2), new PillIngredient("兽骨", 5) }),
        new CraftRecipe("玄光镜", 3, new[] { new PillIngredient("玄银矿", 3), new PillIngredient("朱砂", 5) }),
        new CraftRecipe("混元伞", 3, new[] { new PillIngredient("妖兽皮", 4), new PillIngredient("灵竹", 6), new PillIngredient("朱砂", 5) }),
        new CraftRecipe("乾坤鼎", 4, new[] { new PillIngredient("星陨铁", 1), new PillIngredient("玄银矿", 3), new PillIngredient("妖丹", 1), new PillIngredient("赤铜矿", 5) }),
        // ── 鬼修本命法器（兽材为主：妖丹为核、狐皮为面、兽骨为杆、妖筋为索、铁矿石为坠——合计 2400 缕）──
        new CraftRecipe("万魂幡", 4, new[] { new PillIngredient("妖丹", 1), new PillIngredient("火狐皮", 2), new PillIngredient("兽骨", 4), new PillIngredient("妖筋", 4), new PillIngredient("铁矿石", 2) }),
    };

    private static readonly Dictionary<string, CraftRecipe> ByProduct = All.ToDictionary(r => r.Product);

    public static CraftRecipe? Of(string product)
        => ByProduct.TryGetValue(product, out var r) ? r : null;

    /// <summary>品阶加工溢价（%）：一阶 70、二阶 90、三阶 120、四阶 160——高阶器符价差拉开，且每石得气低于同阶丹（器是护身奢品不是口粮）。</summary>
    public static int MarkupPercent(int grade) => grade switch
    {
        <= 1 => 70,
        2 => 90,
        3 => 120,
        _ => 160,
    };

    /// <summary>成品价（石）：单位含灵气（1 石＝1 灵气） × (1＋品阶溢价) ÷ 100，四舍六入五成双。</summary>
    public static int PriceOf(CraftRecipe recipe, long qiStrands)
        => (int)Math.Round(qiStrands * (100 + MarkupPercent(recipe.Grade)) / 100.0, MidpointRounding.ToEven);
}
