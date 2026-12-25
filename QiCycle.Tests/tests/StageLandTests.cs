using QiCycle.Domain.Farming;
using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 田章验收（2026-12-23 拍板「没有村长」占有制，一条一测）：
///   田·一 无主之田（下种即占——占有即产权，先占先得）；
///   田·二 夺田（实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却）；
///   田·三 人死田荒（兽噬/坐化归池；决斗例外随胜者）；
///   田·四 事实首领（一地田最多者——无权柄只带兽冲风险；无持有者之地不冲）；
///   田·五 雇佃（佃五主五、佃不掏本钱、佃约随田）；
///   决斗（赌身家：任何两人、实力高者胜、败者身亡随身尽归胜者含田与功法）；
///   常开市（市是常设设施——不随任何人存在或亡故）。
/// 账：田是名分不是灵气载体——占有/夺/荒/佃全程恒等式分毫不动。
/// </summary>
public class StageLandTests
{
    private static WildsWorld NewWorld(ulong seed = 7, long pool = 100_000)
        => new(WildsRules.Standard with { FirstBeastAtTick = long.MaxValue, BeastArriveEveryTicks = int.MaxValue },
            Qi.Of(pool), new SeededRng(seed));

    private static Cultivator NewMan(WildsWorld world, string name, SpiritRoot? root = null)
        => world.BirthMortal(name, "旷野", root ?? new SpiritRoot("凡品灵根", 1.0, 34));

    [Fact]
    public void 田一_无主之田_下种即占_先占先得()
    {
        var world = NewWorld();
        var market = world.OpenMarket("旷野"); // 常设市——先开
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var first = NewMan(world, "先到者");
        var second = NewMan(world, "后到者");
        world.EndowForTest(first, 500);
        world.EndowForTest(second, 500);

        Assert.Null(plot.Holder);                                        // 灵田开局无主
        Assert.Equal(100, plot.Plant(first, Qi.Of(100)).Strands);
        Assert.Equal(first.Id, plot.Holder);                             // 下种即占
        Assert.Single(plot.DequeueEvents().OfType<PlotClaimed>());       // 占田事件

        Assert.Equal(0, plot.Plant(second, Qi.Of(100)).Strands);         // 有主田他人下种整笔不成
        Assert.Single(plot.DequeueEvents().OfType<FarmPlantRejected>()); // 要田去夺（田·二）
        Assert.True(world.Audit().Passed);                               // 田是名分——恒等式分毫不动
    }

    [Fact]
    public void 田二_夺田_实力高者得()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var weak = NewMan(world, "弱者");
        world.EndowForTest(weak, 500);
        plot.Plant(weak, Qi.Of(100));

        var strong = NewMan(world, "强者");
        world.EndowForTest(strong, 2_000);

        Assert.True(world.SeizeLand(plot, strong));    // 强者夺弱者田成功
        Assert.Equal(strong.Id, plot.Holder);          // 名分易主
        Assert.Single(plot.DequeueEvents().OfType<PlotSeized>());
        Assert.True(plot.SeedHoldings > 0);            // 连株带苗——长势随田归新主
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田二_夺产不夺命_败者灵气修为分毫不动()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var holder = NewMan(world, "在位者");
        world.EndowForTest(holder, 1_000);
        plot.Plant(holder, Qi.Of(100));
        var challenger = NewMan(world, "挑战者");
        world.EndowForTest(challenger, 500);           // 实力弱——夺不走

        Assert.False(world.SeizeLand(plot, challenger));
        Assert.Equal(holder.Id, plot.Holder);          // 名分未动
        Assert.Equal(2, world.Cultivators.Count);      // 挑战者无伤——夺产不夺命
        Assert.Equal(500, challenger.Qi.Strands);      // 灵气分毫不动（下种的是持有者——挑战者分文未动）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田二_同田冷却_冷却内再夺整笔不成()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var first = NewMan(world, "甲");
        world.EndowForTest(first, 1_000);
        plot.Plant(first, Qi.Of(100));
        var second = NewMan(world, "乙");
        world.EndowForTest(second, 2_000);
        var third = NewMan(world, "丙");
        world.EndowForTest(third, 3_000);

        Assert.True(world.SeizeLand(plot, second));    // 乙夺甲
        for (var t = 0; t < 11; t++) world.EvolveOneTick(); // 冷却 12 息未满
        Assert.False(world.SeizeLand(plot, third));    // 冷却内再夺——整笔不成
        Assert.Equal(second.Id, plot.Holder);          // 名分未动
        for (var t = 0; t < 1; t++) world.EvolveOneTick(); // 冷却满
        Assert.True(world.SeizeLand(plot, third));     // 冷却后再夺——成
        Assert.Equal(third.Id, plot.Holder);
    }

    [Fact]
    public void 田三_人死田荒_兽噬归池_坐化同型()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var holder = NewMan(world, "田主");
        world.EndowForTest(holder, 500);
        plot.Plant(holder, Qi.Of(100));
        Assert.Equal(holder.Id, plot.Holder);

        holder.AgeOneTick();                           // 直推寿元（960 息——坐化是唯一出口）
        while (holder.AgeInTicks < holder.LifespanInTicks - 1)
        {
            holder.AgeOneTick();
        }
        world.EvolveOneTick();                         // 寿尽坐化

        Assert.Equal(1, world.PassedAwayTotal);
        Assert.Null(plot.Holder);                      // 名下田归无主池（田·三）
        Assert.Single(plot.DequeueEvents().OfType<PlotReverted>());
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田四_事实首领_一地田最多者_无权柄只带兽冲风险()
    {
        var rules = WildsRules.Standard with { BeastArriveEveryTicks = 10, ChiefHuntQiMin = 5, ChiefHuntQiMax = 5 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(17));
        var plotA = world.OpenFarm("田甲", "旷野");
        var plotB = world.OpenFarm("田乙", "旷野");
        var other = world.OpenFarm("别村田", "别村");
        var farmer = NewMan(world, "农夫");
        var elsewhere = NewMan(world, "别村人");
        world.EndowForTest(farmer, 1_000);
        world.EndowForTest(elsewhere, 1_000);
        plotA.Plant(farmer, Qi.Of(100));               // 农夫占旷野一田
        plotB.Plant(farmer, Qi.Of(100));               // 旷野两田——田最多者
        other.Plant(elsewhere, Qi.Of(100));            // 别村一田

        Assert.Equal(farmer.Id, world.TopHolderOf("旷野")?.Id);   // 事实首领＝田最多者（涌现，无册无授予）
        Assert.Equal(elsewhere.Id, world.TopHolderOf("别村")?.Id);

        for (var t = 0; t < 10; t++) world.EvolveOneTick();       // 兽波到点

        var hunt = world.DequeueEvents().OfType<ChiefHuntArrived>().ToList();
        Assert.Equal(2, hunt.Count);                             // 两地各有主——各冲各的
        Assert.All(hunt, h => Assert.Equal(5, h.Qi.Strands));    // 直冲之兽（5 缕——蕴灵参数）
        Assert.Contains(hunt, h => h.ChiefId == farmer.Id);      // 冲的是田账不是实力
        Assert.Contains(hunt, h => h.ChiefId == elsewhere.Id);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田四_无人持田之地不冲()
    {
        var rules = WildsRules.Standard with { BeastArriveEveryTicks = 10, ChiefHuntQiMin = 5, ChiefHuntQiMax = 5 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(19));
        world.OpenFarm("无主田", "旷野");                  // 无主的田——不冲

        for (var t = 0; t < 10; t++) world.EvolveOneTick();

        Assert.DoesNotContain(world.DequeueEvents(), e => e is ChiefHuntArrived); // 无持有者之地无额外兽
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田五_雇佃_五五分账_佃不掏本钱()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var holder = NewMan(world, "地主");
        var tenant = NewMan(world, "佃农");
        world.EndowForTest(holder, 500);               // 主掏本钱下种
        plot.Plant(holder, Qi.Of(100));
        Assert.True(world.HireTenant(plot, holder, tenant)); // 雇佃成约
        Assert.Equal(tenant.Id, plot.Tenant);
        Assert.Single(plot.DequeueEvents().OfType<PlotTenanted>());

        for (var t = 0; t < 12; t++) plot.EvolveOneTick();
        var got = plot.HarvestAll(tenant);             // 佃农收田——干活的是佃
        Assert.Equal(100, got.Strands);                // 收成 200：佃五（100）
        Assert.Equal(100, tenant.Qi.Strands);          // 佃得入佃（佃不掏本钱——纯得）
        Assert.Equal(500, holder.Qi.Strands);          // 主五（100）：400 本钱余＋100 主得——两笔易主
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田五_佃约随田_夺田后新主可续可换()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var holder = NewMan(world, "旧主");
        var tenant = NewMan(world, "佃农");
        world.EndowForTest(holder, 500);
        plot.Plant(holder, Qi.Of(100));
        world.HireTenant(plot, holder, tenant);
        var usurper = NewMan(world, "新主");
        world.EndowForTest(usurper, 2_000);

        Assert.True(world.SeizeLand(plot, usurper));   // 夺田
        Assert.Equal(tenant.Id, plot.Tenant);          // 佃约随田——连佃
        Assert.True(plot.ClearTenant(usurper.Id));     // 新主换佃（可续可换）
        Assert.Null(plot.Tenant);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 决斗_任何两人_实力高者胜_败者身亡随身尽归胜者()
    {
        var world = NewWorld();
        var a = NewMan(world, "甲");
        var b = NewMan(world, "乙");
        world.EndowForTest(a, 600);
        world.EndowForTest(b, 2_000);
        world.MintStonesForTest(b, 7);
        var farm = world.OpenFarm("甲的田", "旷野");
        world.EndowForTest(a, 100);
        farm.Plant(a, Qi.Of(100));                     // 甲名下一块田
        a.LearnManual("吐纳诀");                        // 甲身怀功法

        var settled = world.Duel(a, b);                // 乙实力高——胜

        Assert.Equal(b.Id, settled.WinnerId);
        Assert.Equal(a.Id, settled.LoserId);
        Assert.Single(world.Cultivators);              // 败者身亡除名
        Assert.Equal(2_600, b.Qi.Strands);             // 随身灵气尽归胜者：乙本有 2_000＋甲随身 600（600−100 种苗留在田株？——种苗在田，随身 600 全归乙）
        Assert.Equal(7, b.Stones);                     // 灵石实物直拿（不经袋）
        Assert.Contains("吐纳诀", b.Manuals);           // 功法随胜者
        Assert.Equal(b.Id, farm.Holder);               // 名下田随胜者走（田·三的例外——不归无主池）
        Assert.Equal(1, world.DuelsTotal);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 常开市_市是常设设施_不随人亡()
    {
        var world = NewWorld();
        var market = world.OpenMarket("旷野");         // 市常开——不随任何人的存在或亡故
        var founder = NewMan(world, "垫资人");
        world.MintStonesForTest(founder, 2);           // 市的钱袋从铸石来（枚数账体外——测试造局）
        founder.SpendStones(2);
        market.ReceiveStonesForTest(2);                // 2 石入市
        var seller = NewMan(world, "卖货人");
        world.EndowForTest(seller, 300);

        var (got, paid) = market.SellGoods(seller, Qi.Of(100), 0.01);
        Assert.Equal(100, got.Strands);                 // 市照常收货（1 石=100 缕）
        Assert.Equal(1, paid);
        Assert.Equal(1, market.StoneStock);             // 收付两清（2−1）

        seller.AgeOneTick();
        while (seller.AgeInTicks < seller.LifespanInTicks - 1) seller.AgeOneTick();
        world.EvolveOneTick();                         // 卖货人坐化

        Assert.Equal(1, world.PassedAwayTotal);
        Assert.NotNull(world.MarketOf("旷野"));         // 市还在——市常开
        Assert.Equal(1, world.MarketOf("旷野")!.StoneStock); // 市的钱袋不随人走
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 田六_岁首夺田_强两成可夺_不足两成整笔不成()
    {
        var world = NewWorld();
        var plot = world.OpenFarm("旷野灵田", "旷野");
        var holder = NewMan(world, "旧田主");
        var weak = NewMan(world, "刚过线的散修");
        var strong = NewMan(world, "强两成的散修");
        world.EndowForTest(holder, 500);
        world.EndowForTest(weak, 450);
        world.EndowForTest(strong, 700);
        plot.Plant(holder, Qi.Of(100)); // 旧主占田（余气 400——实力 405）

        // 不足两成：450＋5 ＝ 455 ＜ 405×1.2 ＝ 486——岁首门槛整笔不成，名分不动
        Assert.False(world.SeizeLandIfOutmatches(plot, weak, marginPercent: 20));
        Assert.Equal(holder.Id, plot.Holder);

        // 强两成：705 ≥ 486——夺成，连株带苗随田走
        Assert.True(world.SeizeLandIfOutmatches(plot, strong, marginPercent: 20));
        Assert.Equal(strong.Id, plot.Holder);
        Assert.Single(plot.DequeueEvents().OfType<PlotSeized>());
        Assert.True(world.Audit().Passed); // 岁首夺田与田·二同口径——只动名分账，灵气账分毫不动
    }
}
