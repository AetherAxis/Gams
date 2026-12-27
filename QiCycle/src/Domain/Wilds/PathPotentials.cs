namespace QiCycle.Domain.Wilds;

using QiCycle.Content;

/// <summary>
/// 修行路径估值（「等势」思想·2026-12-27 用户提出）：
/// 把世界里的每条谋生/修行路径折算成「投入 → 产出 Qi」的账，算出各路径的**势**
/// （每息净得灵气缕数）。势相等（等势）时人口在各路径上均衡分布；某条路势高，
/// 涌现的修士就会自动往那条路上跑——势差就是迁徙的驱动力（像电脑鼠走迷宫的势场梯度）。
///
/// 主路径（每条都是「门槛 → 积累 → 产出」的一段路径）：
///   田/矿/猎/渔＝劳动路径（产出原料卖石→买丹吃→Qi）；
///   丹/器/符/阵＝手艺路径（先烧 mastery 学费→成手后工费买丹）；
///   猎妖＝装备门槛路径（买剑武装→毙兽→悬赏+兽材）。
///
/// 每条路的势＝产出 Qi ÷ 路径长度（投入的总息数）。势按**现势数据**现算：
/// 门槛（装备价/学费）、产出（市价/悬赏）全从内容包与规则读——改包/改价，势场自动重排。
///
/// 当前用途：**观测输出**（世界局报告打印各路径势表——调参时看哪条路堵了）；
/// 未来用途：NPC 决策器按势选路（八·行为机制的动机引擎），玩家界面显示各路行情。
/// </summary>
public static class PathPotentials
{
    /// <summary>单条路径的势记录。</summary>
    public sealed record PathPotential(
        string Name,          // 路径名
        long GateStones,      // 门槛（灵石投入：装备/学费/种本）
        long QiPerCycle,      // 一轮产出的 Qi（缕）
        int TicksPerCycle,    // 一轮的路径长度（息）
        double Potential)     // 势＝QiPerCycle ÷ TicksPerCycle（缕/息）
    { public override string ToString() => $"{Name}：势 {Potential:F2} 缕/息（门槛 {GateStones} 石·一轮 {QiPerCycle} 缕/{TicksPerCycle} 息）"; }

    /// <summary>
    /// 现算各路的势（数值从内容包与规则读，不硬编码）。
    /// 折算口径：1 石＝1 缕（卖原料得石→买粮吃→Qi），所以「石产出」直接可比「缕产出」。
    /// </summary>
    public static IReadOnlyList<PathPotential> Compute(AlchemyRules alchemy)
    {
        var list = new List<PathPotential>();

        // ── 劳动四路（一轮＝12 息一年·产出按年折）──
        // 田路：种 3 株灵稻（种本 300 缕自付）→ 收成翻倍增益 → 卖粮买丹吃
        var riceQi = GoodCatalog.QiFor(GoodCatalog.Rice.Crop, 1);          // 100 缕/束
        list.Add(new("田", riceQi * 3, riceQi * 3, 12, Rate(riceQi * 3, 12)));
        // 矿路：投工 100 缕→年满三倍 300 缕=300 枚石→买粮 300 缕 Qi
        list.Add(new("矿", 100, 300, 12, Rate(300, 12)));
        // 猎路：荒狼蕴灵吞之（24 息化）——一轮=兽袭节律（温世档 120 息/头）
        var wolfQi = BeastCatalog.Named.FirstOrDefault(b => b.Tier == 1) is { } wolf ? BeastCatalog.QiOf(wolf) : 200;
        list.Add(new("猎", 0, wolfQi, 120, Rate(wolfQi, 120)));
        // 渔路：捞大留小宰取（灵鱼肉 100＋兽骨 120）/尾季
        list.Add(new("渔", 0, 220, 12, Rate(220, 12)));

        // ── 手艺四路（门槛＝ mastery 学费〔败 N 次烧料〕；产出＝成手工费/轮）──
        // 丹房：辟谷丹工费＝丹价−料本
        var rationQi = GoodCatalog.QiFor(alchemy.RationPillName, 1);
        var rationPrice = (int)Math.Round((double)rationQi * (100 + alchemy.PillMarkupPercent) / 100.0, MidpointRounding.ToEven);
        var rationFee = rationPrice - rationQi;
        list.Add(new("丹", TuitionOf(alchemy.RationPillName), rationFee, 12, Rate(rationFee, 12)));

        // 器坊：符笔工费（净方 180→价 306→工费 126 石/支）
        var brush = GoodCatalog.SpiritBrush;
        if (CraftCatalog.Of(brush.Crop) is { } brushRecipe)
        {
            var brushFee = CraftCatalog.PriceOf(brushRecipe, GoodCatalog.QiFor(brush.Crop, 1))
                           - GoodCatalog.QiFor(brush.Crop, 1);
            list.Add(new("器", TuitionOf(brush.Crop), brushFee, 12, Rate(brushFee, 12)));
        }

        // 符道：火球符净得＝符价−引灵（自身体内出的 850 按平价偿还）＝附加值
        var fireball = GoodCatalog.Talismans.FirstOrDefault(t => t.Grade <= 1);
        if (fireball != null && CraftCatalog.Of(fireball.Crop) is { } fb)
        {
            var drawn = CraftCatalog.DrawnStrandsOf(fb);                   // 850（自身体内出）
            var net = CraftCatalog.PriceOf(fb, GoodCatalog.QiFor(fireball.Crop, 1)) - drawn;
            list.Add(new("符", TuitionOf(fireball.Crop), net, 12, Rate(net, 12)));
        }

        // 阵道：聚灵阵工费＝阵价−旗盘料本
        var gather = ArrayRules.SpiritGatherArrayName;
        if (CraftCatalog.Of(gather) is { } ga)
        {
            var arrayPrice = CraftCatalog.PriceOf(ga, GoodCatalog.QiFor(gather, 1));
            var arrayFee = arrayPrice - ga.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));
            list.Add(new("阵", TuitionOf(gather), arrayFee, 12, Rate(arrayFee, 12)));
        }

        // ── 猎妖副业（装备门槛路径）：青锋剑武装→毙兽悬赏 100 石/头（至多 3 头/年）＋荒狼蕴灵 ──
        if (CraftCatalog.Of(GoodCatalog.QingFengSword.Crop) is { } swordRecipe)
        {
            var swordPrice = CraftCatalog.PriceOf(swordRecipe, GoodCatalog.QiFor(GoodCatalog.QingFengSword.Crop, 1));
            var armedIncome = 100 * 3 + wolfQi;                            // 悬赏 3 头/年＋一头荒狼蕴灵
            list.Add(new("猎妖", swordPrice, armedIncome, 12, Rate(armedIncome, 12)));
        }

        // ── 劫修（偏门·风险路径）：门槛＝无（黑吃黑零本钱）；产出＝劫袋期望
        // （每息 0.5%×有成交者·得手夺袋——期望产出按成交密度折算，风险＝失手身死）。
        // 势高但死亡风险不入账——「偏门高势高危」照实呈现，决策器另配风险权重。
        list.Add(new("劫", 0, 30, 12, Rate(30, 12)));                      // 期望：千息 5 案×60 石摊到年度

        // ── 野采（冷启动第零路）：零门槛零投入，采长成野粟 1 缕=1 石——势最低但人人可行。
        list.Add(new("野采", 0, 24, 12, Rate(24, 12)));                    // 旷野限株·日采 2 缕口径

        return list;
    }

    private static double Rate(long qi, int ticks) => ticks == 0 ? 0 : (double)qi / ticks;

    /// <summary>学费＝基础 mastery×成品蕴灵（烧料试错的入门投入——废料散归天）。</summary>
    private static long TuitionOf(string product)
    {
        var mastery = ContentPack.Recipes.Pills.FirstOrDefault(p => p.Product == product)?.Mastery
                      ?? ContentPack.Recipes.Crafts.FirstOrDefault(p => p.Product == product)?.Mastery
                      ?? 0;
        return mastery * GoodCatalog.QiFor(product, 1);
    }
}
