using System.Text;
using System.Text.RegularExpressions;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 代码 ↔ Wiki 同步守卫（2026-12-25：「未来我想代码变更和wiki同步」）：
///   • wiki/.vitepress/theme/data/*.ts 是站内唯一数据源（手写镜像）；
///   • 本组测试把它的货品表、丹方/器谱、功法名逐项对照 C# 真源（GoodCatalog / AlchemyRules /
///     CraftCatalog / EmergenceCatalog）——任何一边单改（品种、单位、含灵气、品阶、用料、方名）
///     都会在 dotnet test 当场变红，逼着「改 C# 必须同步改 wiki 数据表」；
///   • 只对照数据（可机检部分），页面正文的「为什么」仍以 DESIGN.md 唯一规格源为准。
/// </summary>
public class StageWikiSyncTests
{
    private static readonly string DataDir = FindWikiDataDir();

    private static string FindWikiDataDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "wiki", ".vitepress", "theme", "data");
            if (File.Exists(Path.Combine(candidate, "goods.ts"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("找不到 wiki/.vitepress/theme/data（测试须在仓库内运行）");
    }

    [Fact]
    public void Wiki数据_货品镜像与GoodCatalog一致()
    {
        var objects = TopLevelObjects(StripComments(File.ReadAllText(Path.Combine(DataDir, "goods.ts"))), "export const goods");
        var wiki = objects.Select(o => new GoodRow(
            Str(o, "name"), Str(o, "unit"), Long(o, "qi"), (int)Long(o, "grade"),
            Str(o, "kind"), Str(o, "family"))).OrderBy(g => g.Name).ToList();
        var code = GoodCatalog.All.Where(u => u != GoodCatalog.Misc)
            .Select(u => new GoodRow(u.Crop, u.Unit, u.QiPerUnit, u.Grade,
                u.Kind == GoodKind.Raw ? "raw" : "processed", u.Family))
            .OrderBy(g => g.Name).ToList();

        Assert.Equal(33, wiki.Count); // wiki 目录 33 味（原料 19＋成品 14；杂货是青芜市籍不入目录）
        Assert.Equal(code, wiki);
    }

    [Fact]
    public void Wiki数据_丹方器谱功法镜像与规则目录一致()
    {
        var text = StripComments(File.ReadAllText(Path.Combine(DataDir, "recipes.ts")));

        // 丹方六方：AlchemyRules ↔ wiki pillRecipes
        var alchemy = AlchemyRules.Standard;
        var pillNames = new[]
        {
            alchemy.RationPillName, alchemy.Tier1PillName, alchemy.Tier2PillName,
            alchemy.FoundationPillName, alchemy.FoundationLayerPillName, alchemy.CorePillName,
        };
        var codePills = pillNames.Select(n => new RecipeRow(
                n, GoodCatalog.Of(n).Grade, "pill",
                alchemy.IngredientsOf(n).Select(i => (i.Crop, i.Units)).ToArray()))
            .OrderBy(r => r.Product).ToList();
        var wikiPills = TopLevelObjects(text, "export const pillRecipes").Select(o => new RecipeRow(
                Str(o, "product"), (int)Long(o, "grade"), "pill",
                Ingredients(o).ToArray()))
            .OrderBy(r => r.Product).ToList();
        Assert.Equal(6, wikiPills.Count);
        Assert.Equal(codePills, wikiPills);

        // 百工器谱八方：CraftCatalog ↔ wiki craftRecipes（灵符 kind＝talisman，其余 craft）
        var codeCrafts = CraftCatalog.All.Select(r => new RecipeRow(
                r.Product, r.Grade, CraftCatalog.IsTalisman(r.Product) ? "talisman" : "craft",
                r.Ingredients.Select(i => (i.Crop, i.Units)).ToArray()))
            .OrderBy(r => r.Product).ToList();
        var wikiCrafts = TopLevelObjects(text, "export const craftRecipes").Select(o => new RecipeRow(
                Str(o, "product"), (int)Long(o, "grade"), Str(o, "kind"),
                Ingredients(o).ToArray()))
            .OrderBy(r => r.Product).ToList();
        Assert.Equal(8, wikiCrafts.Count);
        Assert.Equal(codeCrafts, wikiCrafts);

        // 涌·一七诀名：EmergenceCatalog ↔ wiki manuals
        var manuals = TopLevelObjects(StripComments(File.ReadAllText(Path.Combine(DataDir, "manuals.ts"))), "export const manuals")
            .Select(o => Str(o, "name")).OrderBy(n => n).ToList();
        var codeManuals = new[]
        {
            EmergenceCatalog.BreathingManual, EmergenceCatalog.SpiritGatherArrayManual,
            EmergenceCatalog.MineGuardArray, EmergenceCatalog.SmithingManual,
            EmergenceCatalog.Tier1PillRecipe, EmergenceCatalog.CorePillRecipe,
            EmergenceCatalog.GhostManualName,
        }.OrderBy(n => n).ToList();
        Assert.Equal(7, manuals.Count);
        Assert.Equal(codeManuals, manuals);

        // 具名妖兽自动分解掉落表：BeastCatalog.Named ↔ wiki ecology.ts fauna（荒狼/火狐/蛟龙）
        var ecology = StripComments(File.ReadAllText(Path.Combine(DataDir, "ecology.ts")));
        var codeBeasts = BeastCatalog.Named
            .Select(b => new BeastRow(b.Name, b.Grade, b.Drops.Select(d => (d.Crop, d.Units, d.Chance)).ToArray()))
            .OrderBy(b => b.Name).ToList();
        var wikiBeasts = TopLevelObjects(ecology, "export const fauna")
            .Where(o => Regex.IsMatch(o, @"\bdrops:\s*\["))
            .Select(o => new BeastRow(Str(o, "name"), Str(o, "grade"), Drops(o).ToArray()))
            .OrderBy(b => b.Name).ToList();
        Assert.Equal(3, wikiBeasts.Count);
        Assert.Equal(codeBeasts, wikiBeasts);
        // 蕴灵守恒：非概率掉落合计＝兽躯蕴灵——荒狼 200 / 火狐 800 / 蛟龙 1400
        Assert.Equal(new long[] { 200, 800, 1400 }, BeastCatalog.Named.Select(BeastCatalog.QiOf).ToArray());
    }

    [Fact]
    public void Wiki数据_境界寿元镜像与CultivationRules一致()
    {
        var text = StripComments(File.ReadAllText(Path.Combine(DataDir, "realms.ts")));
        var rules = CultivationRules.Standard;
        var wiki = TopLevelObjects(text, "export const realms")
            .Select(o => (Name: Str(o, "name"), Years: Long(o, "lifespanYears")))
            .OrderBy(r => r.Name).ToList();
        var code = new[]
        {
            (Name: "炼气", Years: 960L / rules.TicksPerYear), // 凡人寿元 80 年
            (Name: "筑基", Years: rules.FoundationLifespanTicks / rules.TicksPerYear),
            (Name: "金丹", Years: rules.CoreLifespanTicks / rules.TicksPerYear),
        }.OrderBy(r => r.Name).ToList();
        Assert.Equal(code, wiki);

        // 未来第四境·元婴 1000 年（未入局，寿元预置）也须两边一致
        var future = TopLevelObjects(text, "export const futureRealms")
            .Select(o => (Name: Str(o, "name"), Years: Long(o, "lifespanYears"))).ToList();
        Assert.Equal(new[] { ("元婴", rules.NascentSoulLifespanTicks / rules.TicksPerYear) }, future);
    }

    private sealed record GoodRow(string Name, string Unit, long Qi, int Grade, string Kind, string Family);

    private sealed record BeastRow(string Name, string Grade, (string Crop, int Units, bool Chance)[] Drops)
    {
        public bool Equals(BeastRow? other)
            => other != null && Name == other.Name && Grade == other.Grade && Drops.SequenceEqual(other.Drops);

        public override int GetHashCode() => HashCode.Combine(Name, Grade, Drops.Length);
    }

    /// <summary>解析 ecology.ts 某物种对象的 drops 数组：{ crop: '…', units: N }（chance: true 为概率位）。</summary>
    private static IEnumerable<(string Crop, int Units, bool Chance)> Drops(string obj)
    {
        var m = Regex.Match(obj, @"\bdrops:\s*\[([^\]]*)\]");
        if (!m.Success) return Array.Empty<(string, int, bool)>();
        return Regex.Matches(m.Groups[1].Value, @"\{\s*crop:\s*'([^']+)',\s*units:\s*(\d+)([^}]*)\}")
            .Select(x => (x.Groups[1].Value, int.Parse(x.Groups[2].Value),
                x.Groups[3].Value.Contains("chance: true")));
    }

    private sealed record RecipeRow(string Product, int Grade, string Kind, (string Crop, long Units)[] Ingredients)
    {
        public bool Equals(RecipeRow? other)
            => other != null && Product == other.Product && Grade == other.Grade && Kind == other.Kind
               && Ingredients.SequenceEqual(other.Ingredients);

        public override int GetHashCode() => HashCode.Combine(Product, Grade, Kind, Ingredients.Length);
    }

    /// <summary>去 // 行注与 /* 块注（字符串内的注释符不动）。</summary>
    private static string StripComments(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\'')
            {
                sb.Append(c);
                for (i++; i < text.Length; i++)
                {
                    sb.Append(text[i]);
                    if (text[i] == '\\' && i + 1 < text.Length) { sb.Append(text[++i]); continue; }
                    if (text[i] == '\'') break;
                }
                continue;
            }
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                if (i < text.Length) sb.Append('\n');
                continue;
            }
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < text.Length && !(text[i] == '*' && text[i + 1] == '/')) i++;
                i++;
                continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>从 `export const X ... = [` 起取数组内顶层 `{ ... }` 对象（按花括号配对、跳过字符串）。</summary>
    private static List<string> TopLevelObjects(string text, string exportDecl)
    {
        var start = text.IndexOf(exportDecl, StringComparison.Ordinal);
        Assert.True(start >= 0, $"wiki 数据缺少 {exportDecl}");
        var eq = text.IndexOf('=', start);
        Assert.True(eq >= 0, $"{exportDecl} 后缺赋值");
        var arrStart = text.IndexOf('[', eq);
        Assert.True(arrStart >= 0, $"{exportDecl} 后缺数组");
        var arrEnd = MatchBracket(text, arrStart, '[', ']');
        var body = text.Substring(arrStart + 1, arrEnd - arrStart - 1);
        var objects = new List<string>();
        var i = 0;
        while (i < body.Length)
        {
            if (body[i] != '{') { i++; continue; }
            var end = MatchBracket(body, i, '{', '}');
            objects.Add(body.Substring(i, end - i + 1));
            i = end + 1;
        }
        return objects;
    }

    private static int MatchBracket(string text, int openIndex, char open, char close)
    {
        var depth = 0;
        for (var i = openIndex; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\'')
            {
                for (i++; i < text.Length; i++)
                {
                    if (text[i] == '\\') { i++; continue; }
                    if (text[i] == '\'') break;
                }
                continue;
            }
            if (c == open) depth++;
            else if (c == close && --depth == 0) return i;
        }
        throw new InvalidOperationException($"括号 {open} 未配对");
    }

    private static string Str(string obj, string key)
    {
        var m = Regex.Match(obj, $@"\b{key}:\s*'((?:[^'\\]|\\.)*)'");
        Assert.True(m.Success, $"缺字段 {key}：{obj[..Math.Min(60, obj.Length)]}…");
        return m.Groups[1].Value.Replace("\\'", "'").Replace("\\\\", "\\");
    }

    private static long Long(string obj, string key)
    {
        var m = Regex.Match(obj, $@"\b{key}:\s*(-?\d+)");
        Assert.True(m.Success, $"缺字段 {key}：{obj[..Math.Min(60, obj.Length)]}…");
        return long.Parse(m.Groups[1].Value);
    }

    private static IEnumerable<(string Crop, long Units)> Ingredients(string recipeObj)
        => Regex.Matches(recipeObj, @"\{\s*crop:\s*'([^']+)',\s*units:\s*(\d+)\s*\}")
            .Select(m => (m.Groups[1].Value, long.Parse(m.Groups[2].Value)));
}
