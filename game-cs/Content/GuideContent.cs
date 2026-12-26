using System;
using System.Collections.Generic;
using System.Linq;

namespace Gams.CsGame.Content;

/// <summary>游戏内百科的一页——内容全由 content/*.yaml 与游戏规则派生，无外部文件依赖。</summary>
public sealed record GuidePage(string Route, string Title, string Category, string Markdown);

/// <summary>侧栏一组。</summary>
public sealed record GuideGroup(string Title, IReadOnlyList<GuidePage> Pages);

/// <summary>
/// 游戏内百科目录：取代原 wiki 的查阅职能，但不再读取 wiki/ 目录——
/// 页面全部由 <see cref="GuideWidgets"/> 从 GameContent（content/*.yaml 正本）现场生成，
/// 加一味 / 改一方 / 调一境＝改内容包一处，游戏内百科同步生效；wiki 退休不影响游戏。
/// </summary>
public static class GuideContent
{
    private static readonly Lazy<IReadOnlyList<GuideGroup>> GroupsLazy = new(Build);

    public static IReadOnlyList<GuideGroup> Groups => GroupsLazy.Value;

    public static IReadOnlyList<GuidePage> Pages
        => Groups.SelectMany(g => g.Pages).ToArray();

    public static GuidePage? Find(string route)
        => Pages.FirstOrDefault(p => p.Route == route);

    public static string NormalizeRoute(string route)
    {
        var r = (route ?? "").Trim();
        var hash = r.IndexOf('#');
        if (hash >= 0) r = r[..hash];
        r = r.Replace('\\', '/');
        while (r.StartsWith("/", StringComparison.Ordinal)) r = r[1..];
        while (r.EndsWith("/", StringComparison.Ordinal)) r = r[..^1];
        return r;
    }

    private static IReadOnlyList<GuideGroup> Build()
    {
        var goods = new GuidePage("goods", "货品目录", "坊市 · 货品", GuideWidgets.GoodsPage());

        var crafts = new GuideGroup("四艺谱系", new[]
        {
            new GuidePage("alchemy", "丹方 · 炼丹", "四艺谱系", GuideWidgets.RecipePage("pills")),
            new GuidePage("talisman", "灵符 · 制符", "四艺谱系", GuideWidgets.RecipePage("talismans")),
            new GuidePage("artifact", "器与笔 · 炼器", "四艺谱系", GuideWidgets.RecipePage("crafts")),
            new GuidePage("formation", "阵法 · 布阵", "四艺谱系", GuideWidgets.RecipePage("formations")),
        });

        var ecology = new GuidePage("ecology", "物种图鉴", "自然生态", GuideWidgets.EcologyPage());
        var realms = new GuideGroup("修炼与成长", new[]
        {
            new GuidePage("realms", "境界与灵根", "修炼与成长", GuideWidgets.RealmsPage()),
            new GuidePage("manuals", "功法与技艺", "修炼与成长", GuideWidgets.ManualsPage()),
        });
        var laws = new GuideGroup("世界总纲", new[]
        {
            new GuidePage("laws", "天地法则", "世界总纲", GuideLaws.LawsPage()),
            new GuidePage("qi-cycle", "灵气循环", "世界总纲", GuideLaws.QiCyclePage()),
            new GuidePage("naming", "命名规范", "世界总纲", GuideLaws.NamingPage()),
        });

        return new[]
        {
            laws,
            new GuideGroup("坊市 · 货品", new[] { goods }),
            crafts,
            new GuideGroup("自然生态", new[] { ecology }),
            realms,
        };
    }
}
