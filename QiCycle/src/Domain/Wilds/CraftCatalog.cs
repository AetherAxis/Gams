namespace QiCycle.Domain.Wilds;

/// <summary>
/// 百工方：成品（灵符/仙剑/法器/符笔）＋用料（各品种单位）＋品阶。
/// 仙剑/法器/符笔走合炼守恒（成品含灵气＝各料之和）；**灵符例外**——符是储能消耗品，
/// 方上只记符身（纸/皮一单位），差额为绘符引灵（天地直取，见 <see cref="TalismanRules"/>）。
/// </summary>
public sealed record CraftRecipe(string Product, int Grade, IReadOnlyList<PillIngredient> Ingredients);

/// <summary>
/// 绘符律（2026-12-24 拍板「灵符是储能装置，但是消耗品，不是被吸收的；绘符直接从天地采集灵气到符纸；
/// 代价是修士当天灵气被锁住——类似受伤，但总灵气不变；符纸和符笔两个材料」）：
///   • **符含灵气 ＝ 符身（纸/皮一单位自带灵气）＋引灵（天地钱包直取）**——绘符是劳动引灵的一种
///     （与采药/挖矿同源，落在「灵气只有劳动所得一条来路」总纲内）；只是引的是**天地→符**，不入体——
///     与被废的自动吐纳（天地→体）划清界限：那道门只有吃/采/挖；
///   • **用符＝做功归天**：挡兽袭轰退/挡拦路劫空手退，符身报废、灵气归还天地钱包——人一缕不得（不是被吸收的）；
///   • **锁灵**：绘符人当期体内灵气不可动用（类受伤：不闯门、不再绘符、战力不计随身灵气），
///     **总灵气不变**——纯状态代价，灵气账零转账；体力劳动照常、蕴藏炼化照走（生理过程不受锁）；
///   • **符笔**：百工方造（灵墨/朱砂/妖筋/妖兽血各一＝550 缕），一支耐 24 画，磨废灵气归天；
///     笔认主，主亡笔灭（灵气并入随身结算）。
/// </summary>
public static class TalismanRules
{
    /// <summary>灵符族名（GoodCatalog Family——判别绘符口径的成品）。</summary>
    public const string Family = "灵符";

    /// <summary>符笔名（百工方成品——绘符之器）。</summary>
    public const string BrushName = "符笔";

    /// <summary>锁灵时长（息）——「当天」的机制化身：世界局 12 息＝一年、实时口径 1 息＝30 秒即六分钟。</summary>
    public const int LockTicks = 12;

    /// <summary>一支符笔可画张数（磨废即 550 缕归天）。</summary>
    public const int BrushDurabilityDraws = 24;

    /// <summary>绘符引灵留底（缕）——钱包余量不足则不画（同采集口径：不抽干天地活气）。</summary>
    public const long WalletReserveStrands = 3000;

    /// <summary>账本来路名（劳动引灵——天地钱包 → 符）。</summary>
    public const string DrawSource = "绘符劳动";
}

/// <summary>
/// 百工谱（2026-12-24「灵符/仙剑/法器/矿石/符材/兽材都要用上」；同日重拍「灵符改绘符引灵」）：
/// 把原料部类的矿石（5）、符材（4）、兽材（7）全量接进成品部类（灵符4/仙剑4/法器7/符笔1，含鬼修本命法器万魂幡）。
/// 仙剑/法器/符笔每方用料含灵气之和恒等于成品单位含灵气（加工不增一缕）；灵符方只记符身，
/// 差额自天地引灵封存（绘符——劳动引灵，非合成）。品阶越高工费溢价越高（价差＝阶差）。
/// </summary>
public static class CraftCatalog
{
    public static readonly IReadOnlyList<CraftRecipe> All = new[]
    {
        // ── 灵符（2026-12-24 重拍：符身一单位＋引灵封存——符纸/兽皮即「电池外壳」，差额天地直取）──
        new CraftRecipe("聚灵符", 1, new[] { new PillIngredient("符纸", 1) }),      // 50 ＋ 引灵 850 ＝ 900
        new CraftRecipe("护身符", 2, new[] { new PillIngredient("妖兽皮", 1) }),    // 150 ＋ 引灵 1050 ＝ 1200
        new CraftRecipe("破煞符", 3, new[] { new PillIngredient("蛟龙皮", 1) }),    // 480 ＋ 引灵 1320 ＝ 1800
        new CraftRecipe("天雷符", 4, new[] { new PillIngredient("火狐皮", 1) }),    // 240 ＋ 引灵 2160 ＝ 2400
        // ── 符笔（绘符之器：耐 24 画、磨废 550 缕归天——灵墨/朱砂/妖筋/妖兽血各一，合炼守恒照旧）──
        new CraftRecipe("符笔", 1, new[] { new PillIngredient("灵墨", 1), new PillIngredient("朱砂", 1), new PillIngredient("妖筋", 1), new PillIngredient("妖兽血", 1) }),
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

    /// <summary>灵符判别（GoodCatalog 族名）：灵符走 <see cref="TalismanRules"/> 绘符口径
    /// （符身＋引灵），不走 CraftGood 合炼守恒。</summary>
    public static bool IsTalisman(string product) => GoodCatalog.Of(product).Family == TalismanRules.Family;

    /// <summary>某符方的引灵数额（缕）：符含灵气（GoodCatalog 一张）− 符身含灵气（方上用料之和）。</summary>
    public static long DrawnStrandsOf(CraftRecipe recipe)
        => GoodCatalog.QiFor(recipe.Product, 1)
           - recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));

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
