using QiCycle.Domain.Commerce;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Knowledge;

/// <summary>
/// 传承知识（功法 / 丹方 / 符谱）——v13「灵气争夺」第 9 条。
///
/// 知识<b>不是灵气载体</b>：不占灵气、不参与钱包恒等式与灵石枚数账。
/// 来源（秘境传承、师承、机缘）无需从环境 Draw 灵气；复制、传授也不消耗灵气。
/// 但知识可以卖成灵石、也可以用灵石买——那只走灵石枚数账（买方持石 → 卖方/坊市），
/// 与灵气载体无关。
/// </summary>
public sealed record HeritageBook(string Name, int Grade, int StonePrice);

/// <summary>传承目录（三品：下品/中品/上品——与 DESIGN.md 2.11 三品总表对齐）。</summary>
public static class HeritageCatalog
{
    /// <summary>功法三品：吐纳诀（下品，入门即有）、聚灵诀（中品，筑基可修）、金丹九转功（上品，金丹可修）。</summary>
    public static readonly HeritageBook[] Techniques =
    {
        new("吐纳诀", 0, 0),
        new("聚灵诀", 1, 30),
        new("金丹九转功", 2, 120),
    };
}

/// <summary>
/// 某位修士的传承（已习得的功法/丹方/符谱）与坊市交易。
///
/// 账的口径：
///   • 秘境习得：只记一部知识（不碰灵石、不碰灵气）；
///   • 坊市购买：买方持石 → 坊市库存（stones 从买方到坊市，知识本身不入任何账）；
///   • 卖出副本：坊市库存 → 卖方持石（知识仍留在卖方手里——卖的是抄本/拓印）。
/// 买与卖都<b>不产生、不销毁灵石</b>：全系统灵石枚数守恒，只在口袋里换手。
/// </summary>
public sealed class HeritageTradition
{
    private readonly HashSet<string> _owned = new(StringComparer.Ordinal);

    /// <summary>已习得的传承名（知识本身，不入灵气账）。</summary>
    public IReadOnlyCollection<string> Owned => _owned;

    public bool Owns(HeritageBook book) => _owned.Contains(book.Name);

    /// <summary>秘境传承：白得一部知识（不耗灵气、不耗灵石——知识跟灵气没关系）。</summary>
    public bool LearnFromSecretRealm(HeritageBook book) => _owned.Add(book.Name);

    /// <summary>
    /// 坊市购买：买方以灵石支付给坊市库存，知识记入买方。
    /// 灵石只换手（买方 −price，坊市库存 +price）；知识无灵气，账本不动一缕。
    /// </summary>
    public bool Buy(HeritageBook book, Market market, Cultivator buyer)
    {
        if (Owns(book)) return false;
        if (book.StonePrice <= 0 || buyer.Stones < book.StonePrice) return false;
        buyer.SpendStones(book.StonePrice);
        market.ReceiveStones(book.StonePrice); // 货款回流坊市库存（灵石不灭）
        _owned.Add(book.Name);
        return true;
    }

    /// <summary>
    /// 卖出传承副本：卖方须已习得；坊市库存支付灵石给卖方（库存不足则拒收）。
    /// 知识仍是卖方的（可反复抄录售卖，无灵气成本——只受坊市灵石库存这一现实约束）。
    /// </summary>
    public int SellCopy(HeritageBook book, Market market, Cultivator seller)
    {
        if (!Owns(book)) return 0;
        if (book.StonePrice <= 0 || market.StoneStock < book.StonePrice) return 0;
        market.PayStones(book.StonePrice);
        seller.ReceiveStones(book.StonePrice);
        return book.StonePrice;
    }
}
