using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Gams.CsGame.Content;

/// <summary>
/// 游戏内百科的版面生成器：把 content/*.yaml 正本（经 GameContent 门面）组装成
/// 货品目录 / 丹方器谱 / 物种图鉴 / 境界与灵根 / 功法与技艺 五类页面。
/// 产出 Markdown 风格文本，再交给 GuideMarkdown 转 RichTextLabel BBCode——
/// 不读 wiki/ 目录，wiki 退休后游戏内信息照常完整。
/// </summary>
public static class GuideWidgets
{
    // ── 整页 ──

    public static string GoodsPage()
    {
        var goods = GameContent.Goods;
        var raw = goods.Count(g => g.Kind == "raw");
        var done = goods.Count - raw;
        return $"> 货品目录 · 共 {goods.Count} 味（原料 {raw}＋成品 {done}）· 1 石＝1 缕灵气 · 平价＝含灵气，成品按品阶溢价\n\n"
            + "本页两读：**按部类**（原料野生/人工、丹/器/符/阵四艺）与**按段位**（T0~T5——某段修士吃得动/用得上的东西）。\n\n"
            + GoodsCatalog() + "\n\n" + TierCatalog();
    }

    /// <summary>
    /// 段位目录（2026-12-26 拍板「按等级的表格·一个等级里多个品种·导航到详情」）：
    /// T0 凡人前 ~ T5 金丹，每段一节——段内品种一行一名一价，注导航「详见 货品目录 · 部类表」。
    /// </summary>
    private static string TierCatalog()
    {
        var goods = GameContent.Goods;
        var sb = new StringBuilder();
        sb.Append("## 按段位 · T0~T5（某一段修士身边的东西）\n\n");
        sb.Append("> 段位＝万物对齐修士的尺（凡人前/练气初/中/后/筑基/金丹）：料标**服务段的下界**，\n");
        sb.Append("> 配方对齐律——方段＝诸料段位最大值（主料定段）；同名高段品名不改、加 T 记号（妖丹T1~T4）。\n\n");

        foreach (var (tier, label, blurb) in TierBands)
        {
            var rows = goods.Where(g => g.Tier == tier).ToArray();
            if (rows.Length == 0) continue;
            sb.Append("### T").Append(tier).Append(" · ").Append(label).Append("（").Append(rows.Length).Append(" 味）\n\n");
            sb.Append("> ").Append(blurb).Append("\n\n");
            sb.Append(Table(
                new[] { "段", "品种（详见货品目录部类表）", "单位", "含灵气", "价（石）", "族 · 一句话" },
                rows.Select(g => new[]
                {
                    $"T{g.Tier}", g.Name, g.Unit, N(g.Qi),
                    g.Kind == "processed" ? N(GameContent.PriceOf(g)) : N(g.Qi),
                    $"{g.Family} · {ShortNote(g)}",
                })));
            sb.Append('\n');
        }
        sb.Append("> 段内多品 OK、跨段配料放宽至多 2 档（大宗料/通用料例外）——配方详情见「丹方器谱」。\n");
        return sb.ToString();
    }

    private static readonly (int Tier, string Label, string Blurb)[] TierBands =
    {
        (0, "凡人前（未开脉）", "野采野粟折卖、引气丹开脉——修行之火种从野草中来"),
        (1, "练气初（1~3 层）", "口粮四味生食半损、辟谷丹全额；矿料起器线——符笔/剑/阵材"),
        (2, "练气中（4~6 层）", "凝元丹主段——碧穗参为三丹共料；火狐皮起高阶符身"),
        (3, "练气后（7~9 层）", "固元丹/筑基丹段——寒泉莲固基；铁背猪皮护身（放出待拍板）"),
        (4, "筑基（初/中/后）", "培元丹层进、结金丹破门；蛟龙皮/妖丹T4 起法器线"),
        (5, "金丹（初/中/后）", "玄元丹批量层进——紫髓芝/玉髓莲双主料；圆满即人间至境"),
    };

    private static string ShortNote(GameContent.GoodRow g)
    {
        if (g.Note.Length == 0) return g.Origin;
        var head = g.Note.Split('；', '。', '，')[0];
        return head.Length > 40 ? head[..40] + "…" : head;
    }

    public static string RecipePage(string tab)
    {
        var title = tab switch
        {
            "pills" => "丹方 · 炼丹（合炼守恒）",
            "talismans" => "灵符 · 制符（绘符引灵）",
            "crafts" => "器与笔 · 炼器（合炼守恒）",
            "formations" => "阵法 · 布阵（阵材组装）",
            _ => "丹方器谱",
        };
        return $"## {title}\n\n" + RecipeExplorer(tab);
    }

    public static string EcologyPage()
    {
        var sb = new StringBuilder();
        sb.Append("> 物种图鉴 · 野生植物 / 野生妖兽 / 培育作物 / 栏养灵兽——数据自 content/ecology.yaml 与 goods.yaml，"
            + "掉落含灵气按货品目录单位含灵气折算；杀兽即自动分解，掉落合计＝兽躯蕴灵。\n\n");
        sb.Append("## 野生植物\n\n").Append(SpeciesTable("flora")).Append("\n\n");
        sb.Append("## 野生妖兽\n\n").Append(SpeciesTable("fauna")).Append("\n\n");
        sb.Append("## 培育作物（灵田）\n\n").Append(SpeciesTable("crop")).Append("\n\n");
        sb.Append("## 栏养灵兽（兽栏 / 鱼泽）\n\n").Append(SpeciesTable("livestock"));
        return sb.ToString();
    }

    public static string RealmsPage()
    {
        return "> 境界与灵根 · 三境天梯（金丹圆满即人间至境）· 大境界之门 · 灵根谱 · 三品总表——数据自 content/realms.yaml 与 goods.yaml 派生。\n\n"
            + RealmTables() + "\n" + RealmCurve() + "\n" + QiCurve();
    }

    public static string ManualsPage()
    {
        return "> 世上没有可传授的知识——一切技艺都靠各自烧料试错：配方全公开，掌握靠失败积累，单人账、不可传授。"
            + "各门配方的基础 mastery 与同门熟练折扣见「丹方器谱」各页。\n\n"
            + ManualsTable()
            + "\n\n## 各门技艺的归处\n\n"
            + "- **开脉** → **引气丹**（修行之门是药：野粟×1 炼 100 缕开脉，药到脉开）。\n"
            + "- **聚灵阵/护山阵/迷雾阵** → **阵法师合阵上架、买家买阵自布**（阵旗/阵盘照百工谱造；迷雾阵以阵旗＋妖筋合阵）。\n"
            + "- **炼器** → 配方＋材料即成（符笔/青锋剑/万魂幡）。\n"
            + "- **鬼修** → 两步手艺：造幡免败（0 败，炼成即掌握器门一种）＋用幡 3 败——先买万魂幡，积累过后才入。\n"
            + "- **高阶丹方** → 配方全公开，烧料试错满实际所需失败数即掌握。";
    }

    // ── 货品目录 ──

    private static string GoodsCatalog()
    {
        var goods = GameContent.Goods;
        var sb = new StringBuilder();

        var rawWild = goods.Where(g => g.Kind == "raw" && g.Source == "wild").ToArray();
        sb.Append("## 原料 · 野生（一 · 自然生态　").Append(rawWild.Length).Append(" 种）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "单位", "单位含灵气", "来路 · 语义" },
            rawWild.Select(g => new[] { g.Name, GradeText(g.Grade), g.Unit, N(g.Qi), OriginNote(g) })));
        sb.Append("\n> 野采 / 猎获（杀兽即自动分解）所得——同种同时至多 3 株/头在野，物种轮流出没。\n\n");

        var rawManmade = goods.Where(g => g.Kind == "raw" && g.Source != "wild").ToArray();
        sb.Append("## 原料 · 人工（二 · 资源生产　").Append(rawManmade.Length).Append(" 种）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "单位", "单位含灵气", "来路 · 语义" },
            rawManmade.Select(g => new[] { g.Name, GradeText(g.Grade), g.Unit, N(g.Qi), OriginNote(g) })));
        sb.Append("\n> 培育 · 宰取 · 开采——产出只归劳动。\n\n");

        var pills = goods.Where(g => g.Kind != "raw" && (g.Craft == "alchemy" || g.Family == "丹药")).ToArray();
        sb.Append("## 成品 · 丹药（3.1 炼丹　").Append(pills.Length).Append(" 种 · 溢价 50%）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "角色", "组成（各料含灵气）", "含灵气", "丹价（石）", "工费" },
            pills.Select(g =>
            {
                var r = GameContent.RecipeOf(g.Name);
                var name = r is { Target.Length: > 0 } ? $"{g.Name}（{r.Target}）" : g.Name;
                return new[]
                {
                    name, GradeText(g.Grade), RoleLabel(g.PillRole), IngredientsOf(r),
                    N(g.Qi), N(GameContent.PriceOf(g)), N(GameContent.PriceOf(g) - g.Qi),
                };
            })));
        sb.Append("\n> 门丹＝末层闯大境界之门的敲门砖（一粒开门）；层丹＝小层层进之丹；口粮丹＝低段层进对口来源之一；开脉丹＝修行之门（引气丹）；补气丹＝补自身随身灵气 850 缕（画符配一丹正好）。\n\n");

        var artifacts = goods.Where(g => g.Kind != "raw" && g.Craft == "artifact").ToArray();
        sb.Append("## 成品 · 器物（3.2 炼器　").Append(artifacts.Length).Append(" 种 · 器坊出品）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "组成（各料含灵气）", "含灵气", "器价（石）", "工费" },
            artifacts.Select(g =>
            {
                var price = GameContent.PriceOf(g);
                return new[] { g.Name, GradeText(g.Grade), IngredientsOf(GameContent.RecipeOf(g.Name)), N(g.Qi), N(price), N(price - g.Qi) };
            })));
        sb.Append("\n> 合炼守恒（器蕴灵＝各料之和）；品阶溢价 70/90/120/160%。阵法/阵材不在炼器面。\n\n");

        var talismans = goods.Where(g => g.Kind != "raw" && g.Craft == "talisman").ToArray();
        sb.Append("## 成品 · 符箓（3.3 制符　").Append(talismans.Length).Append(" 种 · 储能消耗品）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "组成（符身＋引灵）", "含灵气", "符价（石）", "工费" },
            talismans.Select(g =>
            {
                var r = GameContent.RecipeOf(g.Name);
                var carrier = r?.IngredientList?.Sum(i => i.Qi) ?? 0;
                var drawn = g.Qi - carrier;
                var body = r?.IngredientList is { Count: > 0 } list
                    ? $"{list[0].Crop}×{list[0].Units}（{carrier}）"
                    : "纸身（不含灵气 · 不入账）";
                var price = GameContent.PriceOf(g);
                return new[]
                {
                    g.Name, GradeText(g.Grade), $"{body}＋引灵（{N(drawn)} · 自自身灵气引出）",
                    N(g.Qi), N(price), N(price - g.Qi),
                };
            })));
        sb.Append("\n> 符不是合成物，是充了灵气的容器——用符做功归天、不是被吸收的。\n\n");

        var formations = goods.Where(g => g.Kind != "raw" && g.Craft == "formation").ToArray();
        sb.Append("## 成品 · 阵法（3.4 布阵　").Append(formations.Length).Append(" 种 · 阵材与阵法）\n\n");
        sb.Append(Table(
            new[] { "品种", "品阶", "组成（各料含灵气）", "含灵气", "阵价（石）", "工费" },
            formations.Select(g =>
            {
                var price = GameContent.PriceOf(g);
                return new[] { $"{g.Name}（{g.Family}）", GradeText(g.Grade), IngredientsOf(GameContent.RecipeOf(g.Name)), N(g.Qi), N(price), N(price - g.Qi) };
            })));
        sb.Append("\n> 阵旗/阵盘照炼器守恒规则合炼（工艺在器坊、归属在布阵）；护山阵任何地方可布——兽威 ×75%，迷雾阵布于据点——兽袭 50% 迷失不袭（练气中后期防御阵·妖筋替阵盘），嵌灵石为眼、运阵做功归天。\n");
        return sb.ToString();
    }

    // ── 丹方器谱 ──

    private static string RecipeExplorer(string tab)
    {
        var desc = tab switch
        {
            "pills" => "药味数＝丹阶，丹蕴灵＝各味之和；缺一味整笔不成",
            "talismans" => "符含灵气＝引灵（自绘符人自身随身灵气引出；符身之纸不含灵气、不入账）——储能消耗品",
            "crafts" => "器蕴灵＝各料之和，不增一缕；缺料不成器",
            "formations" => "阵旗/阵盘照炼器守恒规则合炼（工艺在器坊、归属在布阵）；阵法＝组装成品——任何地方可布",
            _ => "配方全公开",
        };

        var rows = GameContent.Recipes.Where(r => r.Kind == tab).ToArray();
        var sb = new StringBuilder();
        sb.Append("> ").Append(desc).Append("\n\n");

        foreach (var r in rows)
        {
            var product = GameContent.Good(r.Product);
            var unit = product?.Unit ?? "份";
            var qi = product?.Qi ?? 0;
            var markup = product is null ? 50 : GameContent.MarkupOf(product);
            var price = product is null ? 0 : GameContent.PriceOf(product);
            var fee = Math.Max(0, price - qi);

            sb.Append("**").Append(r.Product).Append("**（").Append(GradeText(r.Grade));
            if (tab == "pills" && r.Target.Length > 0) sb.Append(" · ").Append(r.Target);
            if (tab == "talismans") sb.Append(" · 符");
            if (product is not null && tab != "pills" && tab != "talismans") sb.Append(" · ").Append(product.Family);
            sb.Append("）\n\n");

            if (tab == "talismans")
            {
                var carrier = r.IngredientList?.Sum(i => i.Qi) ?? 0;
                var drawn = qi - carrier;
                var body = r.IngredientList is { Count: > 0 } list
                    ? $"符身：{list[0].Crop} ×{list[0].Units}（{carrier} 缕）"
                    : "符身：纸（不含灵气 · 不入账）";
                sb.Append(body)
                    .Append("＋引灵：自身随身灵气引出（先吸足 ").Append(N(drawn)).Append(" 缕方可画）＝ ")
                    .Append(r.Product).Append(" 1 ").Append(unit).Append(" · ").Append(N(qi)).Append(" 缕\n\n");
                sb.Append("溢价 ").Append(markup).Append("% · 符价 ").Append(N(price))
                    .Append(" 石 · 工费 ").Append(N(fee)).Append(" 石\n\n");
                sb.Append(MasteryNote(r)).Append("\n\n");
                sb.Append("用符＝做功归天（挡兽袭/挡劫，符身报废、人一缕不得）；绘符锁灵 12 息（可用性暂锁）。");
                if (r.Detail.Length > 0) sb.Append(r.Detail);
                sb.Append("\n\n");
            }
            else if (tab == "pills")
            {
                sb.Append(IngredientsOf(r)).Append(" ＝ ").Append(r.Product).Append(" 1 ").Append(unit)
                    .Append(" · ").Append(N(qi)).Append(" 缕\n\n");
                sb.Append("溢价 ").Append(markup).Append("% · 丹价 ").Append(N(price))
                    .Append(" 石 · 工费 ").Append(N(fee)).Append(" 石（价−平价，市付丹师）\n\n");
                sb.Append(MasteryNote(r)).Append("\n\n");
                if (r.Detail.Length > 0) sb.Append(r.Detail).Append("\n\n");
            }
            else
            {
                sb.Append(IngredientsOf(r)).Append(" ＝ ").Append(r.Product).Append(" 1 ").Append(unit)
                    .Append(" · ").Append(N(qi)).Append(" 缕\n\n");
                var priceName = tab == "formations" ? "阵价" : "器价";
                sb.Append("溢价 ").Append(markup).Append("% · ").Append(priceName).Append(" ").Append(N(price))
                    .Append(" 石 · 工费 ").Append(N(fee)).Append(" 石（价−平价，市付匠人")
                    .Append(tab == "formations" ? "/布阵者" : "").Append("）\n\n");
                sb.Append(MasteryNote(r)).Append("\n\n");
                if (r.Detail.Length > 0) sb.Append(r.Detail).Append("\n\n");
            }
        }

        if (tab == "talismans")
            sb.Append("\n> 符笔：器坊合造（妖筋一条＝180 缕，朱砂/兽血不用），一个符师只需一支、终身可用、不磨废；绘符失败直接扣材料＋自己灵气（自身引灵随废符封存耗损、不回天地钱包＋符身料扣仓）；补气丹 850 补一画 850 正好；绘符须先吸收足够灵气——自身随身灵气不足引灵之数则画不成。\n");
        return sb.ToString();
    }

    private static string MasteryNote(GameContent.RecipeRow r)
    {
        if (r.Mastery <= 0) return "掌握：免败（0 败——炼成一次即掌握同门一种、同门下一方少败一次）";
        var gate = r.Kind switch
        {
            "pills" => "丹门",
            "talismans" => "符门",
            "formations" => "阵门",
            _ => "器门",
        };
        return $"掌握：基础需败 {r.Mastery} 次（{gate}每已掌握一种再减 1，floor 0；单人积累、不可传授）";
    }

    // ── 生态物种表 ──

    private static string SpeciesTable(string kind)
    {
        var rows = kind switch
        {
            "flora" => GameContent.Flora,
            "fauna" => GameContent.Fauna,
            "crop" => GameContent.Crops,
            "livestock" => GameContent.Livestock,
            _ => (IReadOnlyList<GameContent.SpeciesRow>)Array.Empty<GameContent.SpeciesRow>(),
        };
        var headers = new List<string> { kind == "crop" ? "作物" : "物种", "通名", "品阶", "蕴灵", kind == "livestock" ? "栏 · 生境" : "生境" };
        if (kind == "fauna") headers.Add("自动分解");
        headers.Add(kind is "flora" or "fauna" ? "生态位 · 用途" : "产出 · 用途");

        var tableRows = rows.Select(s =>
        {
            var cells = new List<string>
            {
                s.Name,
                s.Alias.Length > 0 ? s.Alias : "—",
                s.Grade.Length > 0 ? s.Grade : "—",
                s.Qi.Length > 0 ? s.Qi : "—",
                s.Habitat.Length > 0 ? s.Habitat : "—",
            };
            if (kind == "fauna")
            {
                if (s.DropList is { Count: > 0 } drops)
                {
                    var parts = drops.Select(d => $"{d.Crop}×{d.Units}（{N(d.Qi)} 缕{(d.Chance ? " · 概率" : "")}）");
                    var total = drops.Where(d => !d.Chance).Sum(d => d.Qi);
                    cells.Add(string.Join("；", parts) + $"；合计 {N(total)} 缕（＝{N(total)} 石）");
                }
                else
                {
                    cells.Add("—");
                }
            }
            cells.Add(s.Role.Length > 0 ? s.Role : "—");
            return cells.ToArray();
        });
        return Table(headers.ToArray(), tableRows);
    }

    // ── 境界表/曲线 ──

    private static string RealmTables()
    {
        var realms = GameContent.Realms;
        var growth = GameContent.LadderGrowth;
        var sb = new StringBuilder();

        sb.Append("## 境界天梯\n\n");
        sb.Append(Table(
            new[] { "境界", "层数", "每层需灵气（base）", "末层需求", "小层成数", "寿元上限" },
            realms.Select(r => new[]
            {
                r.Name, $"{r.Layers} 层", $"{N(r.Base)} 缕（×{growth.ToString("0.##", CultureInfo.InvariantCulture)}^层）",
                $"{N(NeedOf(r, r.Layers - 1))} 缕", $"{Math.Round(r.BreakChance * 100)}%", $"{r.LifespanYears} 年",
            })));
        sb.Append("\n> 金丹圆满即人间至境——再无门可破，寿尽坐化是唯一出口。需求＝base×").Append(growth.ToString("0.##", CultureInfo.InvariantCulture))
            .Append("^层 ÷ 灵根倍率（资质决定消化速度，一缕不生不灭）。\n\n");

        sb.Append("## 大境界之门\n\n");
        var gateRows = new List<string[]>();
        for (var i = 0; i < realms.Count; i++)
        {
            var r = realms[i];
            if (r.GatePill.Length == 0 || r.GateWindow is null || r.GateWindow.Count < 2) continue;
            var to = i + 1 < realms.Count ? realms[i + 1].Name : "";
            gateRows.Add(new[]
            {
                $"→{to}", $"{r.GateWindow[0]}–{r.GateWindow[1]}", $"{Math.Round(r.GateChance * 100)}%",
                $"{r.GateTauYears.ToString("0.##", CultureInfo.InvariantCulture)} 年", $"{r.GateAttempts} 次", $"{r.GateCooldownYears} 年",
            });
        }
        sb.Append(Table(new[] { "破门", "黄金窗口（岁）", "窗口内成数", "衰减 τ", "一生限次", "失败冷却" }, gateRows));
        sb.Append("\n> 突破必须服一粒化毕丹气的门丹（硬前置）；破成一粒门丹＋末层需求整笔炼入修为；破败一粒门丹白吃归天＋跌一层。窗口外成数：p×exp(−(age−w1)/τ)。\n\n");

        sb.Append("## 灵根谱（降生掷定 · 一生不移）\n\n");
        sb.Append(Table(
            new[] { "灵根", "倍率", "降生权重" },
            GameContent.SpiritRoots.Select(r => new[]
            {
                r.Name, $"×{r.Mult.ToString("0.##", CultureInfo.InvariantCulture)}", $"{r.Weight}%",
            })));
        sb.Append("\n> 倍率只贴一面：需求端÷倍率（同样的收成换更多修为），吸收端不贴（不叠乘）。炼化期也÷倍率（至少一息）。\n\n");

        sb.Append("## 三品总表（载体吸灵上限）\n\n");
        sb.Append(Table(
            new[] { "品阶", "倍数", "灵植/妖兽上限", "灵稻上限", "灵鱼上限" },
            GameContent.Grades.Select(c => new[]
            {
                c.Grade, c.Mult, $"{N(c.Plant)} 缕", $"{N(c.Rice)} 缕", $"{N(c.Fish)} 缕",
            })));
        sb.Append("\n> 品阶的账上实义＝载体吸灵上限（每株/每头更「饱」）。灵石不设品阶——每枚恒含灵气 1，钱要成色恒定。\n\n");

        sb.Append("## 未来境（套娃换环境 · 放出待拍板）\n\n");
        sb.Append(Table(
            new[] { "境界", "寿元上限", "破门丹药", "放出方式" },
            GameContent.FutureRealms.Select(r => new[]
            {
                r.Name, $"{r.LifespanYears} 年", r.GatePill,
                "境搬主表＋goods 加门丹一味（供养链不变——新境需求＝新一批练气级劳动）",
            })));
        sb.Append("\n> 金丹不是结局——升级即套娃：换一个环境、换一批供养单位，规律复用。门丹名已定（破婴丹/化神丹/破虚丹），放出时入 goods.yaml 即全链生效。\n");
        return sb.ToString();
    }

    private static string RealmCurve()
    {
        var sb = new StringBuilder("## 境界天梯曲线（对数轴 · 每层需灵气）\n\n");
        foreach (var r in GameContent.Realms)
        {
            var parts = new List<string>();
            for (var layer = 0; layer < r.Layers; layer++)
            {
                var label = r.LayerNames is { Count: > 0 } names && layer < names.Count
                    ? (r.Name == "炼气" ? names[layer].Replace("层", "") : names[layer].Replace("期", ""))
                    : r.Name == "炼气" ? $"炼{layer + 1}" : $"{(r.Name == "筑基" ? "筑" : "金")}{layer + 1}";
                parts.Add($"{label} {N(NeedOf(r, layer))}");
            }
            sb.Append("- **").Append(r.Name).Append("**（").Append(r.Layers).Append(" 层）：")
                .Append(string.Join(" → ", parts))
                .Append("（末层 ").Append(N(NeedOf(r, r.Layers - 1))).Append(" 缕）\n");
        }
        sb.Append("\n> 纵轴＝每层需灵气（对数刻度，base×").Append(GameContent.LadderGrowth.ToString("0.##", CultureInfo.InvariantCulture))
            .Append("^层）——金字塔：底层吃少人多、顶层吃多人稀。");
        return sb.ToString();
    }

    private static string QiCurve()
    {
        var realms = GameContent.Realms;
        var sb = new StringBuilder("## 气的走势（累计炼化入体 · 线性轴 · 灵根折算前）\n\n");
        double cum = 0;
        for (var i = 0; i < realms.Count; i++)
        {
            var r = realms[i];
            for (var layer = 0; layer < r.Layers; layer++) cum += NeedOf(r, layer);
            sb.Append("- **").Append(r.Name).Append("** ").Append(r.Layers).Append(" 层：累计 ").Append(N((long)Math.Round(cum))).Append(" 缕");
            if (i + 1 < realms.Count)
            {
                var lastNeed = NeedOf(r, r.Layers - 1);
                var pillQi = GameContent.Good(r.GatePill)?.Qi ?? 0;
                var jump = lastNeed + pillQi;
                cum += jump;
                sb.Append("；破门 → ").Append(realms[i + 1].Name).Append("：门丹 ").Append(r.GatePill)
                    .Append("（").Append(N(pillQi)).Append(" 缕）＋末层需求 ").Append(N(lastNeed))
                    .Append(" 缕＝本笔 ").Append(N(jump)).Append(" 缕（累计 ").Append(N((long)Math.Round(cum))).Append(" 缕）");
            }
            sb.Append('\n');
        }
        sb.Append("\n> 逐层小口攒、破门一笔兑现——跨一个大境界，气上一个量级。数据自 content/realms.yaml 与 content/goods.yaml 派生。");
        return sb.ToString();
    }

    private static string ManualsTable()
    {
        if (GameContent.Manuals.Count == 0)
            return "> 涌·一目录空册——世上没有可传授的知识：一切技艺都靠各自烧料试错（配方全公开，掌握靠失败积累，单人账、不可传授）。";
        return Table(
            new[] { "技艺", "痛点（首次触发）", "悟出者", "实效" },
            GameContent.Manuals.Select(m => new[] { m.Name, m.Pain, m.Discoverer, m.Effect }));
    }

    // ── 小工 ──

    private static long NeedOf(GameContent.RealmRow r, int layer)
        => (long)Math.Round(r.Base * Math.Pow(GameContent.LadderGrowth, layer), MidpointRounding.AwayFromZero);

    private static string OriginNote(GameContent.GoodRow g)
    {
        if (g.Origin.Length == 0) return g.Note;
        return g.Note.Length == 0 ? g.Origin : $"{g.Origin} — {g.Note}";
    }

    private static string IngredientsOf(GameContent.RecipeRow? r)
    {
        if (r?.IngredientList is { Count: > 0 } list)
            return string.Join("＋", list.Select(i => $"{i.Crop}×{i.Units}（{N(i.Qi)}）"));
        return r?.Ingredients.Length > 0 ? r.Ingredients : "—";
    }

    private static string GradeText(int grade) => grade <= 0 ? "凡品" : $"{grade} 阶";

    private static string RoleLabel(string role) => role switch
    {
        "gate" => "门丹",
        "stage" => "层丹",
        "ration" => "口粮丹",
        "ignition" => "开脉丹",
        "supplement" => "补气丹",
        _ => "—",
    };

    private static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

    private static string Cell(string s)
        => s.Replace("\r", " ").Replace("\n", " ").Replace("|", "｜").Trim();

    private static string Table(IReadOnlyList<string> headers, IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.Append("| ").Append(string.Join(" | ", headers.Select(Cell))).Append(" |\n");
        sb.Append("| ").Append(string.Join(" | ", headers.Select(_ => "---"))).Append(" |\n");
        foreach (var row in rows)
            sb.Append("| ").Append(string.Join(" | ", row.Select(Cell))).Append(" |\n");
        return sb.ToString();
    }
}
