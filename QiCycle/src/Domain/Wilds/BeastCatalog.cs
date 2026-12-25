namespace QiCycle.Domain.Wilds;

/// <summary>
/// 自动分解的一条掉落：材料 × 份数（chance＝概率位，不计入蕴灵合计；含灵气按货品单位表读数）。
/// </summary>
public sealed record BeastDrop(string Crop, int Units, bool Chance = false);

/// <summary>
/// 具名妖兽物种（自动分解掉落表——「杀兽即分解」）：荒狼（凡品·低阶灵兽）／火狐（三阶）／蛟龙（四阶）。
/// 2026-12-25 七拍「低阶灵兽荒狼」：凡品饱荒狼蕴灵 200 缕＝妖兽肉×1（100）＋妖兽血×1（100）——
/// 无田无矿者的**第三口饭**：杀之得肉（生食半损·入体半数按「妖兽肉」记练气 1~3 层对口气）与血（可售）；
/// 开野第一息的**饿荒狼**（3 缕）皮包骨，无整料可拆（见 WildsRules.OpeningBeastQi 旧例）。
/// 掉落合计＝兽躯蕴灵，不增一缕（BeastCatalog.QiOf 可核：200/800/1400）。
/// ⬜ 实验室待接线：现行世界局仍走「杀兽即吞蕴灵＋兽材自钱包抽灵」两条线——本表为入册正典与并轨依据。
/// </summary>
public sealed record BeastSpecies(string Name, string Grade, IReadOnlyList<BeastDrop> Drops);

public static class BeastCatalog
{
    /// <summary>凡品·低阶灵兽荒狼（饱兽）：妖兽肉×1＋妖兽血×1＝200 缕——可食（练气 1~3 层对口气）可卖。</summary>
    public static readonly BeastSpecies Wolf = new("荒狼", "凡品", new[]
    {
        new BeastDrop("妖兽肉", 1),
        new BeastDrop("妖兽血", 1),
    });

    /// <summary>三阶·火狐：火狐皮×1＋妖兽血×1＋妖兽肉×1＋妖筋×2（＋妖丹概率）＝800 缕。</summary>
    public static readonly BeastSpecies FireFox = new("火狐", "三阶", new[]
    {
        new BeastDrop("火狐皮", 1),
        new BeastDrop("妖兽血", 1),
        new BeastDrop("妖兽肉", 1),
        new BeastDrop("妖筋", 2),
        new BeastDrop("妖丹", 1, Chance: true),
    });

    /// <summary>四阶·蛟龙：蛟龙皮×1＋妖兽血×1＋妖兽肉×1＋妖筋×4（＋妖丹概率）＝1400 缕。</summary>
    public static readonly BeastSpecies FloodDragon = new("蛟龙", "四阶", new[]
    {
        new BeastDrop("蛟龙皮", 1),
        new BeastDrop("妖兽血", 1),
        new BeastDrop("妖兽肉", 1),
        new BeastDrop("妖筋", 4),
        new BeastDrop("妖丹", 1, Chance: true),
    });

    /// <summary>具名妖兽（荒狼·火狐·蛟龙）——自动分解掉落表。</summary>
    public static readonly IReadOnlyList<BeastSpecies> Named = new[] { Wolf, FireFox, FloodDragon };

    /// <summary>非概率掉落合计含灵气（＝兽躯蕴灵，缕）——荒狼 200 / 火狐 800 / 蛟龙 1400。</summary>
    public static long QiOf(BeastSpecies species)
    {
        long sum = 0;
        foreach (var d in species.Drops)
            if (!d.Chance) sum += GoodCatalog.QiFor(d.Crop, d.Units);
        return sum;
    }
}
