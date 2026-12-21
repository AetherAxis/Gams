using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Commerce;
using QiCycle.Domain.Knowledge;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v13「灵气争夺」第一阶（DESIGN.md 2.11 第 5、9 条）验收：
///   1) NPC 矿工独占采运——玩家（游方代理）不得挥镐，灵石只由卖灵物/知识换得；
///   2) 功法/丹方/符谱是传承知识，不入灵气账——秘境白得、坊市买卖只换手灵石。
/// </summary>
public class StageIndustryTests
{
    [Fact]
    public void 禁玩家挥镐_NPC矿工运石入市_卖药换石循环仍活()
    {
        // Stage5 全套 + NpcMinersOnly：矿藏只由 NPC 矿工/商队采运入坊市
        var baseRules = Rulebook.Stage5();
        var rules = baseRules with
        {
            Stones = baseRules.Stones with { NpcMinersOnly = true },
        };
        var region = new Region(rules, new SeededRng(7));

        for (var t = 0; t < 20_000; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }

        // 游方（玩家代理）一次镐都没挥：灵石一枚不来自挖矿
        Assert.Equal(0, region.DugStonesTotal);
        // NPC 矿工/商队把矿里的石采运进坊市，坊市有货可付
        Assert.True(region.HauledStonesTotal >= 1, $"矿工运石 {region.HauledStonesTotal}");
        Assert.True(region.Market.IsOpen);
        Assert.True(region.Market.StoneStock >= 1, $"坊市库存 {region.Market.StoneStock}");
        // 玩家卖自己的灵物换石——灵石自坊市库存付出，药入粮仓，账平
        Assert.True(region.SoldPlantsTotal >= 1, $"售药 {region.SoldPlantsTotal}");
        Assert.True(region.StonesPaidTotal >= 1, $"换得灵石 {region.StonesPaidTotal}");
        // 全期灵石枚数账/钱包恒等式逐息为零（循环照常转）
        var audit = region.Audit();
        Assert.True(audit.Passed);
        Assert.Equal(0, audit.StoneCountError);
    }

    [Fact]
    public void 传承知识不入灵气账_秘境白得_坊市买卖只换灵石()
    {
        // 坊市：开张、库存 200 枚；买方持石 100，卖方 0
        var market = new Market();
        market.Open();
        market.ReceiveStones(200);
        var buyer = new Cultivator(new CultivatorId(1), "买方", new SpiritRoot("凡品灵根", 1.0, 34), 960);
        var seller = new Cultivator(new CultivatorId(2), "卖方", new SpiritRoot("凡品灵根", 1.0, 34), 960);
        buyer.ReceiveStones(100);

        var tradition = new HeritageTradition();
        var mid = HeritageCatalog.Techniques[1];   // 聚灵诀（中品 · 30 石）
        var high = HeritageCatalog.Techniques[2];  // 金丹九转功（上品 · 120 石）

        // 坊市购买：买方付 30 石给坊市库存，知识记入买方——灵石只换手
        Assert.True(tradition.Buy(mid, market, buyer));
        Assert.Equal(70, buyer.Stones);
        Assert.Equal(230, market.StoneStock);
        Assert.True(tradition.Owns(mid));
        Assert.False(tradition.Buy(mid, market, buyer)); // 已习得，不重复买

        // 秘境传承：白得一部上品知识——不碰灵石、不碰灵气
        Assert.True(tradition.LearnFromSecretRealm(high));
        Assert.True(tradition.Owns(high));
        Assert.Equal(70, buyer.Stones);
        Assert.Equal(230, market.StoneStock);

        // 卖出副本：坊市库存付 120 石给卖方；知识仍留在卖方手里
        Assert.Equal(120, tradition.SellCopy(high, market, seller));
        Assert.Equal(110, market.StoneStock);
        Assert.Equal(120, seller.Stones);
        Assert.True(tradition.Owns(high));

        // 坊市库存不足：拒收（不凭空生石）
        var poorMarket = new Market();
        poorMarket.Open();
        poorMarket.ReceiveStones(50);
        Assert.Equal(0, tradition.SellCopy(high, poorMarket, seller));
        Assert.Equal(50, poorMarket.StoneStock);
        Assert.Equal(120, seller.Stones);

        // 全系统灵石枚数守恒：买卖只换手，不增不减（初始 买方100 + 坊市200 = 300）
        Assert.Equal(300, buyer.Stones + seller.Stones + market.StoneStock);
    }
}
