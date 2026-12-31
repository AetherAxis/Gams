using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Gams.CsGame.Content;

/// <summary>
/// 内容包门面（游戏侧唯一入口——UI 只读这里，不直触 QiCycle.ContentPack）：
/// 内容即正本（content/*.yaml）——游戏加载的就是实验室与 wiki 同读的那一份，
/// 加一味＝改包一处，游戏与实验室与 wiki 同步生效（wiki 退休的前置条件）。
/// 惰性读取；GameConfig 允许指定 content 目录（打包后可走旁路）。
/// </summary>
public static class GameContent
{
    private static string? _rootOverride;

    /// <summary>世界百科同款数据门面：货品/配方/物种/境界/诀——五包全量。</summary>
    public static IReadOnlyList<GoodRow> Goods => GoodsRows.Value;
    public static IReadOnlyList<RecipeRow> Recipes => RecipeRows.Value;
    public static IReadOnlyList<SpeciesRow> Species => SpeciesRows.Value;
    public static IReadOnlyList<SpeciesRow> Flora => FloraRows.Value;
    public static IReadOnlyList<SpeciesRow> Fauna => FaunaRows.Value;
    public static IReadOnlyList<SpeciesRow> Crops => CropRows.Value;
    public static IReadOnlyList<SpeciesRow> Livestock => LivestockRows.Value;
    public static IReadOnlyList<RealmRow> Realms => RealmRows.Value;
    public static IReadOnlyList<FutureRealmRow> FutureRealms => FutureRealmRows.Value;
    public static IReadOnlyList<GradeRow> Grades => GradeRows.Value;
    public static IReadOnlyList<SpiritRootRow> SpiritRoots => RootRows.Value;
    public static IReadOnlyList<ManualRow> Manuals => ManualRows.Value;
    public static double LadderGrowth => QiCycle.Content.ContentPack.Realms.Ladder.Growth;

    /// <summary>按名称查货品行（目录页跳详情用）。</summary>
    public static GoodRow? Good(string name) => Goods.FirstOrDefault(g => g.Name == name);

    /// <summary>按名称查配方（丹方/器谱/阵谱/符谱）。</summary>
    public static RecipeRow? RecipeOf(string product) => Recipes.FirstOrDefault(r => r.Product == product);

    /// <summary>成品溢价（%）：丹统一 50%，器/符/阵按品阶 70/90/120/160。</summary>
    public static int MarkupOf(GoodRow g)
    {
        if (g.Kind != "processed") return 0;
        if (g.Craft == "alchemy" || g.Family == "丹药") return 50;
        if (QiCycle.Domain.Wilds.CraftCatalog.Of(g.Name) is { } recipe)
            return QiCycle.Domain.Wilds.CraftCatalog.MarkupPercent(recipe.Grade);
        return g.Grade <= 1 ? 70 : g.Grade == 2 ? 90 : g.Grade == 3 ? 120 : 160;
    }

    /// <summary>成品价（石）——丹 50% 溢价；器/符/阵按品阶溢价；原料＝含灵气平价。</summary>
    public static long PriceOf(GoodRow g)
    {
        if (g.Kind != "processed") return g.Qi;
        if (g.Craft == "alchemy" || g.Family == "丹药")
            return (long)Math.Round(g.Qi * 1.5, MidpointRounding.ToEven);
        var markup = MarkupOf(g);
        return (long)Math.Round(g.Qi * (100 + markup) / 100.0, MidpointRounding.ToEven);
    }

    // ── 行模型（UI 友好——每行都是「百科一节」的扁平化；来源标 QiCycle.ContentPack）──

    /// <summary>货品一行（附录A/货品目录页）：名/单位/含灵/品阶/部类/族/来源/产地/注/价注/工艺归属/丹药角色/段位。</summary>
    public sealed record GoodRow(
        string Name, string Unit, long Qi, int Grade, string Kind, string Family,
        string Source, string Origin, string Note, string PriceNote,
        string Craft = "", string PillRole = "", int Tier = 0);

    /// <summary>配方一味料：品种×单位＋该味含灵气合计。</summary>
    public sealed record IngredientRow(string Crop, long Units, long Qi);

    /// <summary>配方一行（附录B/丹方器谱页）：品名/艺门/品阶/用料/掌握败数/两套口径/对口/分类/工艺归属/详注/料表。</summary>
    public sealed record RecipeRow(
        string Product, string Craft, int Grade, string Ingredients, int Mastery, string Note,
        string Target = "", string Kind = "craft", string CraftKind = "",
        string Detail = "", IReadOnlyList<IngredientRow>? IngredientList = null);

    /// <summary>一条分解掉落（含该味含灵气合计，概率位不计合计数）。</summary>
    public sealed record DropRow(string Crop, long Units, bool Chance, long Qi);

    /// <summary>物种一行（生态页/物种表）：名/品阶/生境/角色/掉落文字＋通名/蕴灵/状态/掉落表。</summary>
    public sealed record SpeciesRow(
        string Name, string Grade, string Habitat, string Role, string Drops,
        string Alias = "", string Qi = "", string Status = "",
        IReadOnlyList<DropRow>? DropList = null);

    /// <summary>境界一行（修炼页）：名/层数/需求基数/采速/成数/延寿/门参数（＋层名与门原始字段）。</summary>
    public sealed record RealmRow(
        string Name, int Layers, long Base, long HarvestRate, double BreakChance,
        long BonusLifeYears, int LifespanYears, string GateSummary, string StageSummary,
        IReadOnlyList<string>? LayerNames = null, string GatePill = "",
        IReadOnlyList<int>? GateWindow = null, double GateChance = 0, int GateAttempts = 0,
        int GateCooldownYears = 0, double GateTauYears = 0, double GateFailDissipate = 0,
        IReadOnlyList<StageRow>? StageList = null);

    /// <summary>层段一行（道途页用）：入层范围（1 起）＋对口来源＋子门丹（无则空）。</summary>
    public sealed record StageRow(int FromEnter, int ToEnter, IReadOnlyList<string> Sources, string SubGatePill);

    /// <summary>未来放出境界（寿元预置，未入局）。</summary>
    public sealed record FutureRealmRow(string Name, int LifespanYears, string GatePill, string Note);

    /// <summary>品阶一行（三品总表）：阶名/倍数/三系上限。</summary>
    public sealed record GradeRow(string Grade, string Mult, long Plant, long Rice, long Fish);

    /// <summary>灵根一行：名/倍率/权重。</summary>
    public sealed record SpiritRootRow(string Name, double Mult, int Weight);

    /// <summary>诀一行（功法与技艺页，现为空册）。</summary>
    public sealed record ManualRow(string Id, string Name, string Pain, string Discoverer, string Effect);

    // ── 惰性装配（ QiCycle.ContentPack 一读一配）──

    private static readonly Lazy<IReadOnlyList<GoodRow>> GoodsRows = new(() =>
        QiCycle.Content.ContentPack.Goods.Goods.Select(g => new GoodRow(
            g.Name, g.Unit, g.Qi, g.Grade, g.Kind, g.Family,
            g.Source ?? "", g.Origin ?? "", g.Note ?? "",
            g.Kind == "processed" ? PriceNoteOf(g.Name, g.Qi, g.Grade) : "平价＝含灵气",
            g.Craft ?? "", g.PillRole ?? "", g.Tier)).ToArray());

    private static readonly Lazy<IReadOnlyList<RecipeRow>> RecipeRows = new(() =>
    {
        var goodsByProduct = QiCycle.Content.ContentPack.Goods.Goods.ToDictionary(g => g.Name, g => g);
        string CraftKindOf(string product)
            => goodsByProduct.TryGetValue(product, out var good) ? (good.Craft ?? "artifact") : "artifact";

        var pills = QiCycle.Content.ContentPack.Recipes.Pills.Select(p => new RecipeRow(
            p.Product, "丹房", p.Grade, IngredientsText(p.Ingredients),
            p.Mastery, "合炼守恒——成品含灵气＝各料之和",
            p.Target ?? "", "pills", "alchemy", p.Note ?? "",
            IngredientRows(p.Ingredients)));

        var crafts = QiCycle.Content.ContentPack.Recipes.Crafts.Select(c =>
        {
            var craftKind = CraftKindOf(c.Product);
            var kind = QiCycle.Domain.Wilds.CraftCatalog.IsTalisman(c.Product) ? "talismans"
                : craftKind == "formation" ? "formations" : "crafts";
            return new RecipeRow(c.Product, CraftLabel(c), c.Grade, IngredientsText(c.Ingredients),
                c.Mastery, QiCycle.Domain.Wilds.CraftCatalog.IsTalisman(c.Product)
                    ? "绘符引灵——方上不记料，符含灵气＝引灵"
                    : "合炼守恒——成品含灵气＝各料之和",
                "", kind, craftKind, c.Note ?? "", IngredientRows(c.Ingredients));
        });

        return pills.Concat(crafts).ToArray();
    });

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> FloraRows = new(() =>
        QiCycle.Content.ContentPack.Ecology.Flora.Select(f => SpeciesOf(f)).ToArray());

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> FaunaRows = new(() =>
        QiCycle.Content.ContentPack.Ecology.Fauna.Select(f => SpeciesOf(f)).ToArray());

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> CropRows = new(() =>
        QiCycle.Content.ContentPack.Ecology.Crops.Select(c => new SpeciesRow(
            c.Name, c.Grade ?? "", c.Habitat ?? "", c.Role ?? "", "",
            c.Alias ?? "", c.Qi ?? "", c.Status ?? "")).ToArray());

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> LivestockRows = new(() =>
        QiCycle.Content.ContentPack.Ecology.Livestock.Select(f => SpeciesOf(f)).ToArray());

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> SpeciesRows = new(() =>
        FaunaRows.Value.Concat(CropRows.Value).ToArray());

    private static readonly Lazy<IReadOnlyList<RealmRow>> RealmRows = new(() =>
        QiCycle.Content.ContentPack.Realms.Realms.Select(r => new RealmRow(
            r.Name, r.LayerNames.Count, r.Base, r.HarvestRate, r.BreakChance,
            r.BonusLifeYears, r.LifespanYears,
            r.Gate is null ? "—（封顶无门）" : $"门丹 {r.Gate.Pill}·窗 {r.Gate.WindowYears?[0]}~{r.Gate.WindowYears?[1]} 岁·成数 {r.Gate.Chance:P0}·限 {r.Gate.Attempts} 次",
            StagesText(r.Stages),
            r.LayerNames.ToArray(),
            r.Gate?.Pill ?? "",
            r.Gate?.WindowYears?.ToArray(),
            r.Gate?.Chance ?? 0,
            r.Gate?.Attempts ?? 0,
            r.Gate?.CooldownYears ?? 0,
            r.Gate?.TauYears ?? 0,
            r.Gate?.FailDissipate ?? 0,
            r.Stages.Select(s => new StageRow(
                s.FromEnter, s.ToEnter, s.Sources.ToArray(),
                s.SubGate?.Pill ?? "")).ToArray())).ToArray());

    private static readonly Lazy<IReadOnlyList<FutureRealmRow>> FutureRealmRows = new(() =>
        QiCycle.Content.ContentPack.Realms.FutureRealms
            .Select(r => new FutureRealmRow(r.Name, r.LifespanYears, r.GatePill ?? "—", r.Note ?? "")).ToArray());

    private static readonly Lazy<IReadOnlyList<GradeRow>> GradeRows = new(() =>
        QiCycle.Content.ContentPack.Realms.GradeCaps is { } caps
            ? caps.Select(c => new GradeRow(c.Grade, c.Mult, c.Plant, c.Rice, c.Fish)).ToArray()
            : Array.Empty<GradeRow>());

    private static readonly Lazy<IReadOnlyList<SpiritRootRow>> RootRows = new(() =>
        QiCycle.Content.ContentPack.Realms.SpiritRoots
            .Select(r => new SpiritRootRow(r.Name, r.Mult, r.Weight)).ToArray());

    private static readonly Lazy<IReadOnlyList<ManualRow>> ManualRows = new(() =>
        QiCycle.Content.ContentPack.Manuals.Manuals
            .Select(m => new ManualRow(m.Id, m.Name, m.Pain ?? "", m.Discoverer ?? "", m.Effect ?? "")).ToArray());

    // ── 小工 ──

    private static SpeciesRow SpeciesOf(QiCycle.Content.PackSpecies f)
    {
        var dropRows = f.Drops?.Select(d => new DropRow(
            d.Crop, d.Units, d.Chance,
            (Good(d.Crop)?.Qi ?? 0) * d.Units)).ToArray();
        return new SpeciesRow(
            f.Name ?? f.Id ?? "", f.Grade ?? "凡品", f.Habitat ?? "", f.Role ?? "",
            DropsText(f), f.Alias ?? "", f.Qi ?? "", f.Status ?? "", dropRows);
    }

    private static IReadOnlyList<IngredientRow> IngredientRows(IReadOnlyList<QiCycle.Content.PackIngredient> list)
        => list.Select(i => new IngredientRow(i.Crop, i.Units, (Good(i.Crop)?.Qi ?? 0) * i.Units)).ToArray();

    private static string IngredientsText(IReadOnlyList<QiCycle.Content.PackIngredient> list)
        => string.Join("＋", list.Select(i => $"{i.Crop}×{i.Units}"));

    private static string CraftLabel(QiCycle.Content.PackCraft c)
        => QiCycle.Domain.Wilds.ArrayRules.IsArray(c.Product) ? "阵坊"
            : QiCycle.Domain.Wilds.CraftCatalog.IsTalisman(c.Product) ? "绘符"
            : "器坊";

    private static string DropsText(QiCycle.Content.PackSpecies f)
    {
        if (f.Drops is not { Count: > 0 }) return "";
        return "分解：" + string.Join("、", f.Drops.Select(d =>
            d.Chance ? $"{d.Crop}×{d.Units}（概率）" : $"{d.Crop}×{d.Units}"));
    }

    private static string StagesText(IReadOnlyList<QiCycle.Content.PackStage> stages)
        => stages.Count == 0 ? "—（层段不限）"
            : string.Join("；", stages.Select(s =>
                $"入 {s.FromEnter}~{s.ToEnter} 层：{string.Join("/", s.Sources)}"));

    /// <summary>成品价注（品阶溢价 70/90/120/160%、丹 50%——与 QiCycle 定价同律）。</summary>
    private static string PriceNoteOf(string product, long qi, int grade)
        => QiCycle.Domain.Wilds.CraftCatalog.Of(product) is { } recipe
            ? $"{QiCycle.Domain.Wilds.CraftCatalog.PriceOf(recipe, qi)} 石（含灵气 {qi}·{QiCycle.Domain.Wilds.CraftCatalog.MarkupPercent(recipe.Grade)}% 溢价）"
            : $"{(int)Math.Round(qi * 1.5)} 石（丹溢价 50%）";
}
