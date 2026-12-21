using QiCycle.Domain.Accounting;
using QiCycle.Domain.Commerce;
using QiCycle.Domain.Common;
using QiCycle.Domain.Knowledge;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Industry;

public enum CraftKind
{
    Alchemy,
    Talisman,
}

/// <summary>
/// 丹方 / 符谱配方（DESIGN.md 2.11 第 8 条）：原料灵气为输入，成品蕴灵不得超过原料之和；
/// 成品在坊市按品阶与功效以灵石标价（可高于原料封灵平价——溢价来自买家已有的灵石）。
/// </summary>
public sealed record Recipe(
    string Name,
    CraftKind Kind,
    int ProductGrade,
    HeritageBook Knowledge,
    long OutputQi,
    long MinInputQi,
    int StonePrice);

public static class RecipeCatalog
{
    public static readonly HeritageBook PillKnowledge = new("回气丹方", 0, 0);
    public static readonly HeritageBook TalismanKnowledge = new("聚灵符谱", 1, 0);

    public static readonly Recipe QiPill = new(
        "回气丹", CraftKind.Alchemy, 0, PillKnowledge,
        OutputQi: 400, MinInputQi: 500, StonePrice: 8);

    public static readonly Recipe SpiritTalisman = new(
        "聚灵符", CraftKind.Talisman, 1, TalismanKnowledge,
        OutputQi: 900, MinInputQi: 1_000, StonePrice: 18);
}

/// <summary>加工成品（成品蕴灵 + 边角余料，两者之和恰为原料灵气——一滴不灭也不多）。</summary>
public sealed record CraftedGood(Recipe Recipe, Qi ProductQi, Qi ResidueQi);

/// <summary>
/// 作坊（炼丹 / 画灵符）——高附加值产业：加工守恒、以石售货。
///   • 加工：原料 Qi → 成品 ProductQi（≤ OutputQi 且 ≤ 原料）+ 边角余料 ResidueQi，两者之和 == 原料；
///     不 Draw 环境一缕、不 Deposit；配方知识来自传承（不入灵气账）。
///   • 售货：坊市库存支付灵石（买方/坊市已有灵石换手），成品蕴灵入坊市粮仓；
///     溢价（StonePrice × 100 高于原料平价的部分）只是灵石自坊市库存转入卖家，枚数守恒。
/// </summary>
public sealed class Workshop
{
    private readonly Ledger _ledger = new();
    public Ledger Ledger => _ledger;

    /// <summary>加工（L0 基准档位，保持旧行为）：须习得配方知识；原料不足或成品超过限值则拒绝。</summary>
    public CraftedGood? Process(Recipe recipe, HeritageTradition tradition, Qi inputQi, long tick = 0)
        => ProcessWithSkill(recipe, tradition, inputQi, skillLevel: 0, tick);

    /// <summary>
    /// 按技艺档位加工（DESIGN.md 2.12）：等级只改配方档位（成品上限/最低投入/标价），
    /// 守恒律不变——成品 = min(档位上限, 原料)，余料 = 原料 − 成品，两者之和恰为原料。
    /// 返回的 CraftedGood 携带套用档位后的配方，故 Sell 按其售价成交。
    /// </summary>
    public CraftedGood? ProcessWithSkill(
        Recipe recipe, HeritageTradition tradition, Qi inputQi, int skillLevel, long tick = 0)
    {
        if (!tradition.Owns(recipe.Knowledge)) return null;
        var effective = SkillRules.EffectiveRecipe(recipe, skillLevel);
        if (inputQi.Strands < effective.MinInputQi) return null;
        var product = Qi.Of(Math.Min(effective.OutputQi, inputQi.Strands));
        var residue = inputQi - product;
        _ledger.RecordTransfer(tick, "原料", effective.Name, product);
        if (residue.IsPositive)
            _ledger.RecordTransfer(tick, "原料", "边角余料", residue);
        return new CraftedGood(effective, product, residue);
    }

    /// <summary>
    /// 修士以自身技艺实践一次加工：按对应技艺当前等级取档位，成功后获得与成品蕴灵等量的技艺经验
    /// （经验是知识，不碰灵气账；失败/原料不足不加经验）。
    /// </summary>
    public CraftedGood? Practice(
        Recipe recipe, HeritageTradition tradition, Qi inputQi, SkillSet skills, long tick = 0)
    {
        var kind = recipe.Kind == CraftKind.Alchemy ? SkillKind.Alchemy : SkillKind.Talisman;
        var good = ProcessWithSkill(recipe, tradition, inputQi, skills.Level(kind), tick);
        if (good != null) skills.AddXp(kind, good.ProductQi.Strands);
        return good;
    }

    /// <summary>
    /// 售予坊市：库存灵石支付（不足整笔拒收——不凭空生石）；成品蕴灵全额入坊市粮仓。
    /// 返回成交灵石枚数；知识本身不入账。
    /// </summary>
    public int Sell(CraftedGood good, Market market, Cultivator seller, long tick = 0, long sealedQi = 100)
    {
        var price = good.Recipe.StonePrice;
        if (price <= 0 || market.StoneStock < price) return 0;
        market.PayStones(price);
        seller.ReceiveStones(price);
        market.ReceiveGranary(good.ProductQi);
        _ledger.RecordTransfer(tick, good.Recipe.Name, "坊市粮仓", good.ProductQi);
        _ledger.RecordTransfer(tick, "坊市灵石库存", seller.LedgerName + "（售货）", Qi.Of((long)price * sealedQi));
        return price;
    }
}
