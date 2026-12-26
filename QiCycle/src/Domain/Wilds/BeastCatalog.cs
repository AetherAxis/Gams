namespace QiCycle.Domain.Wilds;

using QiCycle.Content;

/// <summary>
/// 自动分解的一条掉落：材料 × 份数（chance＝概率位，不计入蕴灵合计；含灵气按货品单位表读数）。
/// </summary>
public sealed record BeastDrop(string Crop, int Units, bool Chance = false);

/// <summary>
/// 具名妖兽物种（自动分解掉落表——「杀兽即分解」）：荒狼（T1）／火狐（T2）／铁背猪（T3）／蛟龙（T4）——段即 goods 妖丹TN 之段（2026-12-26 拍板·妖丹跟兽走）。
/// 掉落合计＝兽躯蕴灵，不增一缕（QiOf 可核：200/800/1400）。
/// **内容包加载（content/ecology.yaml·fauna 带 drops 者，2026-12-25 架构拍板）**——
/// 加一物种＝ecology.yaml 加一条（带 id＋drops）＋跑测试；拍板流水见 YAML 头注。
/// 灵鱼/灵牛为捕捉型活兽（捕而不杀、无分解表），不进本表。
/// ⬜ 实验室待接线：现行世界局仍走「杀兽即吞蕴灵＋兽材自钱包抽灵」两条线——本表为入册正典与并轨依据。
/// </summary>
public sealed record BeastSpecies(string Name, string Grade, IReadOnlyList<BeastDrop> Drops);

public static class BeastCatalog
{
    /// <summary>具名妖兽（荒狼·火狐·蛟龙——自动分解掉落表；顺序＝ecology.yaml fauna 列序）。</summary>
    public static readonly IReadOnlyList<BeastSpecies> Named =
        ContentPack.Ecology.Fauna
            .Where(f => f.Id is not null && f.Drops is { Count: > 0 })
            .Select(ToSpecies)
            .ToArray();

    private static BeastSpecies ToSpecies(PackSpecies f)
        => new(f.Name ?? f.Id!, f.Grade ?? "T1",
            (f.Drops ?? new List<PackDrop>()).Select(d => new BeastDrop(d.Crop, d.Units, d.Chance)).ToArray());

    /// <summary>非概率掉落合计含灵气（＝兽躯蕴灵，缕）——荒狼 200 / 火狐 800 / 蛟龙 1400。</summary>
    public static long QiOf(BeastSpecies species)
    {
        long sum = 0;
        foreach (var d in species.Drops)
            if (!d.Chance) sum += GoodCatalog.QiFor(d.Crop, d.Units);
        return sum;
    }
}
