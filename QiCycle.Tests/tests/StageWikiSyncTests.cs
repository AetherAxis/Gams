using QiCycle.Content;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 内容包不变量守卫（2026-12-25 架构拍板——原「代码 ↔ wiki 手工镜像同步」测试升级）：
///   • content/*.yaml＝货品/配方/物种的**唯一正本**——C# 与 wiki 同读一份（手工镜像已废）；
///   • 本组校验：包加载完整性（id/味名唯一、37 味目录全量在册、规则组）、
///     角色绑定一致（AlchemyRules 丹名 / CraftCatalog 器谱 / BeastCatalog 兽表与包互证）、
///     合炼守恒（每方用料含灵气之和＝成品蕴灵——灵符例外）、兽躯蕴灵合计（200/800/1400）；
///   • 二批（同日）：manuals.yaml（涌·一七诀名）与 realms.yaml（境界/门/灵根/对口段）并入——
///     EmergenceCatalog/Codex/RealmGate/CultivationRules 改包查询，站侧 ts 全部转发，手写镜像清零。
/// </summary>
public class StageWikiSyncTests
{
    [Fact]
    public void 内容包_货品目录口径与加载一致()
    {
        var pack = ContentPack.Goods.Goods;

        // 包加载完整：78 味全量在册（凡可卖者皆入货品目录）＝ GoodCatalog 全表（2026-12-28 铁剑入册）
        Assert.Equal(78, pack.Count);
        Assert.Equal(78, GoodCatalog.All.Count);
        Assert.All(pack.GroupBy(g => g.Id), g => Assert.Single(g));   // 稳定 ID 唯一
        Assert.All(pack.GroupBy(g => g.Name), g => Assert.Single(g)); // 味名唯一
        Assert.All(pack, g => Assert.Contains(g.Kind, new[] { "raw", "processed" }));

        // 目录 78 味（原料 35＝26＋九叶凝神芝＋龙纹血参·野生主药＋兽材/矿石扩谱；成品 43——妖丹跟兽走四味＋铁背猪皮＋血气丹＋炼体T1~T4＋护身符T3＋破煞符T4＋烈焰符＋玄铁剑＋灵纹剑……2026-12-28 铁剑入册）
        Assert.Equal(35, GoodCatalog.Raw.Count);
        Assert.Equal(43, GoodCatalog.Processed.Count);
        Assert.DoesNotContain(pack, g => g.Id == "misc");

        // 规则组：生食/市仓扫描（edible）与鱼泽所出（fish_pond）在包 groups 段
        Assert.Equal(new[] { "rice", "fish_meat", "beast_meat", "ye_su" }, ContentPack.Group("edible"));
        Assert.Equal(new[] { "fish_meat", "beast_bone" }, ContentPack.Group("fish_pond"));
        Assert.Equal(4, GoodCatalog.Edible.Count);
        Assert.Equal(2, GoodCatalog.FishPondGoods.Count);

        // 野粟在货品目录在册，与坊市野粟品种同源（ChiefMarket.YeSuCrop）
        Assert.Equal(("野粟", "份", 1, 0, GoodKind.Raw, "野草"),
            (GoodCatalog.YeSu.Crop, GoodCatalog.YeSu.Unit, GoodCatalog.YeSu.QiPerUnit, GoodCatalog.YeSu.Grade, GoodCatalog.YeSu.Kind, GoodCatalog.YeSu.Family));
        Assert.Equal(ChiefMarket.YeSuCrop, GoodCatalog.YeSu.Crop);

        // 包字段 → GoodUnit 逐位转载一致（qi/grade/unit/family 无丢）
        foreach (var g in pack)
        {
            var u = GoodCatalog.Of(g.Name);
            Assert.Equal((g.Qi, g.Grade, g.Unit, g.Family), (u.QiPerUnit, u.Grade, u.Unit, u.Family));
            Assert.Equal(g.Kind == "processed" ? GoodKind.Processed : GoodKind.Raw, u.Kind);
        }
    }

    [Fact]
    public void 内容包_丹方器谱角色绑定与守恒一致()
    {
        var pack = ContentPack.Recipes;

        // 丹房十四方（2026-12-25 七拍增玄元丹；绘符再拍增补气丹；2026-12-26 妖丹线血气丹＋炼体丹T1~T4）：
        // **丹名统一配置**（2026-12-26 拍板「改一处全生效」）——AlchemyRules 角色绑定全部自包 pillRole 派生：
        // goods.yaml 里改一味丹的 name，此处（pillNames 从包查）、realms.yaml stages、代码全部自动跟随。
        var alchemy = AlchemyRules.Standard;
        var pillNames = new[]
        {
            alchemy.IgnitionPillName, alchemy.RationPillName, alchemy.QiReplenishPillName,
            alchemy.GatePillNameOf(0), alchemy.GatePillNameOf(1),
        };
        Assert.Equal(17, pack.Pills.Count); // 丹房十七方：九方＋血气丹＋炼体丹T1~T4＋破障丹＋回灵丹＋聚气丹（2026-12-28 补气族入门档）
        // 层段丹（stage 角色）按段查名——三境各段一层丹，逐境覆盖
        foreach (var (realmIndex, layers) in new[] { (0, 9), (1, 3), (2, 3) })
            for (var layer = 0; layer < layers; layer++)
            {
                var stagePill = alchemy.LayerPillForPublic(realmIndex, layer);
                if (stagePill != null) pillNames = pillNames.Append(stagePill).ToArray();
            }
        foreach (var n in pillNames)
        {
            Assert.Contains(pack.Pills, p => p.Product == n);
            var ingredients = alchemy.IngredientsOf(n);
            Assert.NotEmpty(ingredients);
            foreach (var i in ingredients)
                Assert.True(GoodCatalog.Of(i.Crop).QiPerUnit > 0, $"{n} 用料 {i.Crop} 不在目录");
            Assert.Equal(GoodCatalog.Of(n).QiPerUnit, ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        }
        foreach (var p in pack.Pills)
            Assert.Equal(p.Grade, GoodCatalog.Of(p.Product).Grade);

        // 百工二十五方：包 crafts ↔ CraftCatalog.All 逐方一致（含 kind 口径——灵符＝talisman）
        Assert.Equal(26, pack.Crafts.Count); // 2026-12-28 铁剑入册（凡剑第 0 阶·百工谱二十六方）
        Assert.Equal(
            pack.Crafts.OrderBy(c => c.Product).Select(c => (c.Product, c.Grade, c.Kind)).ToList(),
            CraftCatalog.All.OrderBy(r => r.Product)
                .Select(r => (r.Product, r.Grade, CraftCatalog.IsTalisman(r.Product) ? "talisman" : "craft")).ToList());
        // 合炼守恒：器蕴灵＝各料之和（灵符方上不记料——自自身灵气引灵，不守恒）
        foreach (var r in CraftCatalog.All)
        {
            foreach (var i in r.Ingredients)
                Assert.True(GoodCatalog.Of(i.Crop).QiPerUnit > 0, $"{r.Product} 用料 {i.Crop} 不在目录");
            if (!CraftCatalog.IsTalisman(r.Product))
                Assert.Equal(GoodCatalog.Of(r.Product).QiPerUnit,
                    r.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units)));
        }

        // 涌·一七诀名：content/manuals.yaml ↔ EmergenceCatalog（机制键 id 绑定诀名——2026-12-25 二批并入）
        Assert.Equal(0, ContentPack.Manuals.Manuals.Count); // 十一/十二拍：诀谱清空——世上无「可传授的知识」，一切技能靠失败积累

        // 具名妖兽：BeastCatalog.Named ↔ 包 fauna 带 drops 者（荒狼/火狐/黄皮子/五彩灵鹿/铁背猪/蛮牛王/三纹穿山甲/蛟龙/黑羚雷牛/独角青狼——2026-12-28 拍板符器活源四兽＋独角青狼/五彩灵鹿二兽入册）
        var packBeasts = ContentPack.Ecology.Fauna
            .Where(f => f.Id is not null && f.Drops is { Count: > 0 })
            .OrderBy(f => f.Name).ToList();
        Assert.Equal(10, packBeasts.Count);
        Assert.Equal(
            packBeasts.Select(b => b.Name).ToList(),
            BeastCatalog.Named.OrderBy(b => b.Name).Select(b => b.Name).ToList());
        // 蕴灵守恒：非概率掉落合计＝兽躯蕴灵——荒狼 200 / 火狐 800 / 黄皮子 800 / 五彩灵鹿 800 /
        // 铁背猪 1100 / 蛮牛王 1010（1100 锚破例）/ 三纹穿山甲 1100 / 蛟龙 1400 / 黑羚雷牛 1400 / 独角青狼 1400
        Assert.Equal(new long[] { 200, 800, 800, 800, 1100, 1010, 1100, 1400, 1400, 1400 },
            BeastCatalog.Named.Select(BeastCatalog.QiOf).ToArray());
    }

    [Fact]
    public void 内容包_境界天梯与规则查询一致()
    {
        var pack = ContentPack.Realms;
        var rules = CultivationRules.Standard;

        // 三境序列：包 ↔ Codex 镇市天梯（名/层表/基数/成数/采速/功法倍率）
        Assert.Equal(3, pack.Realms.Count);
        Assert.Equal(
            pack.Realms.Select(r => (r.Name, r.LayerNames.Count, r.Base, r.HarvestRate, r.BreakChance, r.GongfaMult)).ToList(),
            Codex.TownLadder.Select(c => (c.Name, c.LayerNames.Length, c.BaseNeedStrands, c.HarvestRateStrands, c.BreakChance, c.GongfaMult)).ToList());

        // 层进公式：need = base × growth^层（RealmLadder 定点取整口径）
        Assert.Equal(RealmLadder.LayerGrowth, pack.Ladder.Growth);
        var ladder = new RealmLadder(Codex.TownLadder);
        for (var r = 0; r < pack.Realms.Count; r++)
            for (var l = 0; l < pack.Realms[r].LayerNames.Count; l++)
                Assert.Equal((long)Math.Round(pack.Realms[r].Base * Math.Pow(pack.Ladder.Growth, l)), ladder.NeedOf(r, l));

        // 年↔息同源：12 息＝1 岁（CultivationRules 与 ContentPack 一致）
        Assert.Equal(12, rules.TicksPerYear);
        Assert.Equal(ContentPack.TicksPerYear, rules.TicksPerYear);

        // 寿元：包 lifespanYears ↔ CultivationRules 查询（炼气 80 / 筑基 200 / 金丹 500；元婴预置 1000）
        for (var r = 0; r < pack.Realms.Count; r++)
            Assert.Equal(pack.Realms[r].LifespanYears * 12L, rules.LifespanTicksFor(r));
        Assert.Equal(1000L * 12, rules.FutureRealmLifespanTicks(0));

        // 门序列：RealmGate.Standard ↔ 包 realms[].gate（窗/成数/限次/冷却/败散/τ/门丹）
        var gates = RealmGate.Standard;
        var gated = pack.Realms.Where(r => r.Gate is not null).ToList();
        Assert.Equal(2, gates.Length);
        for (var i = 0; i < gates.Length; i++)
        {
            Assert.Equal(gated[i].Gate!.WindowYears![0] * 12, gates[i].WindowMinTicks);
            Assert.Equal(gated[i].Gate.WindowYears[1] * 12, gates[i].WindowMaxTicks);
            Assert.Equal(gated[i].Gate.Chance, gates[i].Chance);
            Assert.Equal(gated[i].Gate.Attempts, gates[i].MaxAttempts);
            Assert.Equal(gated[i].Gate.CooldownYears * 12, gates[i].CooldownTicks);
            Assert.Equal(gated[i].Gate.FailDissipate, gates[i].FailDissipateRate);
            Assert.Equal(gated[i].Gate.TauYears * 12, rules.GateTauTicksFor(i));
            Assert.Equal(gated[i].Gate.Pill, rules.GatePillFor(i));
        }

        // 层段对口：包 stages ↔ CultivationRules 查询（练气口粮/凝元/固元、筑基培元、金丹不设段）
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "辟谷丹" }, rules.LayerSourcesFor(0, 0));
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "辟谷丹" }, rules.LayerSourcesFor(0, 1));
        Assert.Equal(new[] { "凝元丹" }, rules.LayerSourcesFor(0, 2));
        Assert.Equal(new[] { "固元丹" }, rules.LayerSourcesFor(0, 5));
        Assert.Null(rules.LayerSourcesFor(0, 8));            // 九层末走门
        Assert.Equal(new[] { "培元丹" }, rules.LayerSourcesFor(1, 0));
        Assert.Null(rules.LayerSourcesFor(1, 2));            // 筑基末层走门
        Assert.Equal(new[] { "玄元丹" }, rules.LayerSourcesFor(2, 0)); // 金丹小层：玄元丹（2026-12-25 七拍——金丹期层丹）
        Assert.Equal("凝元丹", rules.LayerPillFor(0, 2));
        Assert.Null(rules.LayerPillFor(0, 0));               // 口粮多源段无单丹

        // 灵根谱：包 ↔ Codex.StandardRoots（权重合计 100）
        Assert.Equal(
            pack.SpiritRoots.Select(s => (s.Name, s.Mult, s.Weight)).ToList(),
            Codex.StandardRoots.Select(s => (s.Name, s.Mult, s.Weight)).ToList());
        Assert.Equal(100, pack.SpiritRoots.Sum(s => s.Weight));
    }

}
