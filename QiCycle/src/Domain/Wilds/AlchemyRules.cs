/// <summary>
namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;


/// <summary>丹方的一味料：品种 + 几单位（按该品种自己的单位计：束/份/枚）。</summary>
public sealed record PillIngredient(string Crop, long Units);

/// <summary>
/// 炼制【丹房 · 丹谱】规则参数——**配方数据自内容包读（content/recipes.yaml·pills，2026-12-25 架构拍板）**：
/// 加一方＝recipes.yaml 加一条＋跑测试；拍板流水见 YAML 头注。
/// 本 record 只持**角色绑定**（哪个层段角色是哪味丹——规则侧配置，值须与包内 product 名一致，
/// 由 StageWikiSyncTests 一致性测试校验）与定价参数。丹房九方：辟谷丹（口粮）＋凝元/固元（层段）
/// ＋筑基/九转金丹（门丹）＋培元丹（筑基期）＋引气丹（开脉）＋玄元丹（金丹期）＋补气丹（补气配符）。
/// 合炼守恒：丹蕴灵＝各味「单位数×单位含灵气」之和（加工不增不减——丹是包装，附加值在形态不在灵气）；
/// 丹价：蕴灵平价折石 × (1＋<see cref="PillMarkupPercent"/>)——高附加值（溢价默认 50%）。
/// </summary>
public sealed record AlchemyRules(
    string IgnitionPillName = "引气丹",  // 开脉丹（十拍：吐纳诀废止——修行之门；吃下即开脉）
    string RationPillName = "辟谷丹",
    string Tier1PillName = "凝元丹",
    string Tier2PillName = "固元丹",
    string FoundationPillName = "筑基丹",
    string FoundationLayerPillName = "培元丹",
    string CorePillName = "九转金丹",
    string QiReplenishPillName = "补气丹",  // 补气丹（绘符再拍：一符引灵 850＝一丹补气 850；全额补气不受层段折扣）
    int PillMarkupPercent = 50,
    int StoneSealedQi = 1)
{
    public static AlchemyRules Standard => new();

    /// <summary>丹方用料（按品种单位，自 content/recipes.yaml·pills 按 product 名查）；无此丹方返回空表。</summary>
    public IReadOnlyList<PillIngredient> IngredientsOf(string pillName)
        => ContentPack.Recipes.Pills
            .FirstOrDefault(p => p.Product == pillName)?.Ingredients
            .Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()
           ?? Array.Empty<PillIngredient>();
}

