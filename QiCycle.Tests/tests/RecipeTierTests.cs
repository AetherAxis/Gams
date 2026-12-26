using QiCycle.Content;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 配方对齐律（2026-12-26 拍板——「每一个阶段只能吃对应的丹才能升级，同理配方也需要对应的灵药＋灵兽材料」）：
///   • 方段＝诸料段位最大值（主料定段）；
///   • 跨段放宽至多 2 档（「至少一个配料是当前阶就行」——差 &gt; 2 即错配，包加载校验抛）；
///   • 妖丹跟兽走：万魂幡（妖丹T4）方段 T4；筑基丹（寒泉莲T3 主料）方段 T3、碧穗参 T2 料差 1 过。
/// </summary>
public class RecipeTierTests
{
    [Fact]
    public void 方段等于诸料段位最大值_主料定段()
    {
        // 凝元丹＝碧穗参×1（T2）→ 方段 T2
        var ning = ContentPack.Recipes.Pills.First(p => p.Product == "凝元丹");
        Assert.Equal(2, RecipeTierRules.RecipeTierOf(ning.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()));

        // 筑基丹＝寒泉莲T3＋垂柳芝T3＋碧穗参T2 → 方段 T3（最大值）
        var zhuji = ContentPack.Recipes.Pills.First(p => p.Product == "筑基丹");
        Assert.Equal(3, RecipeTierRules.RecipeTierOf(zhuji.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()));

        // 万魂幡＝妖丹T4＋火狐皮T2＋兽骨T1＋妖筋T1＋铁矿石T1 → 方段 T4（妖丹跟兽走）
        var banner = ContentPack.Recipes.Crafts.First(c => c.Product == "万魂幡");
        Assert.Equal(4, RecipeTierRules.RecipeTierOf(banner.Ingredients.Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()));
    }

    [Fact]
    public void 跨段放宽至多两档_差三即错配()
    {
        // 过：方段 T3 掺 T1 料（差 2——筑基丹若加灵米 T1 不报）
        var ok = RecipeTierRules.Validate("试方", new[] { new PillIngredient("寒泉莲", 1), new PillIngredient("灵米", 1) });
        Assert.Empty(ok);

        // 不过：方段 T3 掺 T0（青芜）——差 3 且非大宗/非通用，错配
        var bad = RecipeTierRules.Validate("试方", new[] { new PillIngredient("寒泉莲", 1), new PillIngredient("青芜", 1) });
        Assert.Single(bad);
        Assert.Contains("青芜", bad[0]);
    }

    [Fact]
    public void 包全量校验_现行四十一味十六方_无错配()
    {
        // 守卫即测试——任何新方加料跨段超 2 档，此处即红
        var ex = Record.Exception(RecipeTierRules.ValidatePack);
        Assert.Null(ex);
    }
}
