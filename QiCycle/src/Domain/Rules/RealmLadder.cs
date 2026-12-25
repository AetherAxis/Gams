namespace QiCycle.Domain.Rules;

using QiCycle.Content;

/// <summary>
/// 境界配置（DESIGN.md 3.1 境界表的镜像）——需求基数、采集速率、突破成数、
/// 延寿加成、功法倍率。区域可见的境界列表 = 本地天梯（村容炼气出筑基、镇容筑基出金丹）。
/// </summary>
public sealed record RealmCfg(
    string Name,
    string[] LayerNames,        // 层名（炼气一～九层 / 筑基初中后期）
    long BaseNeedStrands,       // 本层需求基数（缕：need = base × 1.35^层，入阶梯时定点取整）
    long HarvestRateStrands,    // 采集速率（缕/息，× 功法 × 灵根）
    double BreakChance,         // 突破成数（DESIGN.md 3.1：炼气 92% · 筑基 85% · 金丹 75%）
    long BonusLifeYears,        // 大境界延寿加成（岁：寿元抬至 max(现寿, 60 岁 + 加成)）
    double GongfaMult)          // 功法倍率（吐纳诀 ×1 · 聚灵诀 ×1.6 · 金丹九转功 ×2.4）
{
    public override string ToString() => Name;
}

/// <summary>
/// 天梯——本地境界列表与逐层需求表（<c>need = base × 1.35^层</c>）。
///
/// 需求在构造时一次性定点取整为整数缕表：此后一切走账只见整数，分毫不差。
/// 列表末位即本地封顶（村＝筑基圆满）：修为到此为止，再往上要更大的天地（后续阶梯的徙出）。
/// 空天梯 = 无境界之局（阶梯一/二：修士只采集与坐化，无修为可言）。
/// </summary>
public sealed class RealmLadder
{
    /// <summary>同境界内逐层需求增长（content/realms.yaml·ladder.growth——包读，改包一处改）。</summary>
    public static readonly double LayerGrowth = ContentPack.Realms.Ladder.Growth;

    public IReadOnlyList<RealmCfg> Realms { get; }
    private readonly long[][] _needs;

    public RealmLadder(IReadOnlyList<RealmCfg> realms)
    {
        Realms = realms;
        _needs = new long[realms.Count][];
        for (var r = 0; r < realms.Count; r++)
        {
            var layers = realms[r].LayerNames.Length;
            _needs[r] = new long[layers];
            for (var l = 0; l < layers; l++)
                _needs[r][l] = (long)Math.Round(realms[r].BaseNeedStrands * Math.Pow(LayerGrowth, l));
        }
    }

    public int Count => Realms.Count;
    public int LayerCount(int realm) => Realms[realm].LayerNames.Length;
    public long NeedOf(int realm, int layer) => _needs[realm][layer];

    /// <summary>本境最后一层？（再破一层即大境界之机）。</summary>
    public bool IsLastLayer(int realm, int layer) => layer >= LayerCount(realm) - 1;

    /// <summary>天梯之巅？（封顶——人间至境在此方天地）。</summary>
    public bool IsCap(int realm) => realm >= Count - 1;

    /// <summary>层名落款（报表用）：筑基·中期。</summary>
    public string Describe(int realm, int layer)
        => Count == 0 ? "凡人"
            : $"{Realms[realm].Name}·{Realms[realm].LayerNames[Math.Min(layer, LayerCount(realm) - 1)]}";
}
