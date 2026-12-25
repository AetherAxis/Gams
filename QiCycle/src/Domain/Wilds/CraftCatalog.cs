namespace QiCycle.Domain.Wilds;

/// <summary>
/// 百工方：成品（灵符/仙剑/符笔/阵法）＋用料（各品种单位）＋品阶。
/// 仙剑/符笔/阵法走合炼守恒（成品含灵气＝各料之和）；**灵符例外**——符是储能消耗品，
/// 方上不记料（纸身不含灵气、不入账），符含灵气＝引灵（天地直取，见 <see cref="TalismanRules"/>）。
/// </summary>
public sealed record CraftRecipe(string Product, int Grade, IReadOnlyList<PillIngredient> Ingredients);

/// <summary>
/// 绘符律（2026-12-24 拍板「灵符是储能装置，但是消耗品，不是被吸收的；绘符直接从天地采集灵气到符纸；
/// 代价是修士当天灵气被锁住——类似受伤，但总灵气不变；符纸和符笔两个材料」）：
///   • **符含灵气 ＝ 引灵（天地钱包直取）**——绘符是劳动引灵的一种（与采药/挖矿同源，
///     落在「灵气只有劳动所得一条来路」总纲内）；只是引的是**天地→符**，不入体——
///     与被废的自动吐纳（天地→体）划清界限：那道门只有吃/采/挖（纸身之符纸是物不是账——不入目录）；
///   • **用符＝做功归天**：挡兽袭轰退/挡拦路劫空手退，符报废、灵气归还天地钱包——人一缕不得（不是被吸收的）；
///   • **锁灵**：绘符人当期体内灵气不可动用（类受伤：不闯门、不再绘符、战力不计随身灵气），
///     **总灵气不变**——纯状态代价，灵气账零转账；体力劳动照常、蕴藏炼化照走（生理过程不受锁）；
///   • **符笔**：百工方造（净方**妖筋一条＝180 缕**——朱砂/兽血无源出方，2026-12-24 净方补拍），
///     一支耐 24 画，磨废灵气归天；笔认主，主亡笔灭（灵气并入随身结算）。
/// </summary>
public static class TalismanRules
{
    /// <summary>灵符族名（GoodCatalog Family——判别绘符口径的成品）。</summary>
    public const string Family = "灵符";

    /// <summary>符笔名（百工方成品——绘符之器）。</summary>
    public const string BrushName = "符笔";

    /// <summary>锁灵时长（息）——「当天」的机制化身：世界局 12 息＝一年、实时口径 1 息＝30 秒即六分钟。</summary>
    public const int LockTicks = 12;

    /// <summary>一支符笔可画张数（磨废即笔之灵气 180 缕归天）。</summary>
    public const int BrushDurabilityDraws = 24;

    /// <summary>绘符引灵留底（缕）——钱包余量不足则不画（同采集口径：不抽干天地活气）。</summary>
    public const long WalletReserveStrands = 3000;

    /// <summary>账本来路名（劳动引灵——天地钱包 → 符）。</summary>
    public const string DrawSource = "绘符劳动";
}

/// <summary>
/// 百工谱——**2026-12-24 拍板裁至 wiki 目录镜像（八方）**：器（符笔/青锋剑）＋符（火球符）
/// ＋阵（阵旗/阵盘/护山阵/聚灵阵）＋法器（万魂幡——五拍「炼器里面加一个 万魂幡，然后劫修使用」）。
/// 仙剑/符笔/阵法/法器每方用料含灵气之和恒等于成品单位含灵气
/// （加工不增一缕）；火球符方上不记料（引灵 850 天地直取）。品阶越高工费溢价越高（价差＝阶差）。
/// （成品共十四方：丹房六方在 <see cref="AlchemyRules"/>，百工谱八方在此——丹不入百工谱。）
/// 已裁撤（未来随拍板回册）：聚灵/护身/破煞/天雷四符、流光/太虚/诛仙三剑、七法器之六（护心镜等）。
/// </summary>
public static class CraftCatalog
{
    public static readonly IReadOnlyList<CraftRecipe> All = new[]
    {
        // ── 灵符（纸符第一击：方上不记料——纸身不入账，符含灵气＝引灵 850 天地直取）──
        new CraftRecipe("火球符", 1, Array.Empty<PillIngredient>()),
        // ── 符笔（绘符之器：耐 24 画、磨废 180 缕归天——净方妖筋一条，合炼守恒照旧）──
        new CraftRecipe("符笔", 1, new[] { new PillIngredient("妖筋", 1) }),
        // ── 仙剑（仙剑首品·攻击之器——铁矿石×10 守恒）──
        new CraftRecipe("青锋剑", 1, new[] { new PillIngredient("铁矿石", 10) }),
        // ── 阵材（布阵之料——照炼器守恒口径合炼，器坊产出）──
        new CraftRecipe("阵旗", 1, new[] { new PillIngredient("兽骨", 2), new PillIngredient("灵铁矿", 1) }),
        new CraftRecipe("阵盘", 1, new[] { new PillIngredient("玄银矿", 1), new PillIngredient("赤铜矿", 2) }),
        // ── 阵法（组装成品：护山阵＝阵旗×2＋阵盘×1；聚灵阵＝阵旗×1＋阵盘×1——布阵者组装，另嵌灵石为眼〔钱不入方〕）──
        new CraftRecipe("护山阵", 1, new[] { new PillIngredient("阵旗", 2), new PillIngredient("阵盘", 1) }),
        new CraftRecipe("聚灵阵", 1, new[] { new PillIngredient("阵旗", 1), new PillIngredient("阵盘", 1) }),
        // ── 法器（万魂幡：妖丹为核、火狐皮为面、兽骨为杆、妖筋为索、铁矿石为坠——合计 2400 缕·四阶）──
        new CraftRecipe(SoulRules.BannerName, 4, new[]
        {
            new PillIngredient("妖丹", 1), new PillIngredient("火狐皮", 2),
            new PillIngredient("兽骨", 4), new PillIngredient("妖筋", 4), new PillIngredient("铁矿石", 2),
        }),
    };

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
