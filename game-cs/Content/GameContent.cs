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
    public static IReadOnlyList<RealmRow> Realms => RealmRows.Value;
    public static IReadOnlyList<GradeRow> Grades => GradeRows.Value;
    public static IReadOnlyList<SpiritRootRow> SpiritRoots => RootRows.Value;

    /// <summary>按 id 查货品行（目录页跳详情用）。</summary>
    public static GoodRow? Good(string name) => Goods.FirstOrDefault(g => g.Name == name);

    // ── 行模型（UI 友好——每行都是「百科一节」的扁平化；来源标 QiCycle.ContentPack）──

    /// <summary>货品一行（附录A/货品目录页）：名/单位/含灵/品阶/部类/族/来源/产地/注。</summary>
    public sealed record GoodRow(
        string Name, string Unit, long Qi, int Grade, string Kind, string Family,
        string Source, string Origin, string Note, string PriceNote);

    /// <summary>配方一行（附录B/丹方器谱页）：品名/艺门/品阶/用料/掌握败数/两套口径。</summary>
    public sealed record RecipeRow(
        string Product, string Craft, int Grade, string Ingredients, int Mastery, string Note);

    /// <summary>物种一行（生态页）：名/品阶/生境/角色/掉落。</summary>
    public sealed record SpeciesRow(
        string Name, string Grade, string Habitat, string Role, string Drops);

    /// <summary>境界一行（修炼页）：名/层数/需求基数/采速/成数/延寿/门参数。</summary>
    public sealed record RealmRow(
        string Name, int Layers, long Base, long HarvestRate, double BreakChance,
        long BonusLifeYears, int LifespanYears, string GateSummary, string StageSummary);

    /// <summary>品阶一行（三品总表）：阶名/倍数/三系上限。</summary>
    public sealed record GradeRow(string Grade, string Mult, long Plant, long Rice, long Fish);

    /// <summary>灵根一行：名/倍率/权重。</summary>
    public sealed record SpiritRootRow(string Name, double Mult, int Weight);

    // ── 惰性装配（ QiCycle.ContentPack 一读一配）──

    private static readonly Lazy<IReadOnlyList<GoodRow>> GoodsRows = new(() =>
        QiCycle.Content.ContentPack.Goods.Goods.Select(g => new GoodRow(
            g.Name, g.Unit, g.Qi, g.Grade, g.Kind, g.Family,
            g.Source ?? "", g.Origin ?? "", g.Note ?? "",
            g.Kind == "processed" ? PriceNoteOf(g.Name, g.Qi, g.Grade) : "平价＝含灵气")).ToArray());

    private static readonly Lazy<IReadOnlyList<RecipeRow>> RecipeRows = new(() =>
        QiCycle.Content.ContentPack.Recipes.Pills
            .Select(p => new RecipeRow(p.Product, "丹房", p.Grade, IngredientsText(p.Ingredients),
                p.Mastery, "合炼守恒——成品含灵气＝各料之和"))
            .Concat(QiCycle.Content.ContentPack.Recipes.Crafts
            .Select(c => new RecipeRow(c.Product, CraftLabel(c), c.Grade, IngredientsText(c.Ingredients),
                c.Mastery, QiCycle.Domain.Wilds.CraftCatalog.IsTalisman(c.Product)
                    ? "绘符引灵——方上不记料，符含灵气＝引灵"
                    : "合炼守恒——成品含灵气＝各料之和")))
            .ToArray());

    private static readonly Lazy<IReadOnlyList<SpeciesRow>> SpeciesRows = new(() =>
        QiCycle.Content.ContentPack.Ecology.Fauna.Select(f => new SpeciesRow(
            f.Name ?? f.Id ?? "", f.Grade ?? "凡品", "", "",
            DropsText(f))).ToArray()
        .Concat(QiCycle.Content.ContentPack.Ecology.Crops.Select(c => new SpeciesRow(
            c.Name, "", "灵田（培育作物）", "", ""))).ToArray());

    private static readonly Lazy<IReadOnlyList<RealmRow>> RealmRows = new(() =>
        QiCycle.Content.ContentPack.Realms.Realms.Select(r => new RealmRow(
            r.Name, r.LayerNames.Count, r.Base, r.HarvestRate, r.BreakChance,
            r.BonusLifeYears, r.LifespanYears,
            r.Gate is null ? "—（封顶无门）" : $"门丹 {r.Gate.Pill}·窗 {r.Gate.WindowYears?[0]}~{r.Gate.WindowYears?[1]} 岁·成数 {r.Gate.Chance:P0}·限 {r.Gate.Attempts} 次",
            StagesText(r.Stages))).ToArray());

    private static readonly Lazy<IReadOnlyList<GradeRow>> GradeRows = new(() =>
        QiCycle.Content.ContentPack.Realms.GradeCaps is { } caps
            ? caps.Select(c => new GradeRow(c.Grade, c.Mult, c.Plant, c.Rice, c.Fish)).ToArray()
            : Array.Empty<GradeRow>());

    private static readonly Lazy<IReadOnlyList<SpiritRootRow>> RootRows = new(() =>
        QiCycle.Content.ContentPack.Realms.SpiritRoots
            .Select(r => new SpiritRootRow(r.Name, r.Mult, r.Weight)).ToArray());

    // ── 小工 ──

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
