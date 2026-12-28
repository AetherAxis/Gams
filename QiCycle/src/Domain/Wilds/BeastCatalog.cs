namespace QiCycle.Domain.Wilds;

using System.Linq;
using QiCycle.Content;

/// <summary>
/// 自动分解的一条掉落：材料 × 份数（chance＝概率位，不计入蕴灵合计；含灵气按货品单位表读数）。
/// </summary>
public sealed record BeastDrop(string Crop, int Units, bool Chance = false);

/// <summary>
/// 具名妖兽物种（自动分解掉落表——「杀兽即分解」）：荒狼（T1）／火狐（T2）／铁背猪（T3）／蛟龙（T4）——段即 goods 妖丹TN 之段（2026-12-26 拍板·妖丹跟兽走）。
/// 掉落合计＝兽躯蕴灵，不增一缕（QiOf 可核：200/800/1100/1400）。
/// **内容包加载（content/ecology.yaml·fauna 带 drops 者，2026-12-25 架构拍板）**——
/// 加一物种＝ecology.yaml 加一条（带 id＋drops）＋跑测试；拍板流水见 YAML 头注。
/// 灵鱼/灵牛为捕捉型活兽（捕而不杀、无分解表），不进本表。
/// </summary>
/// <param name="Tier">兽段（1~4——"T2"→2，正则不可解析时按 1 兜底）；游兽生成时按段掷物种。</param>
public sealed record BeastSpecies(string Name, string Grade, int Tier, IReadOnlyList<BeastDrop> Drops);

public static class BeastCatalog
{
    /// <summary>兽段解析（"T1"~"T9"/"一阶"等——数字取不出按 1 兜底：低阶兽无害默认）。</summary>
    public static int ParseTier(string? grade)
    {
        if (string.IsNullOrEmpty(grade)) return 1;
        var digits = new string(grade.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && int.TryParse(digits, out var t) && t > 0 ? t : 1;
    }

    /// <summary>具名妖兽（荒狼·火狐·黄皮子·五彩灵鹿·铁背猪·蛮牛王·三纹穿山甲·蛟龙·黑羚雷牛·独角青狼——自动分解掉落表；顺序＝ecology.yaml fauna 列序）。</summary>
    public static readonly IReadOnlyList<BeastSpecies> Named =
        ContentPack.Ecology.Fauna
            .Where(f => f.Id is not null && f.Drops is { Count: > 0 })
            .Select(ToSpecies)
            .ToArray();

    /// <summary>按兽段取该段物种（轮出池——同段多兽时按调用方掷数择一，同种子确定性复现；
    /// 无该段兽返回 null＝回落抽象游兽）。</summary>
    public static BeastSpecies? SpeciesOfTier(int tier, int roll)
    {
        var pool = Named.Where(s => s.Tier == tier).ToArray();
        return pool.Length == 0 ? null : pool[roll % pool.Length];
    }

    private static BeastSpecies ToSpecies(PackSpecies f)
        => new(f.Name ?? f.Id!, f.Grade ?? "T1", ParseTier(f.Grade),
            (f.Drops ?? new List<PackDrop>()).Select(d => new BeastDrop(d.Crop, d.Units, d.Chance)).ToArray());

    /// <summary>非概率掉落合计含灵气（＝兽躯蕴灵，缕）——荒狼 200 / 火狐 800 / 黄皮子 800 / 五彩灵鹿 800 /
    /// 铁背猪 1100 / 蛮牛王 1010（1100 锚破例）/ 三纹穿山甲 1100 / 蛟龙 1400 / 黑羚雷牛 1400 / 独角青狼 1400。</summary>
    public static long QiOf(BeastSpecies species)
    {
        long sum = 0;
        foreach (var d in species.Drops)
            if (!d.Chance) sum += GoodCatalog.QiFor(d.Crop, d.Units);
        return sum;
    }
}
