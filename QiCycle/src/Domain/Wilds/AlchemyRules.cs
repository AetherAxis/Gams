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
/// **丹名统一配置（2026-12-26 拍板「把丹名收进一个统一配置，改一处全生效」）**：
/// 八个角色绑定**自内容包 pillRole 派生**（goods.yaml·pillRole 字段即唯一正本——
/// ignition/ration/stage+层级/gate/supplement 各就各位），改 goods.yaml 里一味丹的 name，
/// realms.yaml stages、recipes.yaml、代码全部自动跟随（pillRole 查名，不再写字面量）。
/// 查名律：<see cref="NameOf"/>——pillRole 唯一对应一味的（ignition/ration/gate/supplement）直接取；
/// stage 多味（炼气中/后期、筑基期、金丹期各有各的层丹）按境取（<see cref="LayerPillFor"/> 已有）。
/// 合炼守恒：丹蕴灵＝各味「单位数×单位含灵气」之和（加工不增不减——丹是包装，附加值在形态不在灵气）；
/// 丹价：蕴灵平价折灵晶 × (1＋<see cref="PillMarkupPercent"/>)——高附加值（溢价默认 50%）。
/// </summary>
public sealed record AlchemyRules(
    int PillMarkupPercent = 50,
    int StoneSealedQi = 1)
{
    public static AlchemyRules Standard => new();

    /// <summary>按 pillRole 取丹名（goods.yaml 唯一正本——改一处全生效；缺味抛·宁响勿静默）。</summary>
    public static string NameOf(string pillRole)
    {
        var pill = ContentPack.Goods.Goods.FirstOrDefault(g => g.PillRole == pillRole)
            ?? throw new InvalidOperationException($"goods.yaml 缺 pillRole={pillRole} 的丹药（丹名统一配置查无此味）");
        return pill.Name;
    }

    // ── 八角色绑定（旧字段名保留为只读属性——调用方零改动；值全部改走包查名）──

    /// <summary>开脉丹（十拍：吐纳诀废止——修行之门；吃下即开脉）。</summary>
    public string IgnitionPillName => NameOf("ignition");
    /// <summary>口粮丹（练气 1~3 层对口四味之一）。</summary>
    public string RationPillName => NameOf("ration");
    /// <summary>门丹按境取（炼气→筑基门·筑基→金丹门——一境一门）。</summary>
    public string GatePillNameOf(int realmIndex)
        => ContentPack.Realm(RealmIdOf(realmIndex)).Gate?.Pill
           ?? throw new InvalidOperationException($"境 {realmIndex} 无门（封顶境不取门丹）");
    /// <summary>补气丹（绘符再拍：一符引灵＝一丹补气；全额补气不受层段折扣）。</summary>
    public string QiReplenishPillName => NameOf("supplement");

    /// <summary>是否补气丹族（pillRole=supplement 派生——补气丹/回灵丹皆全额补自身随身灵气、不受层段折扣）。</summary>
    public static bool IsReplenishPill(string pillName)
        => ContentPack.Goods.Goods.Any(g => g.Name == pillName && g.PillRole == "supplement");

    /// <summary>补气丹族全谱（pillRole=supplement 派生——按蕴灵升序：补气丹 850 / 回灵丹 1500；改包即跟随）。</summary>
    public static IReadOnlyList<GoodUnit> ReplenishPills
        => ContentPack.Goods.Goods
            .Where(g => g.PillRole == "supplement")
            .Select(g => GoodCatalog.Of(g.Name))
            .OrderBy(u => u.QiPerUnit).ToArray();

    /// <summary>层段丹按境按层查名（CultivationRules.LayerPillFor 的公开转发——测试用）。</summary>
    public string? LayerPillForPublic(int realmIndex, int layer)
        => CultivationRules.Standard.LayerPillFor(realmIndex, layer);

    // ── 层段/门丹命名（pillRole stage/gate 派生·按包内境界序查——加境改包即跟随）──

    /// <summary>炼气中期层丹（T2 段——包内 stage fromEnter 4~6 的单源）。</summary>
    public string Tier1Pill => CultivationRules.Standard.LayerPillFor(0, 3)
        ?? throw new InvalidOperationException("包内炼气中期无层段（stage 4~6 缺单源层丹）");
    /// <summary>炼气后期层丹（T3 段——stage 7~9）。</summary>
    public string Tier2Pill => CultivationRules.Standard.LayerPillFor(0, 6)
        ?? throw new InvalidOperationException("包内炼气后期无层段（stage 7~9 缺单源层丹）");
    /// <summary>筑基期层丹（T4 段——foundation stage 2~3）。</summary>
    public string FoundationLayerPill => CultivationRules.Standard.LayerPillFor(1, 0)
        ?? throw new InvalidOperationException("包内筑基期无层段（stage 2~3 缺单源层丹）");
    /// <summary>金丹期层丹（T5 段——core stage 2~3）。</summary>
    public string CoreLayerPill => CultivationRules.Standard.LayerPillFor(2, 0)
        ?? throw new InvalidOperationException("包内金丹期无层段（stage 2~3 缺单源层丹）");
    /// <summary>筑基门丹（qi_refining gate·T3 段）。</summary>
    public string FoundationGatePill => GatePillNameOf(0);
    /// <summary>金丹门丹（foundation gate·T4 段）。</summary>
    public string CoreGatePill => GatePillNameOf(1);

    /// <summary>
    /// 炼体族全谱（pillRole=quench 派生——血气丹＋炼体丹T1~T4·改包即跟随）：
    /// 半档数自名字尾号解析（炼体丹Tn=2n 半档·血气丹=1 半档）；名字无尾号则 1（血气丹例）。
    /// </summary>
    public static IReadOnlyList<(string Name, int HalfTiers)> LianTiFamily =>
        ContentPack.Goods.Goods
            .Where(g => g.PillRole == "quench")
            .Select(g =>
            {
                var tail = g.Name.StartsWith("炼体丹T", StringComparison.Ordinal)
                    ? g.Name["炼体丹T".Length..] : "";
                var half = int.TryParse(tail, out var t) && t > 0 ? t * 2 : 1;
                return (g.Name, HalfTiers: half);
            })
            .OrderByDescending(x => x.HalfTiers).ToArray();

    /// <summary>血气丹（凡人过渡丹·2026-12-28 拍板重定位「让血气丹过渡一下」——引气丹前站）：
    /// quench 族半档引子（半档 1·名不带尾号）——自族谱取半档 1 者，不靠文件序不写死名。</summary>
    public static string BloodQiPillName
    {
        get
        {
            var hit = LianTiFamily.FirstOrDefault(q => q.HalfTiers == 1);
            return hit.Name
                ?? throw new InvalidOperationException("goods.yaml 缺 pillRole=quench 半档引子丹（血气丹·凡人过渡）");
        }
    }

    /// <summary>炉制参数（2026-12-28 拍板「一份材料可以不止一颗丹药啊，正常不是10颗吗。加一个成丹率」）：
    /// batch＝一炉满成颗数（默认 1＝一料一丹）、yield＝成丹率 %（默认 100＝必成）——自包派生改包即跟随。</summary>
    public static (int Batch, int Yield) BatchOf(string pillName)
    {
        var pill = ContentPack.Recipes.Pills.FirstOrDefault(p => p.Product == pillName);
        return (pill?.Batch ?? 1, pill?.Yield ?? 100);
    }

    /// <summary>境位 → 包境 id（CultivationRules.RealmAt 的公开版——按序号查包境）。</summary>
    private static string RealmIdOf(int realmIndex)
        => ContentPack.Realms.Realms[realmIndex].Id;

    /// <summary>丹方用料（按品种单位，自 content/recipes.yaml·pills 按 product 名查）；无此丹方返回空表。</summary>
    public IReadOnlyList<PillIngredient> IngredientsOf(string pillName)
        => ContentPack.Recipes.Pills
            .FirstOrDefault(p => p.Product == pillName)?.Ingredients
            .Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()
           ?? Array.Empty<PillIngredient>();

    /// <summary>某丹的主料（配方第一味——囤料律/大宗料口·改配方即跟随；无方返回空）。</summary>
    public static string MainCropOf(string pillName)
        => ContentPack.Recipes.Pills
            .FirstOrDefault(p => p.Product == pillName)?.Ingredients.FirstOrDefault()?.Crop ?? "";

    /// <summary>某丹的主料单位数（配方第一味 units——囤料量·改配方即跟随）。</summary>
    public static long MainUnitsOf(string pillName)
        => ContentPack.Recipes.Pills
            .FirstOrDefault(p => p.Product == pillName)?.Ingredients.FirstOrDefault()?.Units ?? 0;
}

