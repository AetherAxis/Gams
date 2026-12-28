namespace QiCycle.Domain.Wilds;

using QiCycle.Content;

/// <summary>
/// 百工方：成品（灵符/仙剑/符笔/阵法）＋用料（各品种单位）＋品阶。
/// 仙剑/符笔/阵法走合炼守恒（成品含灵气＝各料之和）；**灵符例外**——符是储能消耗品，
/// 方上不记料（纸身不含灵气、不入账），符含灵气＝引灵（自绘符人自身随身灵气引出，
/// 见 <see cref="TalismanRules"/>）。
/// </summary>
public sealed record CraftRecipe(string Product, int Grade, IReadOnlyList<PillIngredient> Ingredients);

/// <summary>
/// 绘符律（2026-12-24 拍板「灵符是储能装置，但是消耗品，不是被吸收的」＋2026-12-25 拍板
/// 「改成从自己引灵才能画符，这样失败了材料+自己灵气就都没有了，当有足够吸收灵气的东西」）：
///   • **符含灵气 ＝ 引灵（自绘符人自身随身灵气引出）**——先吸收足够灵气（吃/采/丹），
///     绘符时把自己的灵气封进符（人不增气、气入符）；纸身之符纸是物不是账——不入目录；
///   • **用符＝做功归天**：挡兽袭轰退/挡拦路劫空手退，符报废、灵气归还天地钱包——人一缕不得（不是被吸收的）；
///   • **锁灵**：绘符人当期体内灵气不可动用（类受伤：不闯门、不再绘符、战力不计随身灵气），
///     **总灵气不变**——纯状态代价，灵气账零转账；体力劳动照常、蕴藏炼化照走（生理过程不受锁）；
///   • **符笔**：百工方造（净方**妖筋一条＝180 缕**——朱砂/兽血无源出方，2026-12-24 净方补拍），
///     笔是耐久工具——**一个符师只需一支笔，终身可用、不磨废**（2026-12-25 拍板）；笔认主，主亡笔灭
///     （灵气并入随身结算）；
///   • **失败账**：直接扣材料＋自己灵气——未掌握必败：符身料按方扣仓、自身引出的灵气作废，
///     连同废符封存于市废符残气格耗损（**不回天地钱包**——不是归天；照常锁灵、记一败；不磨笔）。
///     符纸纸身不入账，火球符净方之失败即废纸＋自身 850 缕灵气。
///   • **补气丹配符**（2026-12-25 绘符再拍）：补气丹 850 缕全额补自身随身灵气（不受层段折扣）——
///     一符引灵 850＝一丹补气 850，画符配一丹正好（失败则丹气随废符耗损，须再服一丹）。
/// </summary>
public static class TalismanRules
{
    /// <summary>灵符族名（GoodCatalog Family——判别绘符口径的成品）。</summary>
    public const string Family = "灵符";

    /// <summary>符笔名（百工方成品——绘符之器）。</summary>
    public const string BrushName = "符笔";

    /// <summary>锁灵时长（息）——「当天」的机制化身：世界局 12 息＝一年、实时口径 1 息＝30 秒即六分钟。</summary>
    public const int LockTicks = 12;
}

/// <summary>
/// 百工谱——**内容包加载（content/recipes.yaml·crafts，2026-12-25 架构拍板）**：
/// 器（符笔/青锋剑）＋符（火球符）＋阵（阵旗/阵盘/护山阵/聚灵阵）＋法器（万魂幡）。
/// 加一方＝recipes.yaml 加一条＋跑测试；拍板流水与两套口径（合炼守恒/绘符引灵）见 YAML 头注。
/// 品阶越高工费溢价越高（价差＝阶差）。（成品共十四方：丹房六方在 <see cref="AlchemyRules"/>，
/// 百工谱八方在此——丹不入百工谱。）
/// </summary>
public static class CraftCatalog
{
    /// <summary>青锋剑名（百工方成品——护身之器，持有不吞）。</summary>
    public const string SwordName = "青锋剑";

    /// <summary>银罡甲名（百工方成品·防具位 2026-12-28 拍板——战败保命失袋，常驻无耗损）。</summary>
    public const string ArmorName = "银罡甲";

    /// <summary>黑精盾名（百工方成品·防具位 2026-12-28 拍板——兽袭人袋两全，耗 1/3 蕴灵挡三而碎）。</summary>
    public const string ShieldName = "黑精盾";

    /// <summary>土遁符名（灵符 2026-12-28 拍板「土遁符需要——这样打不赢的局，不会死」——战败弃袋遁走·消耗品）。</summary>
    public const string EscapeTalismanName = "土遁符";

    public static readonly IReadOnlyList<CraftRecipe> All =
        ContentPack.Recipes.Crafts
            .Select(c => new CraftRecipe(c.Product, c.Grade,
                c.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()))
            .ToArray();

    private static readonly Dictionary<string, CraftRecipe> ByProduct = All.ToDictionary(r => r.Product);

    public static CraftRecipe? Of(string product)
        => ByProduct.TryGetValue(product, out var r) ? r : null;

    /// <summary>灵符判别（GoodCatalog 族名）：灵符走 <see cref="TalismanRules"/> 绘符口径
    /// （引灵），不走 CraftGood 合炼守恒。</summary>
    public static bool IsTalisman(string product) => GoodCatalog.Of(product).Family == TalismanRules.Family;

    /// <summary>某符方的引灵数额（缕）：符含灵气（GoodCatalog 一张）− 符身含灵气（方上用料之和——火球符方上无料即全额引灵）。</summary>
    public static long DrawnStrandsOf(CraftRecipe recipe)
        => GoodCatalog.QiFor(recipe.Product, 1)
           - recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));

    /// <summary>品阶加工溢价（%）：一阶 70、二阶 90、三阶 120、四阶 160——高阶器符价差拉开，且每灵晶得气低于同阶丹（器是护身奢品不是口粮）。</summary>
    public static int MarkupPercent(int grade) => grade switch
    {
        <= 1 => 70,
        2 => 90,
        3 => 120,
        _ => 160,
    };

    /// <summary>成品价（灵晶）：单位含灵气（1 灵晶＝1 灵气） × (1＋品阶溢价) ÷ 100，四舍六入五成双。</summary>
    public static int PriceOf(CraftRecipe recipe, long qiStrands)
        => (int)Math.Round(qiStrands * (100 + MarkupPercent(recipe.Grade)) / 100.0, MidpointRounding.ToEven);
}
